using NextGenSoftware.Logging;
using NextGenSoftware.Logging.NLogger;

var provider = new NLogProvider();
provider.Log("NLog harness: plain", LogType.Info, true, true, false);
provider.Log("NLog harness: with a colour", LogType.Info, true, true, ConsoleColor.Cyan);
provider.Shutdown();
Console.WriteLine("NLog harness finished.");
