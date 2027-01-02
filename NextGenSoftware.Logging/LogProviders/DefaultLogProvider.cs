using System;
using NextGenSoftware.CLI.Engine;
using NextGenSoftware.ErrorHandling;

namespace NextGenSoftware.Logging
{
    public class DefaultLogProvider : LogProviderBase, ILogProvider
    {
        public DefaultLogProvider(bool logToConsole = true, bool logToFile = true, string pathToLogFile = "Logs", string logFileName = "Log.txt", int maxLogFileSize = 1000000, bool insertExtraNewLineAfterLogMessage = false, int indentLogMessagesBy = 1, bool showColouredLogs = true, ConsoleColor debugColour = ConsoleColor.White, ConsoleColor infoColour = ConsoleColor.Green, ConsoleColor warningColour = ConsoleColor.Yellow, ConsoleColor errorColour = ConsoleColor.Red, int numberOfRetriesToLogToFile = 3, int retryLoggingToFileEverySeconds = 1)
        {
            MaxLogFileSize = maxLogFileSize;
            LogDirectory = pathToLogFile;
            LogFileName = logFileName;
            LogToConsole = logToConsole;
            LogToFile = logToFile;
            InsertExtraNewLineAfterLogMessage = insertExtraNewLineAfterLogMessage;
            IndentLogMessagesBy = indentLogMessagesBy;
            ShowColouredLogs = showColouredLogs;
            DebugColour = debugColour;
            InfoColour = infoColour;
            ErrorColour = errorColour;
            WarningColour = warningColour;
            NumberOfRetriesToLogToFile = numberOfRetriesToLogToFile;
            RetryLoggingToFileEverySeconds = retryLoggingToFileEverySeconds;
        }

        public delegate void Error(object sender, LoggingErrorEventArgs e);
        public event Error OnError;

        public int MaxLogFileSize = 1000000;
        public int NumberOfRetriesToLogToFile { get; set; } = 3;
        public int RetryLoggingToFileEverySeconds { get; set; } = 1;
        public string LogDirectory { get; set; }
        public string LogFileName { get; set; }
        public bool LogToConsole { get; set; }
        public bool LogToFile { get; set; }
        //public bool AddAdditionalSpaceAfterEachLogEntry { get; set; } = true;
        public int IndentLogMessagesBy { get; set; } = 1;
        public bool InsertExtraNewLineAfterLogMessage { get; set; } = true;
        public static bool ShowColouredLogs { get; set; } = true;
        public static ConsoleColor DebugColour { get; set; } = ConsoleColor.White;
        public static ConsoleColor InfoColour { get; set; } = ConsoleColor.Green;
        public static ConsoleColor WarningColour { get; set; } = ConsoleColor.Yellow;
        public static ConsoleColor ErrorColour { get; set; } = ConsoleColor.Red;

        public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, bool showWorkingAnimation = false, bool noLineBreaks = false, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false)
        {
            if (ShowColouredLogs)
            {
                switch (type)
                {
                    case LogType.Debug:
                        Log(message, type, logToFile, logToConsole, DebugColour, showWorkingAnimation, noLineBreaks, insertExtraNewLineAfterLogMessage, indentLogMessagesBy, nextMessageOnSameLine);
                        break;

                    case LogType.Info:
                        Log(message, type, logToFile, logToConsole, InfoColour, showWorkingAnimation, noLineBreaks, insertExtraNewLineAfterLogMessage, indentLogMessagesBy, nextMessageOnSameLine);
                        break;

                    case LogType.Warning:
                        Log(message, type, logToFile, logToConsole, WarningColour, showWorkingAnimation, noLineBreaks, insertExtraNewLineAfterLogMessage, indentLogMessagesBy, nextMessageOnSameLine);
                        break;

                    case LogType.Error:
                        Log(message, type, logToFile, logToConsole, ErrorColour, showWorkingAnimation, noLineBreaks, insertExtraNewLineAfterLogMessage, indentLogMessagesBy, nextMessageOnSameLine);
                        break;
                }
            }
            else
                Log(message, type, logToFile, logToConsole, ConsoleColor.White, showWorkingAnimation);
        }

