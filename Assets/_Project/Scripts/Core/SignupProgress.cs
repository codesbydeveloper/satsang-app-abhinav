using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>The flows that show "Step X of N" with dots (client, 30 Oct 2026).</summary>
    public enum SignupFlow { JustMe, JustMeFromExplore, Parent, ExploreSetup, AddChild }

    public enum SignupStep { AccountType, Birthday, Details, Credentials, Verify, Referral, Username, Country, Avatar, Language, Path }

    /// <summary>
    /// Which steps each flow has, so every sign-up / setup screen shows the same "Step X of N" (N per flow):
    ///   Just me: Account type → Birthday → Your details → Email/password → Verify → Referral → Username → Country →
    ///            Avatar → Language → Path (11);
    ///   Just me from Explore: the same without Avatar and Path (9; the Explore ones are used);
    ///   Parent: Account type → Your details → Email/password → Verify → Referral (5; then "Who is playing?");
    ///   Explore setup: Nickname (Username) → Avatar → Path (3);
    ///   Add child: Username → Birthday → Country → Avatar → Language → Path + consent (6).
    /// The "You've earned 100 Sparks" celebration is not a step. The Referral step is skipped when the account can no
    /// longer apply a code (offline, already used): the numbering keeps its place.
    /// </summary>
    public static class SignupProgress
    {
        static readonly Dictionary<SignupFlow, SignupStep[]> Flows = new Dictionary<SignupFlow, SignupStep[]>
        {
            [SignupFlow.JustMe] = new[]
            {
                SignupStep.AccountType, SignupStep.Birthday, SignupStep.Details, SignupStep.Credentials, SignupStep.Verify,
                SignupStep.Referral, SignupStep.Username, SignupStep.Country, SignupStep.Avatar, SignupStep.Language, SignupStep.Path,
            },
            [SignupFlow.JustMeFromExplore] = new[]
            {
                SignupStep.AccountType, SignupStep.Birthday, SignupStep.Details, SignupStep.Credentials, SignupStep.Verify,
                SignupStep.Referral, SignupStep.Username, SignupStep.Country, SignupStep.Language,
            },
            [SignupFlow.Parent] = new[]
            {
                SignupStep.AccountType, SignupStep.Details, SignupStep.Credentials, SignupStep.Verify, SignupStep.Referral,
            },
            [SignupFlow.ExploreSetup] = new[] { SignupStep.Username, SignupStep.Avatar, SignupStep.Path },
            [SignupFlow.AddChild] = new[]
            {
                SignupStep.Username, SignupStep.Birthday, SignupStep.Country, SignupStep.Avatar, SignupStep.Language, SignupStep.Path,
            },
        };

        public static IReadOnlyList<SignupStep> Steps(SignupFlow flow) => Flows[flow];

        public static int Count(SignupFlow flow) => Flows[flow].Length;

        /// <summary>1-based number of the step in the flow; 0 when the flow does not have it (nothing is shown).</summary>
        public static int Number(SignupFlow flow, SignupStep step) => System.Array.IndexOf(Flows[flow], step) + 1;

        /// <summary>
        /// The sign-up flow of an account (or of the one being created): a parent account → Parent; otherwise Just me,
        /// from Explore while an Explore record is on the device (Account type, before the choice, counts as Just me).
        /// </summary>
        public static SignupFlow ForAccount(string accountType, bool exploreOnDevice) =>
            accountType == "parent" ? SignupFlow.Parent : exploreOnDevice ? SignupFlow.JustMeFromExplore : SignupFlow.JustMe;
    }
}
