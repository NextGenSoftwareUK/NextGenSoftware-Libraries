using System;
using System.Net.WebSockets;
using NextGenSoftware.Utilities;

namespace NextGenSoftware.WebSocket
{
    public class ConnectedEventArgs : EventArgs
    {
        public Uri EndPoint { get; set; }
    }

    public class DisconnectedEventArgs : EventArgs
    {
        public Uri EndPoint { get; set; }
        public string Reason { get; set; }
    }

    public class WebSocketErrorEventArgs : EventArgs
    {
        public Uri EndPoint { get; set; }
        public string Reason { get; set; }
        public Exception ErrorDetails { get; set; }
    }

    public class DataReceivedEventArgs : CallBackWithDataReceivedBaseEventArgs
    {

    }

    public class DataSentEventArgs : CallBackWithDataBaseEventArgs
    {

    }

    public abstract class CallBackBaseEventArgs : EventArgs
    {
        public bool IsError { get; set; }
        public bool IsWarning { get; set; }
        public string Message { get; set; }
    }

    public abstract class CallBackWithDataReceivedBaseEventArgs : CallBackWithDataBaseEventArgs
    {
        public WebSocketReceiveResult WebSocketResult { get; set; }
    }

    public abstract class CallBackWithDataBaseEventArgs : CallBackBaseEventArgs
    {
        public CallBackWithDataBaseEventArgs()
        {

        }

        //public CallBackWithDataBaseEventArgs(Uri endPoint, bool isCallSuccessful, byte[] rawBinaryData, string rawJSONData)
        //{
        //    EndPoint = endPoint;
        //    IsCallSuccessful = isCallSuccessful;
        //    RawJSONData = rawJSONData;
        //    RawBinaryData = rawBinaryData;
        //}

        public CallBackWithDataBaseEventArgs(Uri endPoint, byte[] rawBinaryData, string rawJSONData)
        {
            EndPoint = endPoint;
            RawJSONData = rawJSONData;
            RawBinaryData = rawBinaryData;
        }

        public Exception Exception { get; set; }
        public Uri EndPoint { get; set; }
        public string RawJSONData { get; set; }
        public byte[] RawBinaryData { get; set; }

        /// <summary>The bytes as a comma separated list. Made the first time it is read, as it is several times bigger than the message.</summary>
        public string RawBinaryDataAsString
        {
            get => _rawBinaryDataAsString ??= RawBinaryData == null ? null : DataHelper.ConvertBinaryDataToString(RawBinaryData);
            set => _rawBinaryDataAsString = value;
        }

        /// <summary>The bytes read as UTF-8 text. Made the first time it is read.</summary>
        public string RawBinaryDataDecoded
        {
            get => _rawBinaryDataDecoded ??= RawBinaryData == null ? null : DataHelper.DecodeBinaryDataAsUTF8(RawBinaryData);
            set => _rawBinaryDataDecoded = value;
        }

        private string _rawBinaryDataAsString;
        private string _rawBinaryDataDecoded;
    }

    public abstract class CallBackBaseEventArgsWithId : CallBackWithDataBaseEventArgs
    {
        public CallBackBaseEventArgsWithId() : base()
        {
          
        }

        public string Id { get; set; }
    }

    public abstract class CallBackBaseEventArgsWithDataAndId : CallBackWithDataReceivedBaseEventArgs
    {
        public CallBackBaseEventArgsWithDataAndId() : base()
        {

        }

        public string Id { get; set; }
    }
}