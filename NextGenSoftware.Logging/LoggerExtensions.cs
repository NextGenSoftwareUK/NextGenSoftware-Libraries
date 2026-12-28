using NextGenSoftware.Logging.Interfaces;

namespace NextGenSoftware.Logging
{
    public static class LoggerExtensions
    {
        /// <summary>
        /// Whether a message of this type would be written by any of the logger's providers. Check it before building an expensive message.
        /// A provider that can't say counts as yes.
        /// </summary>
        public static bool IsEnabled(this ILogger logger, LogType type)
        {
            if (logger?.LogProviders == null)
                return false;

            lock (logger.LogProviders)
            {
                foreach (ILogProvider provider in logger.LogProviders)
                    if (!(provider is LogProviderBase known) || known.IsEnabled(type))
                        return true;
            }

            return false;
        }
    }
}
