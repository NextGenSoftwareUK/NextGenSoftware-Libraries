using NextGenSoftware.Logging;
using NextGenSoftware.Logging.NLogger;
using NLog;
using NLog.Config;
using NLog.Targets;
using Xunit;

public class ColourLogTests
{
    [Fact]
    public void LoggingWithAColourWritesTheMessageOnce()
    {
        var target = new MemoryTarget("memory") { Layout = "${level}|${message}" };
        var config = new LoggingConfiguration();
        config.AddRuleForAllLevels(target);
        LogManager.Configuration = config;

        new NLogProvider().Log("hello", LogType.Warning, true, true, ConsoleColor.Red);

        Assert.Equal("Warn|hello", Assert.Single(target.Logs));
    }
}
