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

        /// <summary>PIN_INCORRECT: tries left before the PIN locks (details.attemptsLeft).</summary>
        public int? AttemptsLeft { get; }

        /// <summary>PIN_LOCKED: seconds until the PIN can be tried again (details.retryAfterSeconds).</summary>
        public int? RetryAfterSeconds { get; }

        /// <summary>PUZZLE_TOO_FAST: the seconds the puzzle needs at least (details.minSeconds).</summary>
        public int? MinSeconds { get; }

        /// <summary>TOO_FEW_MOVES (Jigsaw): the moves the puzzle needs at least (details.minMoves).</summary>
        public int? MinMoves { get; }

        public ApiException(long status, string code, string message, IReadOnlyList<FieldError> details = null,
            int? attemptsLeft = null, int? retryAfterSeconds = null, int? minSeconds = null, int? minMoves = null) : base(message)
        {
            Status = status;
            Code = code;
            Details = details ?? Array.Empty<FieldError>();
            AttemptsLeft = attemptsLeft;
            RetryAfterSeconds = retryAfterSeconds;
            MinSeconds = minSeconds;
            MinMoves = minMoves;
        }

        public bool IsNetwork => Status == 0;
        public bool IsUnauthorized => Status == 401;

        /// <summary>
        /// A 401 about the access token itself (expired, revoked, missing): worth one refresh + retry. Other 401s are
        /// answers (wrong PIN, wrong password) and must never be sent twice (a retry would use up a PIN try).
        /// </summary>
        public bool IsTokenProblem => Status == 401 &&
            (Code == "TOKEN_INVALID" || Code == "TOKEN_REVOKED" || Code == "SESSION_ENDED" || Code == "UNAUTHORIZED");
        /// <summary>The account no longer exists (deleted in the app, on another device or by an admin). No refresh.</summary>
        public bool IsAccountGone => Status == 401 && Code == "ACCOUNT_DELETED";
        /// <summary>
        /// A child logged in with its own login asked for something only the parent may do (28 Dec 2026): a friendly message
        /// and one screen back (AppServices.LeaveForbidden).
        /// </summary>
        public bool IsChildForbidden => Status == 403 && Code == "CHILD_SESSION_FORBIDDEN";
        public bool IsRateLimited => Status == 429;
        public bool IsServerError => Status >= 500;
    }
}
