# Milestone checklist — Unity app
## M1

### Part 1 – Project setup (branch `m1/project-setup`)
- [x] Unity version fixed to 6000.3.27f1 LTS (Unity 6.3 LTS) in CLAUDE.md and README — 6.0 LTS support ended 16 Oct 2026; Loyadham approved 6.3 LTS (6000.3.27f1) in writing on 22 Oct 2026 (project to be re-opened in 6000.3.27f1 by Abhinav)
- [x] `.gitignore`: added `*.slnx`, anchored Unity folders to the repo root; `.gitattributes` LFS rules checked
- [x] `Project.Runtime.asmdef` moved to `Assets/_Project/Scripts` (all runtime scripts compile into it)
- [x] Player settings: Loyadham / Satsang Spark, `org.loyadham.satsangspark` (to confirm), 0.1.0 (code 1 / build 1), portrait only, Android min 26 / target 36 / IL2CPP, iOS 15.0, HTTP in development builds only
- [x] `Packages/manifest.json` set for Unity 6000.3.27f1 LTS (ugui 2.0.0, test-framework 1.6.0 added directly, newtonsoft-json 3.2.2)
- [x] `ApiSettings` ScriptableObject (Development / Staging / Production) replaces the hard-coded server URL
- [x] `SendWebRequest` awaited through an explicit Task wrapper (no dependency on Unity's built-in awaiter)
- [ ] Opened and compiled in Unity 6000.3.27f1; all EditMode tests green
- [ ] Bundle ID confirmed by Loyadham; Staging/Production URLs filled in

### Part 2 – Gujarati text test (branch `m1/gujarati-text-test`)
- [x] UI Toolkit Advanced text generator + Noto Sans / Noto Sans Gujarati fallback; `GujaratiTest.unity` sample
- [x] Real-device test on **Android: passed**
- [ ] Real-device test on **iPhone: pending** (needs a Mac with Xcode)
- [x] Decision recorded in CLAUDE.md: the whole app uses UI Toolkit with the Advanced text generator

### Part 3 – App structure (branch `m1/app-structure`)
- [x] `Boot.unity` built by **Satsang Spark → Setup → Build Boot Scene**: first in the build list, `GujaratiTest.unity` unticked
- [x] `AppBootstrap`: one `ApiClient` + `AuthService`; config → minimum-version check → resume session → Home / Welcome placeholder; Update and "No internet / Try again" screens
- [x] `ScreenManager` (one UIDocument, fade, back stack, Android back button) and `AppScreen` base (UXML + USS + controller, OnShow/OnHide)
- [x] Shared UI in `AppShell`: loading overlay, toast, confirm popup, no-internet banner; safe area via `SafeArea.cs`
- [x] Localization: `en.json` / `gu.json`, `Loc.Get`, runtime language switching, no hard-coded UI text
- [x] Theme USS (cream / orange / dark text, buttons, inputs, cards); placeholder art only
- [x] Portrait first; content width capped so tablet landscape does not break
- [x] Input System package 1.20.1 added; Active Input Handling = Input System Package (New) only for the whole project (applied automatically on editor load, builds blocked otherwise), project-wide Input Actions asset assigned automatically; no old `Input` calls left
- [x] Back button: popup closes first, loading ignores it, back stack never pops the root; on a root screen "Exit Satsang Spark?" (Exit / Cancel)
- [x] Fixed: a screen shown again via Back could be hidden by its own earlier fade-out (stale scheduled callback)
- [x] EditMode tests: Loc (keys in both languages, placeholders, UXML/code keys), boot flow + version check, screen manager
- [x] `AuthService.TryResume` keeps the stored session on 5xx errors (it used to log the user out during a server outage)
- [ ] Run in Unity: setup menu, Play from `Boot.unity`, all EditMode tests green (compiled outside Unity only)
- [ ] Checked on an Android phone and an Android tablet in landscape

### Part 4 – Welcome, Language and Mode screens (branch `m1/welcome-language-mode`)
- [x] Start routes: first launch Splash → Language → Welcome; logged in → Mode (if the profile has no mode) → Home; logged out with a saved language → Welcome (`StartRoute`)
- [x] Language screen: bilingual title, English / ગુજરાતી cards with selected state, live preview, Continue saves on the device (and to the account + active profile when logged in); skipped once a language is saved
- [x] Welcome screen: logo placeholder, tagline, Log in / Create account (→ "Coming in Part 5"), "Language: …" link, UI preview in development builds only
- [x] Mode screen: Sanatan / Satsang cards, both open (no code, no approval); saved with `PATCH /profiles/{id}` `{ mode }`, kept on the device and re-sent if offline
- [x] `AppServices.Settings` (`UserSettings`): language + mode for the later Settings screen
- [x] Back: Language (first launch), Welcome, Mode (after login) are root screens → exit prompt; the others go back
- [x] `AccountView.language` matches the backend field (was `preferredLanguage`, never filled)
- [x] EditMode tests: start routes, saved language skips Language, mode saved online / offline / rejected, Loc.GetIn, keys in en + gu
- [ ] Checked in Unity (Play) and on an Android phone; Gujarati texts reviewed by Loyadham

### Design & Motion (branch `m1/design-motion`)
- [x] Theme.uss rewritten to the spec: palette, type 32/24/18/14, pill buttons 56, cards 20 + soft warm shadow, inputs 14; all values as :root variables
- [x] 1 USS px ≈ 1 dp (`UiScale`): phones ~412 wide, tablets up to 600 on the short side
- [x] Shared motion system: `Motion` (FadeIn/Out, SlideUp, Stagger, Press, Breathe, Shimmer, GlowSelect/Bloom, CountUp, Celebrate, GentleShake, PopIn), `UiFade` (screens, popup, toast, banner), `AnimationConfig` (timings, easing, colours)
- [x] Applied to Splash, Language, Welcome, Mode, Offline, Update needed, Coming soon, Home, toast, confirm popup, loading (breathing diya), no-internet banner
- [x] Soft shadows / gold glow (`ShadowLayer`), art slots with vector placeholders (`ArtLibrary`), ambient petals, all applied by class name (`Decorations`)
- [x] Reduce motion: Android "Remove animations" (JNI), iOS "Reduce Motion" (`Plugins/iOS/ReduceMotion.mm`, not yet tested on a Mac), developer toggle
- [x] UI preview → Motion preview (a button per animation, reduce-motion toggle)
- [x] Mobile scrolling everywhere: vertical only, elastic touch, thin auto-hiding themed bar (no desktop arrows, no horizontal bar)
- [x] Pill buttons drawn as true pills (radius = half height; 999px drew an ellipse), lighter button shadows
- [x] Choice cards: stacked on phones (check circle at the right), equal-height tiles only on wide screens; words never break mid-word (TextFit); Unity Toggle replaced by a themed switch (likely source of the stray dash; to confirm on the phone)
- [x] CLAUDE.md "Design & Motion" section incl. the artwork list for Om
- [x] EditMode tests: Theme.uss ↔ AnimationConfig in sync, spec values, UiScale, motion end states, decorations, choice group, art keys
- [x] Checked on an Android phone: transitions, glow select, breathe, count-up, celebrate, shadows
- [x] Scrolling fix checked on the phone
- [ ] Choice-card / word-wrap fix checked on the phone (English + Gujarati, Language, Mode, Motion preview); reduce motion on/off; Test Runner green; Om's artwork and exact colours

### Part 5 – Register, Verify email, Login, Forgot password (branch `m1/auth`)
- [x] Checked against the backend (routes + /api-docs.json): AuthService requests/responses match; added `phone` to RegisterRequest and validation `details` to ApiException
- [x] Register: account type first (Independent / Parent); Independent → neutral birthday step (age gate before any personal detail, consent age from /meta/config, "ask a parent" screen, blocked for the rest of the session); then email, password (eye) + confirm, optional phone ("for account support only"), Privacy Policy & Terms switch (links in `AppLinks`, TODO URLs), "I am 18 or older" for parents only; inline validation, button disabled until valid, language sent; 409 EMAIL_TAKEN under Email with "Log in instead"
- [x] Verify email: 6-box code (auto-advance, paste, numeric keyboard, auto-submit), resend with 60 s countdown, change email, shake on wrong code, celebrate + auto sign-in (API returns tokens), Back asks "Leave without verifying?"
- [x] Login: 401 one generic message, 403 EMAIL_NOT_VERIFIED → resend + Verify, 429 message; success → Profile setup / Mode / Home
- [x] Forgot password: same message whether or not the account exists; code + new password; "Password changed" → Login with email filled (backend signs out every device)
- [x] Busy buttons (breathing diya, no double submit), keyboard types, Next between fields, keyboard avoidance, friendly network/server messages, no secrets in logs
- [x] Profile setup placeholder ("coming in Part 6") with Log out
- [x] Birthday: themed date field + bottom-sheet date picker with Day / Month / Year wheels (full localized month names, Day follows month/leap year, last 100 years from a neutral middle year); Unity DropdownField banned (test); "Terms" link same size as "Privacy Policy" (TextFit fix); screen transitions sequential (no overlap)
- [x] EditMode tests: validation, age gate + birthday rules, error mapping, field mapping, login routing, ParseError details, dob only for independent, no secrets or DOB in logs; all keys in en + gu
- [x] Backend (branch `m1/register-dob`): independent register with `dob` only, `POST /me/profile` for Part 6
- [ ] Checked in Unity and on the phone (full flow, English + Gujarati); Test Runner green

### Part 6 – Profile setup, independent accounts (branch `m1/profile-setup`)
- [x] Checked against the backend: GET /avatars, GET /usernames/check (`available` / `reason`), POST /me/profile `{ username, avatarId, mode }`, GET /me (profiles with `ageGroup` + `mode`, `activeProfileId`)
- [x] Routing: independent without profile → Profile setup → Mode → Home; parent without children → parent placeholder (Part 8); profile without mode → Mode; complete → Home
- [x] Step 1 username: live check (500 ms debounce, stale answers ignored, answers remembered case-insensitively), ✓ Available / ✗ Already taken / ✗ Not allowed / format messages / "couldn't check" (offline: server checks on create); rules match the backend; "the only name other people will see"; no suggestions (backend has none)
- [x] Step 2 avatar: 16 from GET /avatars, 4 per row on phones, 6 when wide, gold border + glow + check bloom, big preview with the username, "Customize avatar – Coming soon" chip; Om's PNGs from `Art/avatars/<id>.png`, vector placeholder (animal / human + number) until then
- [x] Mode screen creates the profile in one request; new access token + active profile stored; 409 PROFILE_EXISTS → refresh session → Home; USERNAME_* / DUPLICATE → back to step 1 with the message; no internet → choices kept; busy button; soft celebration + "Welcome, …!"
- [x] Back: step 2 → step 1; step 1 → "Log out and come back later?"
- [x] Age-group badge (9 contract names, en + gu, from the server only); Home shows avatar, username, badge and path, rest "coming soon"
- [x] Reusable for Part 8: `UsernameField`, `UsernameChecker`, `AvatarPicker`, `AvatarImage`, `AgeGroupBadge`
- [x] `ProfileView` no longer reads `dob` (the server still sends it to the owner; the app drops it)
- [x] EditMode tests (ProfileSetupTests): username rules + reason mapping, live check (debounce, stale, cache, offline), create errors, request body, session update, routing, avatar selection + grid columns, age groups en + gu, no DOB kept or logged
- [x] Backend (branch `m1/profile-setup`): refresh moves an independent session without an active profile into its profile (PROFILE_EXISTS recovery) + tests
- [x] Compiled outside the Editor with Unity's Roslyn (runtime + EditMode tests)
- [x] Checked on an Android phone (English + Gujarati): login → username → avatar → path → Home
- [x] Fixed after the phone test: keyboard stayed open on the avatar step; Back navigated while the keyboard was open; dark blinking oval ("t e") from Unity's mobile input box / a field left focused off-screen. Now global (`SoftKeyboard`): close on screen/step change, main button and tap outside; Back only closes an open keyboard; mobile input box hidden; focus only on visible fields; `KeyboardTests`
- [ ] Keyboard fixes re-checked on the phone
- [ ] Test Runner green in Unity; checked on the phone (English + Gujarati, phone + tablet/landscape); Gujarati age-group names reviewed by Loyadham; Om's avatar artwork

### Part 7 – Parent features (branch `m1/parent`)
- [x] Backend checked; missing pieces built on backend `m1/parent` (see its MILESTONES): `POST /me/active-profile`, `POST /me/activity/heartbeat`, `GET /me/children/{id}/activity`, `POST /parent/pin/change`, username in `PATCH /profiles/{id}`, 5-minute PIN lock with tries left / retry time, first child before the PIN
- [x] "Who is playing?" (parent start): empty state → Add your first child; children without PIN → Set Parent PIN; big child cards (avatar, username, age badge, "Playing now") + Parent area (lock); Log out
- [x] Add child in steps: username (live check, "don't use the real name") → birthday (date picker, neutral, ≤ 18) → avatar → path + parental consent → server age group with a soft celebration; first child → Set Parent PIN
- [x] Parent PIN on a themed round keypad (no system keyboard): set (new → confirm, mismatch shakes), ask (tries left, locked → "Try again in X minutes" + Forgot PIN), change (current → new → confirm), forgot (account password → new PIN)
- [x] Parent area: per child avatar, username, age badge, path, "Today: N min", 7-day bar chart; Add child, Edit child (username, avatar, path), Change PIN, Who is playing?, Log out; locks after 5 min idle, in the background and on leaving
- [x] Switching: child Home → "Switch player" → Who is playing?; another child or the parent area needs the PIN; first pick after a password login needs none; new access token per profile
- [x] Daily time: beats only in the foreground with a child active, queued offline (≤ 23 h), sent for the active profile only
- [x] Back: parent area → Who is playing?; child Home is a root (exit prompt, never the parent area without the PIN); keyboard rule unchanged
- [x] `ApiClient` refreshes + retries only on token errors (a wrong PIN was being sent twice)
- [x] EditMode tests (`ParentTests`): PIN flow states, PIN errors, switch rules, parent routing, lock, heartbeat queue, chart, edit-child name, no PIN/DOB in logs or device storage; all keys en + gu; compiled with Unity's Roslyn
- [x] Phone-test fixes (26 Oct 2026): the dark "P / I" oval was the toast squashed to one letter per line (its shadow was a child of the toast Label, so the Label stopped measuring its text): the toast is now a box around a plain Label, sized to its text (min 200 dp, max screen − 32 dp, centred), `ToastTests` + UI preview "Check toast size"; Unity's mobile input box hidden for every TextField in one place (`SoftKeyboard.Configure` / `CreateField`, shell guard), keyboard closed when a screen, step or popup hides, test that no app code creates a TextField any other way; child Home shows only "Switch player" (path and language per child in Edit child, behind the PIN; independent Home unchanged); "Log out" on Who is playing? asks for the PIN while a child is active; Change PIN hides "Forgot PIN?" once the current PIN is accepted (checked with the server first); Edit child: "Save changes" footer (disabled until a change), username / avatar / path / language, "Saved" toast, "Discard changes?" on Back; PIN lock: "Try again in 5 minutes" with a live countdown, keypad disabled, "Forgot PIN?" kept
- [ ] Test Runner green in Unity; checked on the phone (English + Gujarati); consent wording from Loyadham's counsel; Gujarati texts reviewed

### Part 8 – Settings, Change password, Delete child, Delete account (branch `m1/settings-delete`, contract 3.1 / 3.4 / 3.5)
- [x] Backend `m1/settings-delete` (see its MILESTONES): `DELETE /me` deletes at once (shared `deleteAccountCompletely`, every session ended, completed `app` row in the history), `DELETE /profiles/:id` (PIN, parent area), `POST /me/password` (others logged out, this device kept), `PATCH /me/settings`, 401 `ACCOUNT_DELETED` for tokens of a deleted account
- [x] Settings (gear on Home; "Settings" in the parent area): independent opens directly, a parent's child gets the Parent PIN first (then the parent area); Language, Path (independent only), Change password, Privacy Policy + Terms behind a parental gate ("Ask a grown-up: what is 7 × 8?"), Open-source notices (Noto Sans + Noto Sans Gujarati with OFL texts, Newtonsoft.Json MIT, Unity Input System), Log out, Delete account (red, last). Home lost Path / Language / Log out
- [x] Change password: current, new, confirm (Register rules, must differ), "Password changed" toast, stays logged in (new access token)
- [x] Delete child: Edit child → "Delete this profile" → PIN → what is lost → type the child's username → "Delete permanently" → parent area; already deleted / no internet / PIN changed handled
- [x] Delete account: what is lost ("All X child profiles will also be deleted" for parents), "cannot be undone", password, red "Delete permanently" → loading → this device cleared (tokens, cached account, queued daily time, unsent choices) → farewell → Welcome; wrong password, no internet ("Nothing was deleted"), already deleted (farewell from any screen via `ApiClient.AccountGone`)
- [x] EditMode tests (`SettingsTests`): routing to Settings (PIN for parents), parental gate, change-password rules, delete warnings + username confirm, error mapping, session/device cleanup, screens (red buttons, what is lost, contract 3.4 wording), licences load, no passwords/PINs kept or logged; all keys en + gu; compiled with Unity's Roslyn
- [x] Phone-test fixes (27 Oct 2026): safe area now includes Android's navigation bar (read from the OS, `SystemInsets`; Screen.safeArea missed it, so "Delete account" sat behind the 3-button bar) for every screen; keyboard scrolls only as far as needed and hides decorative hero art, so Change password's title stays in view; text fields app-wide (`TextEditing`, through `SoftKeyboard.Configure`): placeholder hides on focus, cursor at the end on focus, no select-all on tap, the on-screen selection is handed to the keyboard (Backspace / typing replaces it; a keyboard that edits at its own cursor is corrected), long press → Select all / Copy / Paste bubble (no Copy in password fields), saffron cursor + selection colour; tests in `TextEditingTests`
- [ ] Phone re-test of these fixes with Samsung Keyboard and Gboard
- [ ] Optional (not built): Language and Path in Settings as a bottom-sheet picker instead of the onboarding screens
- [ ] Test Runner green in Unity; checked on the phone; Privacy Policy / Terms URLs from Loyadham's counsel (`AppLinks`); Gujarati texts reviewed

### Part 9 – Security & privacy before release (branch `m1/security`, contract Section 4)
- [x] Secure token storage: refresh token in the Android Keystore (AES-256-GCM, own Java plugin, no third-party code) / iOS Keychain (`kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly`, `.mm` plugin) / editor + desktop fallback (development only); access token in memory only; `PlayerPrefsTokenStore` removed
- [x] Migration: a refresh token or queued daily time in plain PlayerPrefs is moved once and deleted (dropped, never left in plain text, if secure storage refuses); a new install wipes Keychain items left by a deleted install (iOS keeps them)
- [x] Queued daily time (`ss_activity_beats`) moved to secure storage; the account and profiles were never cached on the device (memory only); plain PlayerPrefs keep only the language, unsent language/mode choices and the "secure storage ready" flag (no DOB, email, username or token)
- [x] Secure storage cleared on log out (new `AuthService.SessionForgotten` also drops queued daily time), account deletion and "already deleted"
- [x] Privacy audit: every log call scanned (runtime + editor, `[Boot]` included): no DOB, PIN, password, code, email, token or field value (`SecurityTests`); native plugins never log
- [x] Packages and plugins reviewed: Input System, Newtonsoft.Json, Test Framework, uGUI, IDE integrations (editor only), Unity built-in modules; plugins `ReduceMotion.mm`, `SecureStore.mm`, `SatsangSecureStore.java` (all ours). None collect analytics, ads or tracking. Unity Services, Analytics, Cloud Diagnostics, Engine Diagnostics, Insights, Ads and Performance Reporting are off (tests + build check); hardware statistics (`submitAnalytics`) set to 0. Open-source notices unchanged (nothing third-party added)
- [x] Release builds: Production API over https only (selected environment ignored; the build stops without an https Production URL), "UI preview (developer)" removed from Welcome / Home (`BuildMode.DevOnly`), `[Boot]` logs off, only errors/exceptions logged, debug build options and test scenes stop the build (`ReleaseChecks`); development builds unchanged; README "Release build" checklist
- [x] EditMode tests (`SecurityTests`): TokenStore save / load / clear / migration / failing store / new install, daily-time move + clear, plain storage, log scan, tracking settings + packages, plugin list, https-only release URL, release build checks, dev-only UI
- [x] Compiled outside the Editor with Unity's Roslyn (runtime for Editor / Android / iOS, editor, EditMode tests); Java plugin compiled with Unity's JDK against android-36; scan logic run on the project files
- [ ] Test Runner green in Unity
- [ ] Android phone: update over the Part 8 build keeps the login (migration); login survives a restart; log out / delete account, then restart → Welcome; release build without the UI preview button
- [ ] iPhone (needs a Mac with Xcode): `SecureStore.mm` compiles, login survives a restart, reinstall → logged out, log out clears the Keychain item
- [ ] Production URL from Loyadham / hosting; confirm hardware statistics can stay off with the project's Unity licence

### Startup flow, Steps A + B – brand, Welcome, Explore mode (branch `m1/startup-flow`, client change 28 Oct 2026; app only, no backend change)
- [x] Brand colours in one place (Theme.uss `--color-navy*`, `--color-brand-orange`, `--color-orange-*`, `--color-on-navy*`, `--color-content-bg` = `AnimationConfig`; test); exact client codes still to come
- [x] The Spark: vector placeholder (4 curved points, orange → gold, bright centre, soft glow, breathing); `Art/spark.png` / `Art/logo.png` replace it when Om delivers
- [x] Splash: deep navy gradient, breathing Spark, "Satsang Spark" ("Spark" in orange); never delays boot; navy backdrop, so no cream flash between navy screens
- [x] Language: first screen on first launch, navy, two large cards with orange selection glow, orange Continue
- [x] Welcome: navy gradient + orange glow + slow embers, "English | ગુજરાતી" toggle (switches every text at once), breathing Spark, "Welcome to Satsang Spark", three cards (Explore / Sign Up orange gradient + glow / Login) staggering in, press = soft scale + highlight; Sign Up → existing account-type step, Login → existing Login; centred max 480 dp on tablets
- [x] Navy header card + light #F7F8FC background on Sign Up (account type, birthday, form) and Login; forms unchanged
- [x] Explore info (navy): the agreed text + 5 benefit icons (icons instead of emoji: Noto Sans has none), "Sign Up & Get 100 Sparks" → Register, "Continue Exploring" → setup
- [x] Explore setup: nickname (username rules, device check only, "Only this nickname is shown") → avatar (16, no server) → Start; nothing personal asked or sent
- [x] Explore profile on the device only (`ExploreStore`: nickname, avatarId, language, mode default Satsang, createdAt); restart → Explore Home (also offline; an account session wins)
- [x] Explore Home (root, Back → exit prompt): avatar, nickname, "Explore mode" chip, path, sign-up banner, Sparks / Leaderboard tiles → "Coming in Milestone 2", coming-soon card
- [x] Explore Settings: Language, Path (device only), Privacy Policy / Terms (parental gate), Open-source notices, Create account, Leave Explore mode (confirm → deleted → Welcome); no password / PIN / delete-account items
- [x] `IExploreHandover` (Prepare / Complete) + TODO for moving Explore data into a new account at sign-up
- [x] Editor menu **Satsang Spark → Dev → Reset to First Launch**
- [x] EditMode tests (`StartupFlowTests`, `DesignMotionTests`, `SecurityTests`): first launch → Language → Welcome, Welcome routing + layout, Explore info / setup / settings, Explore store (save, restart, rules, no personal data, leave, handover), brand colours, keys in en + gu without emoji, nickname never logged; compiled with Unity's Roslyn; key / art checks run on the files
- [x] Checked on an Android phone (29 Oct 2026): brand, Welcome, Gujarati, Explore info / setup / Home, "Coming in Milestone 2", Explore Settings, Leave Explore, reopen to Explore Home
- [x] Phone-test fixes (29 Oct 2026): Backspace / Delete on a selection clears it with Samsung Keyboard too (edits outside the selection are redone on it; a Delete key that changed nothing deletes the selection), every TextField provably uses `TextEditing`; confirm popup buttons stack full width when a text does not fit ("Leave and delete"); "Already have an account?" / "New here?" + a separate link button ("Log in" never splits); account type "Just me" / "Parent" + hints; navy fields (dark input, light label / hint / placeholder in every focus state); disabled primary on navy = orange 35 % + white 60 %; light-grey placeholders (#9AA3B5) everywhere; parental gate in the brand look (navy header, light card); 28 dp Spark in a navy circle on the Explore banner and the Sign Up button; `StartupFixTests`
- [x] Samsung text-field test (30 Oct 2026): nickname select + Backspace works; Login email / password did not. Fixed for every field: delete keys read from every source (all keyboards, `\b`, UI Toolkit keys), a recent delete key settles the whole-text case, each key acts once; `TextFieldPathTests` (every `FieldKind`, UXML and code fields use the nickname's editing path)
- [x] Password eye always visible (outline eye / eye with a slash, full strength, 24 dp in a 44 dp tap area, toggles on the press, icons stacked: no blink); Copy never offered on a password field, also when revealed. Phone re-test (Samsung, English + Gujarati) open
- [x] Text and cursor vertically centred in every single-line field (empty and filled); the Paste bubble only on a real long press (lost release / scroll ends the press)
- [ ] Phone re-test of these fixes (Samsung Keyboard + Gboard, English + Gujarati, 360 dp)
- [ ] Test Runner green in Unity; checked on the phone (English + Gujarati, phone + tablet/landscape)
- [ ] Not built yet (later steps): Sparks (Milestone 2)

### Startup flow, Step C – Sign Up fields + 100 Sparks (app `m1/startup-flow`, backend `m1/signup-fields`)
- [x] (b) "Your details" for both account types: first name, last name (backend rules mirrored), gender chips (Male / Female / Prefer not to say), "Private — only your username is shown to others."; independent order Birthday → Details → Email/password, parent Details → Email/password (+ 18+); server field errors return to the details step; phone field removed from Sign Up; en + gu
- [x] (c) After email verification: "You've earned 100 Sparks!" (navy, big breathing Spark with glow, +100 count-up, celebration, our Spark icon instead of an emoji, "Your Sparks will be ready when Sparks launch.") → Continue → signed-in start (Profile setup / "Who is playing?"); Home shows "100 Sparks reserved" from `GET /me` `signupBonus` (pending; not while a parent's child plays)
- [x] (d) Explore → account: Profile setup suggests the Explore nickname as the username (live-checked), selects the Explore avatar, Mode pre-selects the Explore path; after the profile is created the account gets the Explore language and the local Explore profile is deleted (independent accounts; a parent account keeps it on the device)
- [x] (e) EditMode tests `SignupTests` (names = backend rules incl. Gujarati, gender, order: age gate before details, parent without birthday, chips / no Toggle / no Dropdown / no phone, request JSON, server field errors → details step, 100 Sparks chip + GET /me parsing, reward screen (navy, Spark icon, no emoji), hand-over (pre-fill, own choice wins, delete after the profile), en + gu keys, no names / gender / DOB / email / password logged or stored on the device); backend 73 tests pass
- [ ] Test Runner green in Unity (compiled outside Unity for Editor / Android / iOS; NUnit not run here); phone test of Step C
- [ ] Questions for Loyadham: which profile of a parent account receives the 100 Sparks in M2; Gujarati wording of the new texts
- [ ] Gujarati texts reviewed by Loyadham; exact brand colour codes from the client; Om's Spark / logo / icon artwork

### Startup flow, Step D + E – Profile country, language step, Remember me (app `m1/startup-flow`, backend `m1/signup-fields`)
- [x] (0) Password eye: toggles on the press (the release can be lost on phones), one toggle per tap, icons stacked (visibility only, no blink), clean outline icon; same FormField eye on every password field
- [x] (a) Backend `profiles.country` (ISO 3166-1 alpha-2, 249 codes, private; optional in the API for now)
- [x] (b) Profile setup order Username → Country / region → Avatar → Language preference → Path → Home (`ProfileSetupFlow`); country pre-selected from the device region (`DeviceRegion`), searchable themed list (`CountryPickerScreen`: Suggested = device country + India, USA, UK, Canada, Australia; all 249 in en + gu, search by local / English name, code, "usa" / "uk"), "Private — used for age rules and local content.", always sent; language cards pre-selected from the app language, a tap switches the app at once. Add child: + Country and the child's language steps (the parent's app does not switch). Settings: Country / region row (independent accounts; a child's country in Edit child, parent area / PIN). Country is changed online only (never queued in plain device storage)
- [x] (c) Login "Remember me" (themed switch, on by default): on = as before (refresh token in secure storage); off = session only while the app runs (`ITokenStore.Persist`: never written, any stored token deleted), next start → Welcome; password never stored; Forgot password unchanged
- [x] (d) EditMode tests `ProfileCountryTests`: setup order (flow + UXML), Continue rules, country always sent, 249 codes, pinned / device default (culture names need a region: "gu" is not Guam), search (Gujarati, English, code, usa / uk, accents), sorting, en + gu names for every code, picker used everywhere, language step switches the app, Add child steps (the parent's app does not switch), Edit child diff, Settings row + online-only save, Remember me on / off / clears a stored token, themed switch, password never stored, nothing personal logged. Core logic also run outside Unity (console harness) and the localization rules checked with node
- [x] After any login / sign-up the local Explore profile is deleted (hand-over data kept in memory for Profile setup only); log out clears a leftover one; a restart never opens Explore Home after signing in (`ExploreHandoverFlow.AfterSignIn`, tests in `SignupTests`)
- [x] Android build failures ("ManagedStripped failed" / "Fatal error in Unity CIL Linker" / Gradle hs_err): diagnosed from Editor.log as out-of-memory (0.9 GB commit free on a 7.8 GB RAM PC), not stripping. `BuildChecks` stops Android / iOS builds early below 4 GB free (`BuildMemory`), managed stripping Low with `Assets/link.xml` keeping `Project.Runtime`, `CommandLineBuild` (Development / Release apk), crash dumps git-ignored, README section; `BuildSetupTests`
- [ ] Development + Release Android builds verified after deleting Library/Bee (Release needs the https Production URL)
- [ ] Test Runner green in Unity (compiled outside Unity for Editor / Android / iOS; NUnit not run here); phone test of Steps D + E
- [ ] Gujarati country names and new texts reviewed by Loyadham; ask Loyadham whether the country should become required in the API

### Startup flow, 30 Oct – final logo (client feedback; app `m1/startup-flow`)
- [x] (a) Final logo: `Art/logo.png` 1024, transparent, trimmed and centred (layered Spark, no white halo). Large slots: Splash, Language, Welcome, Congratulations, Sparks reward, empty states (Home and Explore Home coming-soon card, Who is playing? with no children, ask-a-parent). Small icons stay `spark` / `spark-small` / `spark-tiny` (chips, list icons, buttons, loading). `logo` does not fall back to `spark`
- [x] (b) Minimal glow: large logos use a short rim (90% of the hero, opacity 0.4). Explore info icons, the Sparks and Explore chips, and the Explore banner use a very soft 4 px halo. Values live in Theme.uss and AnimationConfig
- [ ] Phone check: final logo on Splash, Language, Welcome, Congratulations, Sparks reward and an empty state; simple Spark still on a chip, the Explore list and loading; glow is a short rim on the big logo and a faint halo on the list icons, chips and banner

### Client changes 30 Oct 2026 (app `m1/startup-flow`, backend + admin `m1/client-30oct`)
- [x] Glow (phone test 30 Oct): no solid disc anywhere; large logos get a very soft radial gradient (peak 0.25, smooth to 0); no glow behind the Explore compass; layered logo for Spark slots from 32 dp; disabled primary on navy = opaque faded orange `#E08F52` + white 60 %
- [x] Explore setup: Nickname → Avatar → Path (Sanatan / Satsang cards) → Start, "Step X of 3"; the path is saved in the Explore profile
- [x] Explore progress record (`ExploreProgress`, versioned): nickname, avatarId, path, language + Sparks / purchases / scores / progress lists, each entry with a unique transaction id (`IExploreProgressWriter` for Milestones 2–3); nothing personal
- [x] Sign Up from Explore does not start over: Just me → Birthday → Your details → Email/password → Verify → 100 Sparks → Referral → Username (pre-filled with the nickname, live-checked) → Country → Language → Congratulations → Home; no Avatar / Path step. `POST /me/explore-import` after the profile is created; the Explore record is deleted only after success (retried at the next launch). Parent: "Use your Explore progress for your first child?" (Yes → pre-filled Add child + import into that child; No → kept on the device)
- [x] Referral: "Have a referral code?" after the 100 Sparks (Apply code / Skip for now, "+25 Sparks reserved", friendly errors); Settings "Enter referral code" (within 48 h) and "My referral code" + Share (behind the parental gate for parent accounts and child profiles); en + gu
- [x] "Step X of N" + progress dots on every sign-up / setup screen (Just me 11, from Explore 9, Parent 5, Explore setup 3, Add child 6); back arrow (top-left, 44 dp, light on navy) on Account type, Birthday, Your details, Email/password, Verify (asks "Leave without verifying?"), Referral, Profile setup, Path, Explore setup, Add child, Forgot password: the same as Android Back; none on root screens
- [x] Login / codes checked: email codes only for the first verification, password reset and `EMAIL_NOT_VERIFIED`; a normal login never asks for one. Fixed: a login with Remember me off that needed verification was remembered anyway
- [x] EditMode tests `ClientChangesTests` (plus the glow tests in `DesignMotionTests`); compiled for Editor / Android / iOS, pure logic run in a console harness. NUnit not yet run in the Unity Test Runner
- [ ] Phone test of the whole 30 Oct list (en + gu); Unity Test Runner
- [ ] Questions for Loyadham: which profile of a parent account gets the referral +25 / sign-up 100 Sparks in M2; `referral_max_per_referrer` (unlimited for now); Gujarati review of the new texts

### Client changes 3 Nov 2026 (app + backend `m1/client-3nov`)
- [x] (a) Avatars: the client's 16 by id — 1 Shadow … 10 Coco (animals), 11 Young Boy … 16 Lady (people) — names in en + gu; backend migration 010 (keys, labels, kinds; ids unchanged). Now matches the contract's 10 animal / 6 human
- [x] (b) Avatar grid like the client's mockup: 4 per row, round framed picture, navy name pill, cream card, selected = orange glow + check, orange "Continue →" (`ButtonArrow`); Sign Up step 4, Explore setup, Add child, Edit child
- [x] (c) Two languages: "App Language" / "એપ ભાષા" first after Splash (menus); "Content Language" / "સામગ્રી ભાષા" per profile (questions, games, PDFs, learning) — never changes the menus; Settings rows "App language" + "Content language", Edit child section; backend `profiles.content_language` (migration 011)
- [x] (d) Congratulations with the mascot: navy, cream speech bubble with the name in orange, gentle hop + wave on a soft gold ring (reduce motion: still), "+100 Sparks", "Let's start →"
- [x] (e) Sign Up in 4 steps ("Step X of 4"): About You (type, birthday first for Just me — details only at/over the consent age —, names, gender; Parent: 18+), Create Your Account (email, password, username, privacy; email code on the same step), Your Preferences (path, content language, country; Parent: app language), Avatar & Finish (avatar, optional referral code) → Congratulations → Home / "Add your first child". Same API calls. Explore: nickname pre-filled, path and avatar not asked again
- [x] (f) EditMode tests `ClientChanges3NovTests` + the updated sign-up / language tests; every new text in en + gu; no personal data in logs. Compiled for Editor / Android / iOS outside Unity; NUnit not run in the Unity Test Runner here
- [x] Phone test 3 Nov, parent flow: Add child asks the Content language right after Country (Step 4 of 6); child cards show "App: …" + "Content: …"; parent Settings: note + link to Parent area → Edit child, and "Content language for {child}" when opened while a child was playing; parent step 4 "You're all set! Next, add your first child." (`ParentContentLanguageTests`)
- [x] Add child in 3 steps ("Step X of 3"): About your child (username + birthday) → Preferences (country, content language, path) → Avatar & finish (avatar + consent); Edit child in the same groups (`ParentContentLanguageTests`)
- [ ] Unity Test Runner green; phone test of (a)–(e) in en + gu (incl. tablet landscape for the avatar grid and Congratulations)
- [ ] Questions for Loyadham: parent step 3 shows the app language (a parent has no profile of their own) — OK?; Gujarati review of the avatar names and new texts; avatar-grid mockup file (only the Congratulations mockup was in `client-art`)

### Client changes 21 Nov 2026 (app `main`; backend Part 3A student status, migration 016)
- [x] New client path card images (en + gu, frame inside a transparent margin, same size in both languages) and mascot (feet on the platform) (`ClientImages21NovTests`)
- [x] Login "Remember me" works across restarts: switch remembered (default on), email pre-filled when on, off → next start opens Login with no session; log out clears tokens (`RememberMe21NovTests`)
- [x] Loyadham Online Classes: Sign Up step 4 of 5 (Just me), Add child step 3 of 4 (child wording), follow-up only after "No" (+5 Sparks badge, interest form button only with a URL), saved after the profile exists (PUT /profiles/{id}/student-status, retry on errors, 409 → refreshed); status chip + change in Settings (independent) and Edit child, chip on the parent-area child cards; verified / confirmed read-only (`StudentStatus21NovTests`)
- [ ] Unity Test Runner green; phone test (en + gu) of the new step, the Settings / Edit child rows and Remember me
- [x] The admin's result shows in the app: profile data refreshed on Home, Who is playing?, Parent area, Settings, Edit child and on resume; "110 Sparks reserved" on Home (sign-up + student), "+5 Sparks reserved" on child cards, chips update, one-time "verified student" / "interest confirmed" card on Home; backend `studentSparksReserved` per profile and in the parent report; row title never cut (`StudentResult21NovTests`)
- [ ] Gujarati review by the client of the new `student.*` texts (written by us)

### Features
- [ ] Project setup, folder structure, scene flow, Git LFS
- [ ] English/Gujarati text + Gujarati shaping plugin, real-device sample (iPhone + Android) in week 1 — Android done, iPhone pending
- [x] API client, token storage, min-app-version check (written, not yet compiled in Unity)
- [x] Register (independent / parent), verify email, login, forgot/reset password — app (Part 5) + backend `m1/register-dob`
- [x] Avatar picker (16), DOB/age group, username availability check — Part 6 (child profiles: Part 8)
- [x] Parent PIN, child profiles, profile switching, activity heartbeat — Part 7 (`m1/parent`)
- [x] Account/profile deletion screens — Part 8 (`m1/settings-delete`)
- [ ] Wireframes + visual design approved by Loyadham
- [ ] Verified by Abhinav and merged

## M2

### Chunk 2.2A – Sparks in the app (app `main`; backend chunk 2.1: GET /profiles/{id}/sparks, /sparks/history, `sparksBalance` in profile responses)
- [x] Every "Sparks reserved" text replaced by the real balance: Home top-bar chip, parent-area child cards ("120 Sparks", each child's own), celebration card "+10 Sparks added"; referral "+25 Sparks added" once credited ("reserved" only while the account has no profile yet); Congratulations keeps "+100 Sparks" now that the bonus is credited to the new own profile
- [x] Home top bar (contract 6.7): avatar, username, age group, path + Sparks chip (Spark icon + number, 44 dp tap area) → My Sparks
- [x] My Sparks (festive, back arrow): balance (big), lifetime earned, lifetime spent, pending only when > 0 ("Waiting for verification"), history (icon, title per type, +/− in green / red, local date and time), 25 per page + "Load more", empty state, offline / error + Try again
- [x] Balance refreshed when Home opens, on app resume and after rewards (referral, Explore import, student result); cached value shown first (secure storage, cleared at log out / deletion), offline = cached + small "offline" note (`Core/Sparks.cs`)
- [x] EditMode tests `Sparks22ATests` + updated `SignupTests` / `StudentResult21NovTests`; not compiled or run here (Unity Test Runner to do)
- [ ] Unity Test Runner green; phone test (en + gu, tablet landscape) of the chip, My Sparks and the offline note
- [x] Fixes: Pending row and offline note hidden from creation (`StartsHidden`), shown only when pending > 0 / on a network failure; a server error (4xx / 5xx) keeps the cached balance and shows "Try again" (`sparks.balance_error`), never "offline"; card-size test checks alpha + ratio (1.9–2.3, en ≈ gu ± 2 %) instead of exact pixels
- [ ] Gujarati review by the client of the new `sparks.*` texts, `referral.success_added`, `sparks.balance_error` and `home.coming_soon` (written by us; list in `Sparks22ATests.GujaratiNeedsClientReview`)

### Chunk 2.3B – Home tab in the app (app `main`; backend chunk 2.3A: spin, streak, news, feedback, donate; `docs/postman-home.md`)
- [x] Home on the client's festive background; the top bar stays (avatar, username, age group, Sparks chip → My Sparks)
- [x] Sections (festive navy cards, en + gu): Daily Spark Spin, Streak Bonus, News & Updates, Invite Friends (existing referral), Feedback, Donate, Coming Soon cards (Leaderboards, Customize Profile Avatar, Music until 2.4)
- [x] Daily Spin screen: the server's wheel segments, Spin → POST with a new transactionId (kept in secure storage; the SAME id after a network error), the wheel slows down onto the server's segmentIndex, "+X Sparks added", balance refreshed; not available → countdown to nextAvailableAt on the server's clock (`/meta/config` serverTimeUtc offset; at zero the server is asked again); reduce motion: no turning (`Core/Home.cs`, `UI/Home/SpinWheel.cs`)
- [x] Streak: check-in when Home opens (at most every 10 min) and on app resume, for the playing profile; card with the streak, 7 day dots, unclaimed bonus + Claim (same transactionId rules), today's / tomorrow's bonus, the gentle "a missed day starts again" note and the lost bonus after a break
- [x] News: list (pinned first, newest first, 20 per page + Load more), detail view, Gujarati → English fallback (content language), pull to refresh (also on Home), first page cached, also in Explore mode (Explore Home card)
- [x] Feedback: Bug / Idea / Other chips, message 1–1000 with a counter, Send; thank-you, rate-limit and error messages; child profiles see "Please don't write your name, phone number, address or school." above the box; app version + device model sent, the message never logged
- [x] Donate: hidden without `donateUrl`; opens the browser; a child playing needs the Parent PIN (verified on the server, the child keeps playing). Invite Friends for a child playing: also behind the Parent PIN (it shares the parent account's referral code) — please confirm (not in the brief)
- [x] Only the active profile spins / claims (rewards hidden in the parent area); 403 PROFILE_NOT_ACTIVE → a friendly message + profile refresh; offline → cached spin / streak / news, Spin and Claim disabled with "Connect to the internet"
- [x] EditMode tests `Home23BTests`; `SetupBackground16NovTests` now lists Home as festive; not compiled or run here (Unity Test Runner to do)
- [ ] Unity Test Runner green; phone test (en + gu, tablet landscape, reduce motion) of the wheel, streak claim, news pull-to-refresh, feedback, donate PIN
- [ ] Gujarati review by the client of the new `home.*`, `spin.*`, `streak.*`, `news.*`, `feedback.*` texts and `pin.title_donate` / `pin.title_invite` (written by us; list in `Home23BTests.GujaratiNeedsClientReview`)
- [ ] Art from Om: a flame icon for the Streak card (the `ember` placeholder is used) and icons for Music / Customize Profile Avatar (`comingsoon` placeholder)

### Chunk 2.4B – Audio & background music in the app (app `main`; backend chunk 2.4A: GET /music, /meta/config jingleUrl + jingleVersion; `docs/postman-music.md`)
- [x] One persistent `AudioManager` (on AppBootstrap's object, adds the AudioListener Boot.unity lacks): a music source (loops, fades, its own volume) and a sound-effects source (its own volume) (`Core/AudioManager.cs`, rules in `Core/Audio.cs`)
- [x] Music & sounds screen (`MusicScreen`) from Settings ("Sound" row, also Explore Settings) and the Home "Music" card (no longer Coming Soon; shows Off / No Music / the track): Music On/Off, one of up to 3 featured tracks (slot order, title in the app language, duration, "Saved for offline") or "No Music" (always offered; the only card when no tracks are uploaded), "Music on Home" (soft, default off) and Sound effects On/Off; the chosen track plays on that screen so it can be heard; all remembered per device (`AudioPrefs`, plain prefs, nothing personal)
- [x] Games / puzzles: `App.Audio.PlayGameMusic()` / `StopGameMusic()` (music on by default there; developer buttons in UI preview until the games exist); Home and Explore Home play softly only with "Music on Home"
- [x] Offline cache by id + version (`Application.persistentDataPath/audio`, "track_<id>_<version>.<ext>", ".part" until complete and the announced size): the chosen track first, then the others; a track not cached yet is streamed meanwhile; old versions / removed tracks deleted only after a fresh list from the server; the list itself saved for offline
- [x] Opening jingle once per app start when sound effects are on: a cached one at once (offline too), else streamed if /meta/config answers within ~6 s, then cached by jingleVersion (a new version replaces the old file; none uploaded = no sound, its file deleted)
- [x] Sound effects: button tap (every enabled button, one handler on the shell), Daily Spin, rewards (spin result, streak claim, student celebration) with placeholder WAVs in `Audio/Resources/Audio/Sfx` (soft generated tones, replace with Om's sounds: same names)
- [x] Music pauses in the background and resumes after; silent mode: Android silent / vibrate mutes effects and the jingle (ringer mode, JNI); iPhone: Unity's Ambient session (Mute Other Audio Sources off) is muted by the Ring/Silent switch
- [x] Texts en + gu; EditMode tests `Audio24BTests` (+ `Home23BTests` updated: Music is no longer Coming Soon); not compiled or run here (Unity Test Runner to do)
- [x] Onboarding sounds (30 Nov 2026; backend /meta/config onboardingUrl / onboardingVersion, congratsUrl / congratsVersion, null = not uploaded): the onboarding loop plays softly (Music switch) on Welcome, Language (first launch), Login, Forgot password, Sign Up, Verify email, the age gate, profile setup, Path after sign-up, Explore setup / info, Add child and Congratulations (per screen: `AppScreen.Onboarding` On / Off / Keep, applied by `ScreenManager` → `AudioManager.ScreenShown`; pickers and gates keep it); fades out when Home opens or a game starts (the old sound fades before the next loads); the congrats sound plays once on the Congratulations page (Sound effects switch, silent mode); both cached by version like the jingle (old versions deleted, none uploaded = silence and the file deleted); EditMode tests `OnboardingSound30NovTests` (not compiled or run here)
- [ ] Unity Test Runner green; phone test (Android + iPhone): streaming, looping a streamed track, M4A (AAC) playback, silent mode, background pause, jingle timing, onboarding loop fade to Home / games, congrats sound
- [ ] Gujarati review by the client of the new `music.*` texts and `settings.sound` (written by us; list in `Audio24BTests.GujaratiNeedsClientReview`)
- [ ] Sounds from Om (tap, spin, reward) and a music icon for the Home card (`comingsoon` placeholder)

### Chunk 2.5B – Dress Up in the app (app `main`; backend chunk 2.5A: GET /dressup/idols, /profiles/{id}/dressup, buy, shangars; `docs/postman-dressup.md`)
- [x] Home "Dress Up" card (with the rewards: only for the profile playing, until the bottom-nav redesign) → Dress Up (festive): Thakorji Shangar / Krishna Shangar tiles from the server's catalogue (the base, or the look being dressed, from thumbnails), Previous Shangars, and greyed Coming Soon tiles: Backgrounds, 10-Second Shorts, Abhishek, Dhyan (`DressUpScreen`)
- [x] Dressing screen (`DressingScreen`): big preview = base + one layer per category in the server's layer order, all canvas-sized and scaled together, item offset applied (x → right, y → down, in % of the canvas) (`UI/DressUp/ShangarPreview.cs`); category tabs with the catalogue's Gujarati names (wrap, no sideways scroll); 4-per-row item grid: owned / free → tap to wear, tap again to remove; locked → price chip → "Buy X for N Sparks?" → POST …/buy with a transactionId (kept in secure storage, the SAME id after a network error) → balance updated at once (Sparks) → item worn; not enough Sparks → popup with the price, the balance and "Earn Sparks" (→ Daily Spin); already owned / item unavailable / only the active profile can buy → friendly messages
- [x] Save Shangar → POST …/shangars (one item per worn category of that idol); the look being dressed is kept per profile and idol on the device (secure storage) and comes back next time
- [x] Previous Shangars (`ShangarGalleryScreen`): newest first, "N of 50 saved", preview rendered from the thumbnails' layers, save date, Download (the look rendered on the device at the full canvas size, e.g. 2048 × 2048, as PNG with transparency, saved to the phone gallery: Android 10+ MediaStore Pictures/Satsang Spark without permissions; iOS `Plugins/iOS/PhotoSaver.mm` + Info.plist add-only usage text via `Editor/IosPhotoPermission.cs`), Delete (confirm)
- [x] Offline: the catalogue (public: plain prefs) and each profile's owned items / saved looks (secure storage, cleared at log out) are shown from the device; every base / item / thumbnail PNG cached by id + version in `persistentDataPath/dressup` (`.part` until complete; old versions deleted only after a fresh catalogue); owned items' big pictures are fetched when the dressing screen opens online; buying, saving and deleting need the internet (disabled with a message); Download works offline when the pictures are on the device
- [x] Placeholder art and real art are the same kind of file (no special code; a re-upload is a new version → downloaded again)
- [x] Texts en + gu; EditMode tests `DressUp25BTests` (layer order, offsets, compositor, buy flow + idempotent retry, locked state, save / delete, download render size, offline, file names / prune); `SecurityTests.KnownNativePlugins` lists `PhotoSaver.mm`; not compiled or run here (Unity Test Runner to do)
- [ ] Unity Test Runner green; phone test (Android + iPhone, en + gu, tablet landscape): preview alignment with real art, buy + retry, save, Download to the gallery, offline wear
- [ ] Gujarati review by the client of the new `dressup.*` texts and `home.section_dressup` / `home.dressup_hint` (written by us; list in `DressUp25BTests.GujaratiNeedsClientReview`)
- [ ] Questions for Loyadham: (1) offset direction — the app reads y as downwards (image coordinates); please confirm the admin uses the same; (2) Download is a PNG (keeps transparency, ~2–6 MB) — JPG wanted instead (white background)?; (4) a saved Shangar with an item the admin later deactivated is drawn without that item (the catalogue no longer lists it)
- [x] Fix (1 Dec 2026): Download on Android 8–9 (API 26–28) never asks for a storage permission: the PNG goes to the app's cache (`cache/shangars`) and the system share sheet opens (ACTION_SEND, content:// link from our FileProvider `Plugins/Android/SatsangShare.androidlib`, read access for the chosen app only) so it can be saved to Photos / Drive / WhatsApp; Android 10+ also shares when the gallery save fails; Android 10+ and iOS keep the gallery save (`GalleryRules`, tests in `DressUp25BTests`; not compiled or run here; the androidlib's Gradle build is untested until the next Android build)
- [ ] Art from Om: icons for the Dress Up card and the Coming Soon tiles (`lotus` / `comingsoon` / `logo` placeholders)

### Home redesign – game-style Home with the client's art (app `main`, client mockup + art, 2 Dec 2026; no backend change)
- [x] Client art in `UI/Resources/Art/home` renamed to clear names (`icon_spin`, `icon_challenge`, `icon_quizzes`, `icon_invite`, `icon_donate`, `icon_puzzles`, `nav_home` / `nav_play` / `nav_learn` / `nav_dressup` / `nav_more`, `home_bg`, `home_logo`, `home_middle_frame`, `home_avatar_frame`, `home_bottom_bar`; Git LFS); all have transparency except `home_bg` (full-screen picture). Stray faint coloured specks (separate alpha islands, alpha ≈ 1–15) removed from all 15 transparent pictures with a one-time script; untouched originals + the scripts in `docs/client-home-originals/` (not in Assets). `nav_home_white.png` (the unselected Home tab) made from `nav_home` in the style of the other white tab icons (`make_nav_home_white.ps1`). Import: background ≤ 2048, logo / frame / bar ≤ 1024, icons ≤ 512, no mipmaps, alpha kept (`ArtImportSettings` v8)
- [x] Home rebuilt like the mockup (`HomeScreen`, `Home.uxml`, `HomeHub.uss`): `home_bg` anchored to the bottom so the Mandir is whole (`HomeBackground`); top bar: avatar in the client's frame, username, age-group chip, Music (→ Music & sounds), pills Sparks (→ My Sparks), Leaderboard rank (Coming Soon), Streak ("N Day Streak" → the streak card popup with day dots, Claim and the note); logo + "Good Morning / Afternoon / Evening, {username}" by local time; the ring of round icons around Featured Today (Coming Soon until quizzes exist, M3; tappable): Daily Spark Spin ("Free Spin Ready!" / countdown, gentle glow when ready), Daily Challenge / Quizzes / Puzzles (Coming Soon), News & Updates (drawn icon + our own label until the client sends a picture), Invite Friends, Donate (only with a donateUrl; Parent PIN for a child, as before). `HomeRing` places the icons at equal distances on an ellipse and shrinks them until nothing overlaps (checked for 300–900 × 330–900 dp, 6 and 7 icons); the ring stays above the Mandir when there is room; short screens scroll instead of squeezing
- [x] Bottom bar on the client's bar: Home, Learn (Coming Soon), Play (Coming Soon), Dressup (→ Dress Up), More (sheet: Settings, Feedback, My Sparks, Music, Switch player for a parent's child, Customize Profile Avatar (Coming Soon), UI preview in development builds). Selected: Home = the client's orange button, other tabs = their white icon on an orange glowing pill; unselected = white icons
- [x] Labels: the client's icons contain their English label, so our label is hidden for them (`HomeIcons.Icon.TextInImage`, one flag per icon: set it to false with text-free pictures and our en / gu label appears)
- [x] Daily Spin popup: when Home opens and the server says the free spin is ready, the Daily Spin screen opens by itself once per profile per app session (`SpinPopupSession`); never in the parent area, never offline
- [x] Motion: tap bounce on the ring and bar (`Motion.TapBounce`), slow glow pulse on the ready spin and Featured Today (`Motion.Breathe`); reduce motion: no bounce, still glow
- [x] Kept: Sparks refresh, streak check-in on open / resume, Claim, news refresh (the News icon's tooltip = newest title in the app language), music on Home, the student celebration card (now a popup), Explore Home unchanged. The old card list is gone
- [x] Texts en + gu; EditMode tests `HomeRedesign2DecTests` (+ `Home23BTests`, `DressUp25BTests`, `SetupBackground16NovTests` updated); not compiled or run here (Unity Test Runner to do)
- [x] Fix after the first Unity check (18:9, same day): `home_bg` was not visible (plain navy). Cause: `AppScreen` inserts the navy gradient before `OnCreate`, and Home then put `home_bg` in front of it at index 0, so the gradient was drawn over the picture. Now `AppScreen.NavyGradient` (Home: false) and the picture is the first child of the scroll content
- [x] Icons on the gold ring of `home_bg`: the ring measured in the picture (centre 49.6 % / 39.1 %, radii 38 % of the width / 19 % of the height; Mandir base at 91.2 %); Daily Spin top-left, Daily Challenge top-right, Quizzes left, News right, Invite lower-left, Puzzles lower-right, Donate bottom-centre (`HomeIcons.Icon.Spot`); icons 26 % of the picture width; Featured Today in the ring's centre, up to 60 % of the ring (about 52–55 % on phones, so it never touches the pills above it); logo 70 % of the width; `HomeRing` is now one scene computed from the measured screen (picture, icons, pills, card, logo, greeting)
- [x] One screen without scrolling: the picture's Mandir base sits on the bottom bar's top edge; when the logo + top bar + picture do not fit (18:9: scale ≈ 0.86, 16:9 ≈ 0.72; 20:9 ≈ 1.0) the whole scene shrinks evenly, the sides beside the narrower picture are filled with its own edge pixels with a soft dark fade (`HomeBackground`); below 0.70 (or a picture < 272 dp) it scrolls, picture and icons together. Checked outside Unity: 89,784 screen / text combinations (320–1000 × 480–1400 dp), no overlaps
- [x] Gold status pills ("Free Spin Ready!", "Next spin in …", "Soon") directly under the icon's label, shrinking with the scene (`HomeRing.StatusScaleFor`); top bar: bigger avatar (76 dp frame), 44 dp pills with icons (Spark, drawn trophy, drawn flame); greeting 24 bold with a gold line + sparkle on each side; bottom bar fixed over the scene, `home_bottom_bar` behind five equal tabs, Home selected = the orange button
- [x] `home_logo_dark_bg.png`: a copy of `home_logo` with only the navy "Satsang" letters made white (gold outline, orange "Spark", the Spark symbol and transparency unchanged; `docs/client-home-originals/make_logo_dark_bg.ps1`); the original is unchanged; Home shows the copy on a soft dark glow (`HomeArt.LogoShade`). Import v9
- [ ] Unity Test Runner green; phone test (16:9, 19.5:9, 20:9, tablet portrait + landscape, en + gu, reduce motion): ring spacing, bar alignment, spin popup once
- [ ] Gujarati review by the client of the new Home texts (written by us; list in `HomeRedesign2DecTests.GujaratiNeedsClientReview`)
- [ ] From the client: text-free versions of the ring / bar icons (the pictures show English only), a News & Updates icon, and the mockup file for the repo (`docs/`)
