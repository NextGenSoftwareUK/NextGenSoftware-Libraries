using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NextGenSoftware.ErrorHandling;
using NextGenSoftware.Logging;
using NextGenSoftware.Logging.Interfaces;
using NextGenSoftware.Utilities;
using NextGenSoftware.WebSocket.Interfaces;

namespace NextGenSoftware.WebSocket
{
    public class WebSocket : IDisposable// : IWebSocket
    {
        private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private CancellationToken _cancellationToken;
        private WebSocketConfig _config = null;

        //Events
        public delegate void Connected(object sender, ConnectedEventArgs e);
        public event Connected OnConnected;

        public delegate void Disconnected(object sender, DisconnectedEventArgs e);
        public event Disconnected OnDisconnected;

        public delegate void DataSent(object sender, DataSentEventArgs e);
        public event DataSent OnDataSent;

        public delegate void DataReceived(object sender, DataReceivedEventArgs e);
        public event DataReceived OnDataReceived;

        public delegate void Error(object sender, WebSocketErrorEventArgs e);
        public event Error OnError;

        // Properties
        public Uri EndPoint { get; set; }
        //public ClientWebSocket ClientWebSocket { get; set; } // Original HoloNET WebSocket (still works):
        
        public UnityWebSocket UnityWebSocket { get; private set; } //Temporily using UnityWebSocket code until can find out why not working with RSM Conductor...

        public WebSocketConfig Config
        {
            get
            {
                if (_config == null)
                    _config = new WebSocketConfig();

                return _config;
            }
            set
            {
                _config = value;
            }
        }

        public WebSocketState State
        {
            get
            {

                if (UnityWebSocket != null)
                    return UnityWebSocket.ClientWebSocket.State == WebSocketState.Aborted ? WebSocketState.Closed : UnityWebSocket.ClientWebSocket.State; // a connection that was cut is closed, and can be opened again
                else
                    return WebSocketState.Closed;
            }
        }

        public ILogger Logger { get; set; } = new Logger();

        public WebSocket(bool logToConsole = true, bool logToFile = true, string releativePathToLogFolder = "Logs", string logFileName = "NextGenSoftwareWebSocket.log", int maxLogFileSize = 1000000, ILogger logger = null, bool insertExtraNewLineAfterLogMessage = false, int indentLogMessagesBy = 1, bool showColouredLogs = true, ConsoleColor debugColour = ConsoleColor.White, ConsoleColor infoColour = ConsoleColor.Green, ConsoleColor warningColour = ConsoleColor.Yellow, ConsoleColor errorColour = ConsoleColor.Red)
        {
            InitLogger(logger);
            Logger.AddLogProvider(new DefaultLogProvider(logToConsole, logToFile, releativePathToLogFolder, logFileName, maxLogFileSize, insertExtraNewLineAfterLogMessage, indentLogMessagesBy, showColouredLogs, debugColour, infoColour, warningColour, errorColour));
            Init();
        }

        public WebSocket(IEnumerable<ILogProvider> logProviders, bool alsoUseDefaultLogger = false)
        {
            InitLogger();
            Logger.AddLogProviders(logProviders);

            if (alsoUseDefaultLogger)
                Logger.AddLogProvider(new DefaultLogProvider());

            Init();
        }

        public WebSocket(ILogProvider logProvider, bool alsoUseDefaultLogger = false)
        {
            InitLogger();
            Logger.AddLogProvider(logProvider);

            if (alsoUseDefaultLogger)
                Logger.AddLogProvider(new DefaultLogProvider());

            Init();
        }

        public WebSocket(ILogger logger)
        {
            InitLogger(logger);
            Init();
        }

        private void InitLogger(ILogger logger = null)
        {
            if (logger != null)
                Logger = logger;

            else if (Logger == null)
                Logger = new Logger();
        }

        private void Init()
        {
            try
            {
                if (Logger.LogProviders.Count == 0)
                    Logger.AddLogProvider(new DefaultLogProvider());


                _cancellationToken = _cancellationTokenSource.Token; //TODO: do something with this!
            }
            catch (Exception ex)
            {
                HandleError("Error occurred in WebSocket.Init method.", ex);
            }
        }

        private void UnityWebSocket_OnMessage(byte[] data)
        {
            OnDataReceived?.Invoke(this, new DataReceivedEventArgs()
            {
                EndPoint = EndPoint,
                RawBinaryData = data
            });
        }

        private void UnityWebSocket_OnError(string errorMsg)
        {
            OnError?.Invoke(this, new WebSocketErrorEventArgs() { EndPoint = EndPoint, Reason = errorMsg });
        }

        private void UnityWebSocket_OnClose(WebSocketCloseCode closeCode)
        {
            OnDisconnected?.Invoke(this, new DisconnectedEventArgs() { EndPoint = EndPoint, Reason = closeCode.ToString() });
        }

