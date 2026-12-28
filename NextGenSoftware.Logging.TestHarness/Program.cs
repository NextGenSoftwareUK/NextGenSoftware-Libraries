using System.Diagnostics;
using NextGenSoftware.Logging;

// Logs from several threads at once, then checks that every line reached the file.
const int threads = 4, linesPerThread = 10_000;
string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
LogConfig.FileLoggingMode = LoggingMode.WarningsErrorsInfoAndDebug;
var provider = new DefaultLogProvider(logToConsole: false, logToFile: true, pathToLogFile: directory, logFileName: "Harness.txt", maxLogFileSize: 100_000_000) { InsertExtraNewLineAfterLogMessage = false };
var logger = new Logger();
logger.AddLogProvider(provider);

try
{
    var time = Stopwatch.StartNew();
    await Task.WhenAll(Enumerable.Range(0, threads).Select(t => Task.Run(() =>
    {
        for (int i = 0; i < linesPerThread; i++) logger.Log($"{t}-{i}", LogType.Info);
    })));
    long logged = time.ElapsedMilliseconds;
    provider.Shutdown();

    int written = File.ReadLines(Path.Combine(directory, "Harness.txt")).Count();
    Console.WriteLine($"{written}/{threads * linesPerThread} lines written. Callers waited {logged} ms; everything was on disk after {time.ElapsedMilliseconds} ms.");
    return written == threads * linesPerThread ? 0 : 1;
}
finally
{
    if (Directory.Exists(directory)) Directory.Delete(directory, true);
}
