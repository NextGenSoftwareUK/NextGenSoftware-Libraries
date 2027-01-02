using NextGenSoftware.Logging;
using NextGenSoftware.Logging.Interfaces;
using Xunit;

// LogConfig is shared by the whole process.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace NextGenSoftware.Logging.UnitTests
{
    public sealed class LogLevelTests : IDisposable
    {
        private readonly LoggingMode _file = LogConfig.FileLoggingMode;
        private readonly LoggingMode _console = LogConfig.ConsoleLoggingMode;

        public void Dispose()
        {
            LogConfig.FileLoggingMode = _file;
            LogConfig.ConsoleLoggingMode = _console;
        }

        [Fact]
        public void Only_warnings_and_errors_are_logged_by_default()
        {
            Assert.Equal(LoggingMode.WarningsAndErrors, LogConfig.FileLoggingMode);
            Assert.Equal(LoggingMode.WarningsAndErrors, LogConfig.ConsoleLoggingMode);
        }

        [Theory]
        [InlineData(LoggingMode.WarningsAndErrors, LogType.Debug, false)]
        [InlineData(LoggingMode.WarningsAndErrors, LogType.Info, false)]
        [InlineData(LoggingMode.WarningsAndErrors, LogType.Warning, true)]
        [InlineData(LoggingMode.WarningsAndErrors, LogType.Error, true)]
        [InlineData(LoggingMode.WarningsErrorsAndInfo, LogType.Debug, false)]
        [InlineData(LoggingMode.WarningsErrorsAndInfo, LogType.Info, true)]
        [InlineData(LoggingMode.WarningsErrorsInfoAndDebug, LogType.Debug, true)]
        public void A_provider_says_which_types_it_writes(LoggingMode mode, LogType type, bool expected)
        {
            LogConfig.FileLoggingMode = mode;
            LogConfig.ConsoleLoggingMode = mode;

            Assert.Equal(expected, new DefaultLogProvider(logToConsole: true, logToFile: false).IsEnabled(type));
            Assert.Equal(expected, new DefaultLogProvider(logToConsole: false, logToFile: true).IsEnabled(type));
        }

        [Fact]
        public void A_provider_that_writes_nowhere_is_off()
        {
            Assert.False(new DefaultLogProvider(logToConsole: false, logToFile: false).IsEnabled(LogType.Error));
        }

        [Fact]
        public void A_logger_is_on_when_any_provider_is()
        {
            var logger = new Logger();
            Assert.False(logger.IsEnabled(LogType.Error));
            Assert.False(((ILogger)null).IsEnabled(LogType.Error));

            logger.AddLogProvider(new DefaultLogProvider(logToConsole: false, logToFile: false));
            Assert.False(logger.IsEnabled(LogType.Error));

            logger.AddLogProvider(new DefaultLogProvider(logToConsole: false, logToFile: true));
            Assert.True(logger.IsEnabled(LogType.Error));
            Assert.False(logger.IsEnabled(LogType.Debug));
        }

        [Fact]
        public void A_provider_that_cannot_say_counts_as_on()
        {
            var logger = new Logger();
            logger.AddLogProvider(new UnknownProvider());

            Assert.True(logger.IsEnabled(LogType.Debug));
        }

        [Fact]
        public void A_type_that_is_off_never_creates_the_file()
        {
            string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var provider = new DefaultLogProvider(logToConsole: false, logToFile: true, pathToLogFile: directory);
            var logger = new Logger();
            logger.AddLogProvider(provider);

            logger.Log("not wanted", LogType.Debug);
            logger.Log("not wanted", LogType.Info);

            Assert.True(provider.Flush());
            Assert.False(Directory.Exists(directory));
        }

        private sealed class UnknownProvider : ILogProvider
        {
            public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, bool showWorkingAnimation = false, bool logOnNewLine = true, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false) { }
            public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, ConsoleColor consoleColour = ConsoleColor.White, bool showWorkingAnimation = false, bool logOnNewLine = true, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false) { }
            public void Shutdown() { }
        }
    }
}