        private void UnityWebSocket_OnOpen()
        {
            OnConnected?.Invoke(this, new ConnectedEventArgs { EndPoint = EndPoint });
        }

        private Uri _connectedTo;

        public async Task ConnectAsync(Uri endpoint, Dictionary<string, string> headers = null)
        {
            // A UnityWebSocket keeps the address it was made with, so a different address needs a new one: connecting again used to go to the first address.
            if (UnityWebSocket != null && _connectedTo != endpoint)
            {
                UnityWebSocket.OnOpen -= UnityWebSocket_OnOpen;
                UnityWebSocket.OnClose -= UnityWebSocket_OnClose;
                UnityWebSocket.OnError -= UnityWebSocket_OnError;
                UnityWebSocket.OnMessage -= UnityWebSocket_OnMessage;
                UnityWebSocket.Dispose();
                UnityWebSocket = null;
            }

            if (UnityWebSocket == null)
            {
                _connectedTo = endpoint;

                //Some WebSocket servers (e.g. Holochain's admin/app conductor interfaces as of Holochain 0.6.x) reject the
                //handshake with HTTP 400 if no Origin header is present at all, even when their own origin allow-list is
                //configured to allow any origin - .NET's ClientWebSocket does not send an Origin header by default since
                //that is normally a browser-only concept, so callers that need to talk to a server with this requirement
                //(verified directly against a real Holochain 0.6.1 conductor) should pass one in via the headers param.
                UnityWebSocket = new UnityWebSocket(endpoint.AbsoluteUri, headers); //The Unity Web Socket code I ported wraps around the ClientWebSocket.
                UnityWebSocket.OnOpen += UnityWebSocket_OnOpen;
                UnityWebSocket.OnClose += UnityWebSocket_OnClose;

                UnityWebSocket.OnError += UnityWebSocket_OnError;
                UnityWebSocket.OnMessage += UnityWebSocket_OnMessage;
            }

            UnityWebSocket.ConnectTimeout = TimeSpan.FromSeconds(Math.Max(0, Config.ConnectTimeoutSeconds));
            UnityWebSocket.KeepAliveInterval = TimeSpan.FromSeconds(Math.Max(0, Config.KeepAliveSeconds));
            UnityWebSocket.ReceiveBufferSize = Config.ReceiveChunkSize;

            await UnityWebSocket.Connect();
        }

        public void Dispose()
        {
            UnityWebSocket?.Dispose();
        }

        public async Task DisconnectAsync()
        {
            if (UnityWebSocket != null)
            {
                await UnityWebSocket.Close();
            }
        }

        public async Task SendRawDataAsync(byte[] data)
        {
            await TrySendRawDataAsync(data);
        }

        /// <summary>
        /// Sends <paramref name="data"/> and returns whether it was sent. SendRawDataAsync reported failures only through
        /// OnError/HandleError and returned normally, so callers couldn't tell; and a failure in its own logging skipped the send.
        /// </summary>
        public async Task<bool> TrySendRawDataAsync(byte[] data)
        {
            try
            {
                try
                {
                    // logging must not stop the send
                    Logger.Log("Sending Raw Data...", LogType.Info);
                    if (Logger.IsEnabled(LogType.Debug)) Logger.Log($"{data.Length} bytes", LogType.Debug);
                }
                catch { }

                await UnityWebSocket.Send(data);

                // The text forms are only made when somebody listens: each is a full copy of the message.
                try { OnDataSent?.Invoke(this, new DataSentEventArgs { EndPoint = EndPoint, RawBinaryData = data, RawBinaryDataAsString = DataHelper.ConvertBinaryDataToString(data), RawBinaryDataDecoded = DataHelper.DecodeBinaryDataAsUTF8(data) }); } catch { }
                try { Logger.Log("Sending Raw Data... Done!", LogType.Info); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                HandleError("Error occurred in WebSocket.SendRawDataAsync method.", ex);
                return false;
            }
        }

        private void HandleError(string message, Exception exception)
        {
            message = string.Concat(message, "\nError Details: ", exception != null ? exception.ToString() : "");
            Logger.Log(message, LogType.Error);

            OnError?.Invoke(this, new WebSocketErrorEventArgs { EndPoint = EndPoint, Reason = message, ErrorDetails = exception });

            switch (Config.ErrorHandlingBehaviour)
            {
                case ErrorHandlingBehaviour.AlwaysThrowExceptionOnError:
                    throw new WebSocketException(message, exception, this.EndPoint);

                case ErrorHandlingBehaviour.OnlyThrowExceptionIfNoErrorHandlerSubscribedToOnErrorEvent:
                    {
                        if (OnError == null)
                            throw new WebSocketException(message, exception, this.EndPoint);
                    }
                    break;
            }
        }
    }
}