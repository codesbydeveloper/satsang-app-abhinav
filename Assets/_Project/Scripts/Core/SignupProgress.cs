using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>The flows that show "Step X of N" with dots (client, 30 Oct 2026; Sign Up in 4 steps since 3 Nov 2026).</summary>
    public enum SignupFlow { JustMe, JustMeFromExplore, Parent, ExploreSetup, AddChild }

    public enum SignupStep { AboutYou, Account, Preferences, Finish, Username, Birthday, Country, Avatar, Language, Path, ExploreInfo, Student }

    /// <summary>
    /// Which steps each flow has, so every sign-up / setup screen shows the same "Step X of N" (N per flow).
    /// Sign Up (client, 3 Nov 2026: fewer screens), the same 4 steps for Just me, Just me from Explore and Parent:
    ///   1 About You (account type, birthday — Just me only, before anything personal — names, gender; Parent: 18+),
    ///   2 Create Your Account (email, password, username — not for a parent — and the email code on the same step),
    ///   3 Your Preferences (path, content language, country; a parent: the app language),
    ///   4 Avatar &amp; Finish (avatar — not for a parent — and an optional referral code).
    /// Since 21 Nov 2026 Just me (and from Explore) has 5: "Loyadham Online Classes" (Student) between Your Preferences and
    /// Avatar &amp; Finish; a parent keeps 4 (no profile of their own: each child answers in Add child, 4 steps).
    /// From Explore the known answers (nickname, avatar, path) are filled in or skipped inside the steps.
    ///   Explore setup: Nickname + avatar (Username; one step since 18 Nov 2026) → Path → Explore mode info (3; the info
    ///   screen is the last step since 18 Nov 2026: "Sign Up &amp; Get 100 Sparks" or "Continue Exploring" → Explore Home);
    ///   Add child (3 Nov 2026, like Sign Up): About your child (username + birthday) → Preferences (country, content language, path) → Avatar &amp; finish (avatar + consent) (3).
    /// </summary>
    public static class SignupProgress
    {
        static readonly SignupStep[] SignUp = { SignupStep.AboutYou, SignupStep.Account, SignupStep.Preferences, SignupStep.Student, SignupStep.Finish };

        static readonly SignupStep[] ParentSignUp = { SignupStep.AboutYou, SignupStep.Account, SignupStep.Preferences, SignupStep.Finish };

        static readonly Dictionary<SignupFlow, SignupStep[]> Flows = new Dictionary<SignupFlow, SignupStep[]>
        {
            [SignupFlow.JustMe] = SignUp,
            [SignupFlow.JustMeFromExplore] = SignUp,
            [SignupFlow.Parent] = ParentSignUp,
            [SignupFlow.ExploreSetup] = new[] { SignupStep.Username, SignupStep.Path, SignupStep.ExploreInfo },
            [SignupFlow.AddChild] = new[]
            {
                SignupStep.AboutYou, SignupStep.Preferences, SignupStep.Student, SignupStep.Finish,
            },
        };

        public static IReadOnlyList<SignupStep> Steps(SignupFlow flow) => Flows[flow];

        public static int Count(SignupFlow flow) => Flows[flow].Length;

        /// <summary>1-based number of the step in the flow; 0 when the flow does not have it (nothing is shown).</summary>
        public static int Number(SignupFlow flow, SignupStep step) => System.Array.IndexOf(Flows[flow], step) + 1;

        /// <summary>
        /// The sign-up flow of an account (or of the one being created): a parent account → Parent; otherwise Just me,
        /// from Explore while an Explore record is on the device (before the account type is chosen: Just me).
        /// </summary>
        public static SignupFlow ForAccount(string accountType, bool exploreOnDevice) =>
            accountType == "parent" ? SignupFlow.Parent : exploreOnDevice ? SignupFlow.JustMeFromExplore : SignupFlow.JustMe;
    }
}