        public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, ConsoleColor consoleColour = ConsoleColor.White,bool showWorkingAnimation = false, bool noLineBreaks = false, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false)
        {
            try
            {
                bool toConsole = logToConsole && LogToConsole && ContinueConsoleLogging(type);
                bool toFile = logToFile && LogToFile && ContinueFileLogging(type);

                if (!toConsole && !toFile)
                    return;

                string logMessage = toFile ? $"{DateTime.Now} {type}: {message}" : null;

                if (!indentLogMessagesBy.HasValue)
                    indentLogMessagesBy = IndentLogMessagesBy;

                if (toConsole)
                {
                    //message = String.Concat("\n", message);

                   // if (!nextMessageOnSameLine && !showWorkingAnimation)
                   //     insertExtraNewLineAfterLogMessage = true; //TEMP!

                    if (InsertExtraNewLineAfterLogMessage || insertExtraNewLineAfterLogMessage)
                        message = String.Concat(message, "\n");

                    try
                    {
                        //TODO: Need to check if running on non windows enviroment here and find different logging for each platform if possible...
                        if (showWorkingAnimation)
                            CLIEngine.ShowWorkingMessage(message, consoleColour, false, indentLogMessagesBy.Value, nextMessageOnSameLine);
                        else
                            CLIEngine.ShowMessage(message, consoleColour, false, noLineBreaks, indentLogMessagesBy.Value);
                    }
                    catch (Exception e) { }
                }

                if (toFile)
                {
                    logMessage = string.Concat(new string(' ', Math.Max(0, indentLogMessagesBy.Value)), logMessage);

                    if (InsertExtraNewLineAfterLogMessage || insertExtraNewLineAfterLogMessage)
                        logMessage = String.Concat(logMessage, "\n");

                    LogFileWriter.For(LogDirectory, LogFileName).Write(logMessage, this);
                }
            }
            catch (Exception ex)
            {
                HandleError("Error occurred in DefaultLogger.Log method.", ex);
            }
        }

        /// <summary>
        /// How many log files (LogFileName, then LogFileName2, 3...) to keep in LogDirectory; older ones are deleted when a new one
        /// is started. 0 keeps them all. Defaults to 50 (about 50MB with the default MaxLogFileSize).
        /// </summary>
        public int MaxLogFiles { get; set; } = 50;

        /// <summary>False when a message of this type would go nowhere, so the caller can skip building its text.</summary>
        public override bool IsEnabled(LogType type)
        {
            return (LogToConsole && ContinueConsoleLogging(type)) || (LogToFile && ContinueFileLogging(type));
        }

        /// <summary>
        /// Waits until every message logged so far is in the log file, which is otherwise written in the background (and when the process
        /// exits). Returns false if that takes longer than the timeout, which defaults to 10 seconds.
        /// </summary>
        public bool Flush(TimeSpan? timeout = null)
        {
            return LogFileWriter.For(LogDirectory, LogFileName).Flush(timeout ?? TimeSpan.FromSeconds(10));
        }

        /// <summary>Writes every message logged so far, then closes the log file. Logging again opens it again.</summary>
        public void Shutdown()
        {
            LogFileWriter.For(LogDirectory, LogFileName).Close(TimeSpan.FromSeconds(10));
        }

        /// <summary>Called on the background writer thread, where there is no caller to throw to.</summary>
        internal void ReportFileError(string message, Exception exception)
        {
            try { OnError?.Invoke(this, new LoggingErrorEventArgs { Reason = $"{message} Error Details: {exception}", ErrorDetails = exception }); }
            catch { } // a faulty handler must not stop the writer
        }

        private void HandleError(string message, Exception exception)
        {
            message = string.Concat(message, exception != null ? $". Error Details: {exception}" : "");
            //Logging.Logging.Log(message, LogType.Error);

            OnError?.Invoke(this, new LoggingErrorEventArgs { Reason = message, ErrorDetails = exception });

            switch (LogConfig.ErrorHandlingBehaviour)
            {
                case ErrorHandlingBehaviour.AlwaysThrowExceptionOnError:
                    throw new LoggingException(message, exception);

                case ErrorHandlingBehaviour.OnlyThrowExceptionIfNoErrorHandlerSubscribedToOnErrorEvent:
                    {
                        if (OnError == null)
                            throw new LoggingException(message, exception);
                    }
                    break;
            }
        }
    }
}
