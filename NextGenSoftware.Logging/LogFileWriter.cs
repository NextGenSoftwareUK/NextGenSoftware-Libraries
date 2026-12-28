using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace NextGenSoftware.Logging
{
    /// <summary>
    /// Writes the lines for one log file from a queue, on its own background thread, so logging never makes the caller wait for the disk.
    /// The file stays open while lines keep coming and is closed after a second without any, so it can then be read, moved or deleted.
    /// Every provider in the process that logs to the same path shares one writer.
    /// </summary>
    internal sealed class LogFileWriter
    {
        // Lines waiting for the disk. Past this, new lines are dropped (and counted in the log) rather than using ever more memory.
        internal const int MaxQueuedLines = 100000;

        private const int MaxBlockSize = 64 * 1024;
        private static readonly TimeSpan CloseAfterIdle = TimeSpan.FromSeconds(1);
        private static readonly Dictionary<string, LogFileWriter> _writers = new Dictionary<string, LogFileWriter>();

        private readonly object _gate = new object();
        private readonly Queue<Line> _queue = new Queue<Line>();
        private readonly string _directory;
        private readonly string _name;
        private readonly string _extension;
        private bool _running;
        private bool _writing;
        private bool _closing;
        private long _dropped;

        // Only used by the writer thread.
        private FileStream _stream;
        private string _current;

        private readonly struct Line
        {
            public Line(string text, DefaultLogProvider provider)
            {
                Text = text;
                Provider = provider;
            }

            public string Text { get; }
            public DefaultLogProvider Provider { get; }
        }

        static LogFileWriter()
        {
            AppDomain.CurrentDomain.ProcessExit += (sender, e) => FlushAll(TimeSpan.FromSeconds(2));
            AppDomain.CurrentDomain.UnhandledException += (sender, e) => FlushAll(TimeSpan.FromSeconds(2));
        }

        private LogFileWriter(string path)
        {
            _directory = Path.GetDirectoryName(path);
            _name = Path.GetFileNameWithoutExtension(path);
            _extension = Path.GetExtension(path);
        }

        internal static LogFileWriter For(string directory, string fileName)
        {
            string path = Path.GetFullPath(Path.Combine(string.IsNullOrEmpty(directory) ? "." : directory, fileName));

            lock (_writers)
            {
                if (!_writers.TryGetValue(path, out LogFileWriter writer))
                    _writers[path] = writer = new LogFileWriter(path);

                return writer;
            }
        }

        private static void FlushAll(TimeSpan timeout)
        {
            LogFileWriter[] writers;

            lock (_writers)
            {
                writers = new LogFileWriter[_writers.Count];
                _writers.Values.CopyTo(writers, 0);
            }

            DateTime end = DateTime.UtcNow + timeout;

            foreach (LogFileWriter writer in writers)
            {
                TimeSpan left = end - DateTime.UtcNow;
                writer.Flush(left > TimeSpan.Zero ? left : TimeSpan.Zero);
            }
        }

        internal void Write(string text, DefaultLogProvider provider)
        {
            lock (_gate)
            {
                if (_queue.Count >= MaxQueuedLines)
                {
                    _dropped++;
                    return;
                }

                _queue.Enqueue(new Line(text, provider));

                if (_running)
                    Monitor.PulseAll(_gate);
                else
                {
                    _running = true;

                    try { new Thread(Run) { IsBackground = true, Name = "Log file writer" }.Start(); }
                    catch
                    {
                        // No threads here (such as Unity WebGL): don't collect lines nobody will write.
                        _running = false;
                        _queue.Clear();
                        throw;
                    }
                }
            }
        }

        /// <summary>Waits until every line queued so far is in the file. Returns false if that takes longer than the timeout.</summary>
        internal bool Flush(TimeSpan timeout)
        {
            return WaitUntil(() => _queue.Count == 0 && !_writing, timeout);
        }

        /// <summary>As Flush, then closes the file. Logging again opens it again.</summary>
        internal bool Close(TimeSpan timeout)
        {
            lock (_gate)
            {
                if (_running)
                {
                    _closing = true;
                    Monitor.PulseAll(_gate);
                }
            }

            return WaitUntil(() => !_running, timeout);
        }

        private bool WaitUntil(Func<bool> done, TimeSpan timeout)
        {
            DateTime end = DateTime.UtcNow + timeout;

            lock (_gate)
            {
                while (!done())
                {
                    TimeSpan left = end - DateTime.UtcNow;

                    if (left <= TimeSpan.Zero)
                        return false;

                    Monitor.Wait(_gate, left);
                }

                return true;
            }
        }

        private void Run()
        {
            while (true)
            {
                Line[] lines;
                long dropped;

                lock (_gate)
                {
                    _writing = false;
                    Monitor.PulseAll(_gate);

                    while (_queue.Count == 0)
                    {
                        bool idle = _closing || !Monitor.Wait(_gate, CloseAfterIdle);

                        if (_queue.Count == 0 && (idle || _closing))
                        {
                            CloseFile();
                            _closing = false;
                            _running = false;
                            Monitor.PulseAll(_gate);
                            return;
                        }
                    }

                    lines = _queue.ToArray();
                    _queue.Clear();
                    dropped = _dropped;
                    _dropped = 0;
                    _writing = true;
                }

                WriteLines(lines);

                if (dropped > 0)
                    WriteLines(new[] { new Line($"{DateTime.Now} {LogType.Warning}: {dropped} log messages were dropped because the disk could not keep up.", lines[lines.Length - 1].Provider) });
            }
        }

        private void WriteLines(Line[] lines)
        {
            int next = 0;
            int failures = 0;

            while (next < lines.Length)
            {
                DefaultLogProvider provider = lines[next].Provider;
                int retries = Math.Max(0, provider.NumberOfRetriesToLogToFile);

                try
                {
                    // The last try uses a new file, in case another process keeps this one locked.
                    OpenFile(provider, startNewFile: failures > 0 && failures == retries);

                    var block = new MemoryStream();
                    int end = next;

                    do
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(lines[end++].Text + Environment.NewLine);
                        block.Write(bytes, 0, bytes.Length);
                    }
                    while (end < lines.Length && block.Length < MaxBlockSize && _stream.Length + block.Length <= provider.MaxLogFileSize);

                    _stream.Seek(0, SeekOrigin.End);
                    _stream.Write(block.GetBuffer(), 0, (int)block.Length);
                    _stream.Flush();
                    next = end;
                    failures = 0;
                }
                catch (Exception ex)
                {
                    CloseFile();

                    if (ex is IOException && failures < retries)
                    {
                        failures++;
                        Thread.Sleep(Math.Max(0, provider.RetryLoggingToFileEverySeconds) * 1000);
                    }
                    else
                    {
                        provider.ReportFileError($"{lines.Length - next} log messages could not be written to {_current ?? _directory}.", ex);
                        return;
                    }
                }
            }
        }

        private void OpenFile(DefaultLogProvider provider, bool startNewFile)
        {
            if (_stream != null && !File.Exists(_current)) // deleted or moved while open
                CloseFile();

            if (_stream != null && _stream.Length <= provider.MaxLogFileSize)
                return;

            CloseFile();
            Directory.CreateDirectory(_directory);

            if (_current == null || !File.Exists(_current))
                _current = FindLatestLogFile();

            if (startNewFile || (File.Exists(_current) && new FileInfo(_current).Length > provider.MaxLogFileSize))
            {
                _current = NextFreeLogFile();
                PruneLogFiles(provider.MaxLogFiles);
            }

            _stream = new FileStream(_current, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read | FileShare.Delete, 1);
        }

        private void CloseFile()
        {
            FileStream stream = _stream;
            _stream = null;

            try { stream?.Dispose(); }
            catch (IOException) { } // every write is flushed already, so nothing is lost
        }

        /// <summary>LogFileName and its numbered successors (Log.txt, Log2.txt, Log3.txt...).</summary>
        private List<FileInfo> LogFiles()
        {
            var files = new List<FileInfo>();

            if (Directory.Exists(_directory))
                foreach (FileInfo file in new DirectoryInfo(_directory).GetFiles(_name + "*" + _extension))
                {
                    string suffix = Path.GetFileNameWithoutExtension(file.Name).Substring(_name.Length);
                    if (suffix.Length == 0 || int.TryParse(suffix, out _))
                        files.Add(file);
                }

            return files;
        }

        private string FindLatestLogFile()
        {
            FileInfo latest = null;

            foreach (FileInfo file in LogFiles())
                if (latest == null || file.LastWriteTime > latest.LastWriteTime)
                    latest = file;

            return latest != null ? latest.FullName : Path.Combine(_directory, _name + _extension);
        }

        private string NextFreeLogFile()
        {
            int highest = 1;

            foreach (FileInfo file in LogFiles())
            {
                string suffix = Path.GetFileNameWithoutExtension(file.Name).Substring(_name.Length);
                if (int.TryParse(suffix, out int n) && n > highest)
                    highest = n;
            }

            return Path.Combine(_directory, $"{_name}{highest + 1}{_extension}");
        }

        private void PruneLogFiles(int maxLogFiles)
        {
            if (maxLogFiles <= 0)
                return;

            List<FileInfo> files = LogFiles();
            files.Sort((a, b) => a.LastWriteTime.CompareTo(b.LastWriteTime));

            // The new file doesn't exist yet, so keep maxLogFiles - 1 of the existing ones.
            for (int i = 0; i < files.Count - (maxLogFiles - 1); i++)
            {
                try { files[i].Delete(); }
                catch (IOException) { } // in use by another process: try again next time
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
