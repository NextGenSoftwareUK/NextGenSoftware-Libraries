using NextGenSoftware.Logging;
using NextGenSoftware.Logging.NLogger;
using NLog;
using NLog.Config;
using NLog.Targets;
using Xunit;

public class ColourLogFileTests
{
    [Fact]
    public void LoggingWithAColourReachesAFileTarget()
    {
        string path = Path.Combine(Path.GetTempPath(), $"nlog-{Guid.NewGuid():N}.log");
        try
        {
            var config = new LoggingConfiguration();
            config.AddRuleForAllLevels(new FileTarget("file") { FileName = path, Layout = "${level}|${message}" });
            LogManager.Configuration = config;
            var provider = new NLogProvider();

            provider.Log("saved", LogType.Error, true, true, ConsoleColor.Green);
            LogManager.Flush();
            provider.Shutdown();

            Assert.Equal(new[] { "Error|saved" }, File.ReadAllLines(path));
        }
        finally { File.Delete(path); }
    }
}
