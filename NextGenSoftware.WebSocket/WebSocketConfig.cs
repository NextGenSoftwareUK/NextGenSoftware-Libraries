
using System;
using NextGenSoftware.ErrorHandling;

namespace NextGenSoftware.WebSocket
{
    public class WebSocketConfig
    {
        /// <summary>
        /// How many seconds to wait for a connection to be made before giving up. Zero waits for as long as the system does.
        /// </summary>
        public int ConnectTimeoutSeconds { get; set; } = 30;

        /// <summary>
        /// How often, in seconds, an idle connection is kept alive. Zero turns this off.
        /// </summary>
        public int KeepAliveSeconds { get; set; } = 30;

        /// <summary>
        /// How many times a client should try to connect again after losing its connection. Zero turns this off.
        /// The WebSocket class doesn't reconnect by itself, because the client has to sign in again first: the client on top of it uses this.
        /// </summary>
        public int ReconnectionAttempts { get; set; } = 5;

        /// <summary>
        /// The number of seconds between those tries.
        /// </summary>
        public int ReconnectionIntervalSeconds { get; set; } = 5;

        /// <summary>
        /// The number of bytes read from the connection at a time. Messages can be any size.
        /// </summary>
        public int ReceiveChunkSize { get; set; } = 8192;

        /// <summary>
        /// Has no effect: use ConnectTimeoutSeconds for connecting. An open connection is never timed out for being quiet.
        /// </summary>
        [Obsolete("Has no effect. Use ConnectTimeoutSeconds.")]
        public int TimeOutSeconds { get; set; } = 999;

        /// <summary>
        /// Has no effect: an open connection is never timed out for being quiet.
        /// </summary>
        [Obsolete("Has no effect. An open connection is never timed out for being quiet.")]
        public bool NeverTimeOut { get; set; } = false;

        /// <summary>
        /// Has no effect: each message is sent whole.
        /// </summary>
        [Obsolete("Has no effect. Each message is sent whole.")]
        public int SendChunkSize { get; set; } = 4096;

        public ErrorHandlingBehaviour ErrorHandlingBehaviour
        {
            get
            {
                return ErrorHandling.ErrorHandling.ErrorHandlingBehaviour;
            }
            set
            {
                ErrorHandling.ErrorHandling.ErrorHandlingBehaviour = value;
            }
        }
    }
}