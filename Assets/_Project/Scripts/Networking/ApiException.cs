using System;
using System.Collections.Generic;

namespace SatsangSpark.Networking
{
    /// <summary>One invalid field from a 400 VALIDATION_ERROR ({ field: "password", message: "…" }).</summary>
    public class FieldError
    {
        public string field;
        public string message;
    }

    /// <summary>Error from the server ({ error: { code, message, details } }) or from the network.</summary>
    public class ApiException : Exception
    {
        public long Status { get; }
        public string Code { get; }

        /// <summary>Per-field problems for VALIDATION_ERROR (empty otherwise).</summary>
        public IReadOnlyList<FieldError> Details { get; }

        public ApiException(long status, string code, string message, IReadOnlyList<FieldError> details = null) : base(message)
        {
            Status = status;
            Code = code;
            Details = details ?? Array.Empty<FieldError>();
        }

        public bool IsNetwork => Status == 0;
        public bool IsUnauthorized => Status == 401;
        public bool IsRateLimited => Status == 429;
        public bool IsServerError => Status >= 500;
    }
}
