using System;

namespace SatsangSpark.Networking
{
    /// <summary>Error from the server ({ error: { code, message } }) or from the network.</summary>
    public class ApiException : Exception
    {
        public long Status { get; }
        public string Code { get; }

        public ApiException(long status, string code, string message) : base(message)
        {
            Status = status;
            Code = code;
        }

        public bool IsNetwork => Status == 0;
        public bool IsUnauthorized => Status == 401;
    }
}
