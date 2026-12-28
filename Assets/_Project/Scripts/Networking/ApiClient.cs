using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace SatsangSpark.Networking
{
    public static class ApiConfig
    {
        static ApiSettings settings;

        /// <summary>Loaded from Resources/ApiSettings (Assets/_Project/Settings/Resources). Tests may assign their own.</summary>
        public static ApiSettings Settings
        {
            get
            {
                if (settings == null) settings = Resources.Load<ApiSettings>(ApiSettings.ResourcePath);
                if (settings == null) throw new InvalidOperationException("ApiSettings asset not found in a Resources folder.");
                return settings;
            }
            set => settings = value;
        }

        public static string BaseUrl => Settings.BaseUrl;
    }

    static class AsyncOperationExtensions
    {
        // Explicit Task wrapper so the code does not depend on Unity's built-in AsyncOperation awaiter.
        public static Task AsTask(this AsyncOperation op)
        {
            if (op.isDone) return Task.CompletedTask;
            var tcs = new TaskCompletionSource<bool>();
            op.completed += _ => tcs.TrySetResult(true);
            return tcs.Task;
        }
    }

    /// <summary>
    /// HTTP client for the Satsang Spark backend. Sends the Bearer token; if the server answers 401 it refreshes the
    /// token once (all callers share one refresh) and retries the request.
    /// </summary>
    public class ApiClient
    {
        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            // Timestamps stay the exact strings the server sent ("…T…Z" or "… …"); read them with ApiTime. Without this,
            // Newtonsoft turns ISO strings into DateTime wherever the target is not a string field (and could rewrite them
            // in the device's culture format).
            DateParseHandling = DateParseHandling.None,
        };

        /// <summary>The settings every API response is read with (tests check timestamps survive unchanged).</summary>
        public static T Deserialize<T>(string json) => JsonConvert.DeserializeObject<T>(json, Json);

        /// <summary>The request body exactly as sent (nulls left out, so an optional field that is null is not sent).</summary>
        public static string Serialize(object body) => JsonConvert.SerializeObject(body, Json);

        public ITokenStore Tokens { get; }
        public event Action SessionExpired;           // refresh failed: show the login screen
        public event Action AccountGone;              // 401 ACCOUNT_DELETED: tokens cleared, show the farewell screen
        public event Action ChildSessionForbidden;    // 403 CHILD_SESSION_FORBIDDEN: friendly message, one screen back
        public event Action<AuthResponse> TokensRenewed;
        Task<bool> refreshing;

        public ApiClient(ITokenStore tokens) { Tokens = tokens; }

        public Task<T> Get<T>(string path, bool auth = true) => Send<T>("GET", path, null, auth);
        public Task<T> Post<T>(string path, object body = null, bool auth = true) => Send<T>("POST", path, body, auth);
        public Task<T> Patch<T>(string path, object body, bool auth = true) => Send<T>("PATCH", path, body, auth);
        public Task<T> Put<T>(string path, object body, bool auth = true) => Send<T>("PUT", path, body, auth);
        public Task<T> Delete<T>(string path, object body = null, bool auth = true) => Send<T>("DELETE", path, body, auth);

        async Task<T> Send<T>(string method, string path, object body, bool auth)
        {
            try { return await SendOnce<T>(method, path, body, auth); }
            catch (ApiException e) when (auth && e.IsAccountGone)
            {
                Tokens.Clear();   // nothing to refresh: the account is gone
                AccountGone?.Invoke();
                throw;
            }
            catch (ApiException e) when (auth && e.IsChildForbidden)
            {
                ChildSessionForbidden?.Invoke();
                throw;   // the caller still gets the error (its own busy state ends as usual)
            }
            catch (ApiException e) when (auth && e.IsTokenProblem && !string.IsNullOrEmpty(Tokens.RefreshToken))
            {
                if (!await RefreshOnce()) { SessionExpired?.Invoke(); throw; }
                try { return await SendOnce<T>(method, path, body, auth); }
                catch (ApiException again) when (again.IsChildForbidden)
                {
                    ChildSessionForbidden?.Invoke();
                    throw;
                }
            }
        }

        async Task<T> SendOnce<T>(string method, string path, object body, bool auth)
        {
            var text = await Raw(method, path, body, auth);
            if (string.IsNullOrEmpty(text)) return default;
            return JsonConvert.DeserializeObject<T>(text, Json);
        }

        /// <summary>The Authorization header of a call, or null for none (a public call, or no session: Explore mode).</summary>
        public static string AuthorizationHeader(bool auth, string accessToken) =>
            auth && !string.IsNullOrEmpty(accessToken) ? "Bearer " + accessToken : null;

        async Task<string> Raw(string method, string path, object body, bool auth)
        {
            using var req = new UnityWebRequest(ApiConfig.BaseUrl + path, method);
            req.downloadHandler = new DownloadHandlerBuffer();
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(Serialize(body)));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.SetRequestHeader("X-App-Version", Application.version);
            var authorization = AuthorizationHeader(auth, Tokens.AccessToken);
            if (authorization != null) req.SetRequestHeader("Authorization", authorization);
            req.timeout = 20;

            await req.SendWebRequest().AsTask();

            if (req.result == UnityWebRequest.Result.ConnectionError)
                throw new ApiException(0, "NETWORK", "Cannot reach the server. Check your internet connection.");
            if (req.responseCode >= 400 || req.result != UnityWebRequest.Result.Success)
                throw ParseError(req.responseCode, req.downloadHandler?.text);
            return req.downloadHandler.text;
        }

        public static ApiException ParseError(long status, string text)
        {
            try
            {
                var e = JObject.Parse(text)["error"];
                if (e != null)
                {
                    // details: a list of field errors (VALIDATION_ERROR) or an object ({ attemptsLeft } / { retryAfterSeconds }
                    // / { minSeconds } / { minMoves }).
                    var details = e["details"];
                    return new ApiException(status, (string)e["code"] ?? "ERROR", (string)e["message"] ?? $"Request failed ({status})",
                        details is JArray list ? list.ToObject<List<FieldError>>() : null,
                        (int?)(details as JObject)?["attemptsLeft"], (int?)(details as JObject)?["retryAfterSeconds"],
                        (int?)(details as JObject)?["minSeconds"], (int?)(details as JObject)?["minMoves"]);
                }
            }
            catch { /* not JSON */ }
            return new ApiException(status, "ERROR", $"Request failed ({status})");
        }

        Task<bool> RefreshOnce() => refreshing ??= DoRefresh();

        async Task<bool> DoRefresh()
        {
            try
            {
                var r = await SendOnce<AuthResponse>("POST", "/auth/refresh", new { refreshToken = Tokens.RefreshToken }, false);
                Tokens.AccessToken = r.accessToken;
                Tokens.RefreshToken = r.refreshToken;      // refresh tokens rotate on every use
                TokensRenewed?.Invoke(r);
                return true;
            }
            catch (ApiException) { Tokens.Clear(); return false; }
            finally { refreshing = null; }
        }
    }
}
