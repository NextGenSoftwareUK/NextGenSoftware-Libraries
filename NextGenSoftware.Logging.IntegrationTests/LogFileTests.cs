using NextGenSoftware.Logging;
using Xunit;

// LogConfig is shared by the whole process.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace NextGenSoftware.Logging.IntegrationTests
{
    /// <summary>Real log files in a temporary folder.</summary>
    public sealed class LogFileTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        private readonly LoggingMode _mode = LogConfig.FileLoggingMode;
        private readonly List<DefaultLogProvider> _providers = new();

        public LogFileTests() => LogConfig.FileLoggingMode = LoggingMode.WarningsErrorsInfoAndDebug;

        public void Dispose()
        {
            LogConfig.FileLoggingMode = _mode;
            foreach (var provider in _providers) provider.Shutdown();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private (Logger Logger, DefaultLogProvider Provider) Create(int maxLogFileSize = 100_000_000)
        {
            var provider = new DefaultLogProvider(logToConsole: false, logToFile: true, pathToLogFile: _directory, logFileName: "Log.txt", maxLogFileSize: maxLogFileSize) { InsertExtraNewLineAfterLogMessage = false };
            _providers.Add(provider);
            var logger = new Logger();
            logger.AddLogProvider(provider);
            return (logger, provider);
        }

        private string FilePath(string name = "Log.txt") => Path.Combine(_directory, name);

        // Each line is " <time> <type>: <message>".
        private static List<string> Messages(string path) => File.ReadAllLines(path).Select(line => line[(line.LastIndexOf(": ") + 2)..]).ToList();

        [Fact]
        public void Shutdown_writes_every_line_in_order()
        {
            var (logger, provider) = Create();
            for (int i = 0; i < 5000; i++) logger.Log($"line {i}", LogType.Info);

            provider.Shutdown();

            Assert.Equal(Enumerable.Range(0, 5000).Select(i => $"line {i}"), Messages(FilePath()));
        }

        [Fact]
        public void Logging_after_shutdown_opens_the_file_again()
        {
            var (logger, provider) = Create();
            logger.Log("before", LogType.Info);
            provider.Shutdown();

            logger.Log("after", LogType.Info);

            Assert.True(provider.Flush());
            provider.Shutdown();
            Assert.Equal(new[] { "before", "after" }, Messages(FilePath()));
        }

        [Fact]
        public async Task Many_threads_and_providers_share_one_file()
        {
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Create()).ToList().Select((created, n) => Task.Run(() =>
            {
                for (int i = 0; i < 1000; i++) created.Logger.Log($"{n}-{i}", LogType.Info);
            })));

            _providers[0].Shutdown();

            var messages = Messages(FilePath());
            Assert.Equal(4000, messages.Count);
            for (int n = 0; n < 4; n++)
                Assert.Equal(Enumerable.Range(0, 1000).Select(i => $"{n}-{i}"), messages.Where(m => m.StartsWith($"{n}-")));
            Assert.Single(Directory.GetFiles(_directory));
        }

        [Fact]
        public void A_full_file_is_followed_by_a_new_one_and_old_ones_are_removed()
        {
            var (logger, provider) = Create(maxLogFileSize: 1000);
            provider.MaxLogFiles = 3;

            for (int i = 0; i < 500; i++) logger.Log($"line {i}", LogType.Info);
            provider.Shutdown();

            string[] files = Directory.GetFiles(_directory);
            Assert.InRange(files.Length, 2, 3);
            Assert.Contains("line 499", files.SelectMany(Messages));
        }

        [Fact]
        public void A_deleted_file_is_made_again()
        {
            var (logger, provider) = Create();
            logger.Log("first", LogType.Info);
            provider.Shutdown();
            File.Delete(FilePath());

            logger.Log("second", LogType.Info);
            provider.Shutdown();

            Assert.Equal(new[] { "second" }, Messages(FilePath()));
        }

        [Fact]
        public void A_locked_file_moves_logging_to_the_next_one()
        {
            var (logger, provider) = Create();
            provider.NumberOfRetriesToLogToFile = 1;
            provider.RetryLoggingToFileEverySeconds = 0;
            Directory.CreateDirectory(_directory);

            using (new FileStream(FilePath(), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                logger.Log("kept", LogType.Info);
                Assert.True(provider.Flush());
            }

            provider.Shutdown();
            string line = Assert.Single(File.ReadAllLines(FilePath("Log2.txt")));
            Assert.EndsWith("Info: kept", line);
            Assert.False(line.StartsWith("  "), "the indent was added again on the retry");
        }

        [Fact]
        public void A_failure_to_write_is_reported()
        {
            File.WriteAllText(_directory, "a file where the folder should be");
            try
            {
                var (logger, provider) = Create();
                provider.NumberOfRetriesToLogToFile = 0;
                string reason = null;
                provider.OnError += (_, e) => reason = e.Reason;

                logger.Log("lost", LogType.Info);

                Assert.True(provider.Flush());
                Assert.StartsWith("1 log messages could not be written", reason);
            }
            finally { File.Delete(_directory); }
        }

        [Fact]
        public void Lines_the_disk_cannot_keep_up_with_are_counted()
        {
            const int total = 101_000; // more than the 100,000 that can wait
            var (logger, provider) = Create();
            provider.NumberOfRetriesToLogToFile = 1;
            provider.RetryLoggingToFileEverySeconds = 5;
            Directory.CreateDirectory(_directory);

            using (new FileStream(FilePath(), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                logger.Log("first", LogType.Info);
                Thread.Sleep(500); // the writer now waits to try the locked file again
                for (int i = 1; i < total; i++) logger.Log("more", LogType.Info);
                Assert.True(provider.Flush(TimeSpan.FromSeconds(60)));
            }

            provider.Shutdown();
            var messages = Messages(FilePath("Log2.txt"));
            string notice = Assert.Single(messages, m => m.Contains("were dropped"));
            int dropped = int.Parse(notice.Split(' ')[0]);
            Assert.Equal(999, dropped);
            Assert.Equal(total, messages.Count - 1 + dropped);
        }
    }
}
