using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Saves a "Loyadham Online Classes" answer with PUT /profiles/{id}/student-status (client, 21 Nov 2026):
    /// <list type="bullet">
    /// <item>offline / server error / rate limit → "We couldn't save your answer…" with Try again / Later; the answer is
    ///   kept in memory while retrying (never lost); Later leaves the profile "Not answered" (answer in Settings / Edit child);</item>
    /// <item>409 STUDENT_STATUS_LOCKED → the profiles are refreshed (GET /me) and the current status is shown;</item>
    /// <item>any other refusal → its message, nothing retried.</item>
    /// </list>
    /// The caller shows its own busy state (Submit). Nothing about the answer is logged.
    /// </summary>
    public static class StudentStatusSaver
    {
        public enum Result { Saved, Locked, NotSaved }

        /// <summary>Errors worth trying again: no connection, a server error or "too many requests".</summary>
        public static bool IsRetryable(ApiException e) => e.IsNetwork || e.Status >= 500 || e.Status == 429;

        public static async Task<Result> Save(AppServices app, long profileId, StudentAnswer answer)
        {
            var request = answer?.ToRequest();
            if (request == null) return Result.NotSaved;
            while (true)
            {
                try
                {
                    await app.Auth.SetStudentStatus(profileId, request);
                    return Result.Saved;
                }
                catch (ApiException e) when (e.Code == StudentStatus.LockedCode)
                {
                    await ShowLocked(app, profileId);
                    return Result.Locked;
                }
                catch (ApiException e) when (IsRetryable(e))
                {
                    bool retry = await app.Shell.Confirm(Loc.Get("student.save_failed_title"),
                        Loc.Get(e.IsNetwork ? "student.save_failed_offline" : "student.save_failed_server"),
                        Loc.Get("common.try_again"), Loc.Get("student.later"));
                    if (!retry) return Result.NotSaved;
                }
                catch (ApiException e)
                {
                    if (!e.IsUnauthorized) app.Shell.Toast(Loc.Get(AuthErrors.MessageKey(e)));
                    return Result.NotSaved;
                }
            }
        }

        /// <summary>409: the server's status replaces the cached one and is shown ("Already confirmed: Verified student").</summary>
        public static async Task ShowLocked(AppServices app, long profileId)
        {
            try { await app.Auth.RefreshProfiles(); }
            catch (ApiException) { /* offline: the cached status is shown */ }
            app.Shell.Toast(Loc.Get("student.locked", Loc.Get(StudentStatus.ChipKey(StatusOf(app.Auth.Current, profileId)))));
        }

        /// <summary>A profile's cached status (not asked when unknown).</summary>
        public static string StatusOf(AuthResponse session, long profileId) =>
            StudentStatus.Normalize(session?.profiles?.FirstOrDefault(p => p.id == profileId)?.studentStatus);
    }
}
