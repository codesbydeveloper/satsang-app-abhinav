namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Home in Explore mode (no account; the profile lives on this device only), since 3 Dec 2026 the same game-style
    /// Home as a signed-in player (<see cref="HomeScreen"/>, Home.uxml, HomeRing: client background, logo + greeting,
    /// icons on the gold ring, Featured Today, bottom bar), switched to Explore by <see cref="IsExplore"/>:
    /// top bar = avatar, nickname, "Explore mode" chip, the local Explore Sparks, Rank (Soon), no Streak pill; under the
    /// greeting the orange banner "Create a free account to save your progress — get 100 Sparks" → Sign Up; Daily Spin,
    /// Invite Friends and Dressup carry a small lock and open the sign-up prompt; News works; Donate behind the parental
    /// gate; Quizzes and Puzzles = the lists (playing asks to sign up); Daily Challenge, Featured Today = Soon; More = Explore Settings (SatsangSpark.Core.ExploreHomeRules).
    /// It is the root screen: Back opens the exit prompt. Soft music plays here only when "Music on Home" is on.
    /// </summary>
    public class ExploreHomeScreen : HomeScreen
    {
        protected override bool IsExplore => true;

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;
    }
}
