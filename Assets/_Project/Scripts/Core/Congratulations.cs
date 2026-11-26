using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>
    /// "Congratulations, {name}!" (client, 29 Oct 2026): shown once per new profile, right after the app created it —
    /// an independent account after Profile setup's Path step (POST /me/profile), and a parent after every new child
    /// (POST /profiles, with the child's username and age group; client, 18 Nov 2026). Never at login, never for a profile that already existed
    /// (409 PROFILE_EXISTS), never twice for the same profile.
    /// </summary>
    public sealed class Congratulations
    {
        /// <summary>How long the screen waits for GET /me (the first name) before it uses the username.</summary>
        public const int FirstNameWaitMs = 2000;

        readonly HashSet<long> shown = new HashSet<long>();

        /// <summary>True only the first time for a profile: claim it before opening the screen.</summary>
        public bool TryClaim(long profileId) => profileId > 0 && shown.Add(profileId);

        /// <summary>The name in the title: the first name from GET /me (private, own screen only), else the username.</summary>
        public static string NameFor(string firstName, string username) =>
            string.IsNullOrWhiteSpace(firstName) ? username ?? "" : firstName.Trim();

        /// <summary>"+N Sparks" under the mascot (client, 3 Nov 2026): the reserved sign-up bonus, else 0 (hidden).</summary>
        public static int SparksFor(SatsangSpark.Networking.SignupBonusView bonus) =>
            bonus != null && bonus.status == "pending" && bonus.sparks > 0 ? bonus.sparks : 0;

        /// <summary>
        /// An independent account's own (only) profile was just created: since Milestone 2 the server credits the bonus
        /// to it at once (status "credited"), so "+100 Sparks" shows for pending and credited alike.
        /// </summary>
        public static int SparksForOwnProfile(SatsangSpark.Networking.SignupBonusView bonus) =>
            bonus != null && (bonus.status == "pending" || bonus.status == "credited") && bonus.sparks > 0 ? bonus.sparks : 0;
    }
}
