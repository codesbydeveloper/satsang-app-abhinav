# Satsang Spark — project context (read this first)

**Client:** Loyadham (committee). **Developer:** Abhinav (Singh Abhinav Arvind); team: Om Chevli (design, graphics, audio), Dhruv Rathod (testing/QA).
**Deal:** Version 1 for a fixed **$5,000** via Truelancer escrow; start date 11 Oct 2026; about 4 months. Contract: "Satsang_Spark_FINAL_Contract" (v3.4+; Annexure A has the ID pages). Written contract requirements win over mockups.
**The three repos:** `satsang-spark-backend` (Node.js/Express + MySQL), `satsang-spark-admin` (React Admin Panel), `satsang-spark-app` (Unity 6, Android + iOS). They are built together; the backend's `/api-docs` is the contract between them.

## How to work (applies to every task)
1. Work on a branch named `m<N>/<short-topic>` (for example `m1/auth`) and open a pull request. Never push to `main` directly. Abhinav reviews and merges.
2. Build only what the milestone in the contract lists. New ideas are **new scope** (chargeable, needs written approval from Loyadham first) — note them in the PR instead of building them.
3. Every feature needs automated tests where the stack allows, and the tests must pass before the PR is opened. State what was and was not verified.
4. Keep `/api-docs` (backend `src/openapi.js`) in step with every endpoint change; the Admin Panel and the app read it.
5. Never commit secrets, `.env` files, keystores or Apple/Google credentials.
6. Update `MILESTONES.md` checkboxes in the same PR.
7. If the contract is ambiguous, list the question in the PR description rather than guessing silently.

## Contract rules that shape the code
- **Two public modes only:** Sanatan (Hinduism) and Satsang (Loyadham + Swaminarayan). No access codes or per-mode revocation. Languages: English and Gujarati (Gujarati needs a HarfBuzz shaping plugin + a Gujarati OpenType font in Unity).
- **Accounts:** adult/independent (email + password + email verification) and parent accounts that create child profiles (no email/phone, no login of their own). **Player data belongs to the playable profile**: Sparks, Lifetime Sparks, streak, Daily Spin, personal bests, scores, Learn/Quiz progress, Dress Up items, saved Shangars. Referral link/code stays at account level.
- **Parent PIN** protects child-profile management and switching; resettable with the account password.
- **Age groups:** Shishu 0–4; Bals/Balikas A 5–7, B 8–9, C 10–12; Kishors/Kishoris A 13–15, B 16–18; Yuvak/Yuvatis A 19–35; Yuvaks/Yuvatis B 36–55; Vadil 56+. DOB is private; only the username is public.
- **Server is authoritative:** Sparks, purchases, streaks, spin, referrals, leaderboards. Game day = America/New_York (DST-aware); Daily Spin = rolling 24 h. The app must work offline (questions/answers cached encrypted, scores re-verified on sync, unique transaction IDs).
- **Privacy/COPPA/store compliance** is built in from the start; privacy-policy and consent wording come from Loyadham's counsel. Account deletion must be possible in-app and via an external web page.
- **Admin Panel:** roles Full Admin and Content Editor, TOTP 2FA, audit log.
- **Avatars:** 16 fixed (10 animal, 6 human). "Customize Profile Avatar" is Coming Soon (never "Mascot").
- **No hidden access:** no undisclosed admin accounts, backdoors, hard-coded credentials or tracking.
- Any paid dependency is included in the $5,000, except the Block Blast Toolkit ($24.99, reimbursed).

## Milestones (contract Section 11.2)
- **M1 Foundation, Accounts & Access (Month 1):** repo setup, wireframes/design approval, registration & login, avatars, age groups & parent controls, account/profile deletion, Admin Panel foundation (roles/2FA/audit log), privacy/COPPA architecture.
- **M2 Sparks, Dress Up, Home & Audio (Month 2):** Sparks ledger, Dress Up (Thakorji + Krishna), Home tab, audio/music, related admin sections.
- **M3 Learn, Quizzes, Puzzles & Bhakti Blast (Month 3):** Learn tab, Quizzes (200–350 questions), Puzzles (Guess the Difference, Jigsaw, Word Search), Bhakti Blast, related admin sections.
- **M4 Cricket Quest, Sync & QA (Month 4):** Cricket Quest, offline/online sync, device-compatibility pass, remaining admin sections, QA/UAT. Then production builds and store release (both stores).
Payments release only on approval of each milestone (see contract 11.1).

## This repo: satsang-spark-app
- Unity 6000.3.27f1 LTS (Unity 6.3 LTS; everyone uses exactly this version, as in `ProjectSettings/ProjectVersion.txt`), C#, Android + iOS (iOS built with Xcode). Note: Unity 6.0 LTS support ended 16 Oct 2026; Loyadham approved Unity 6.3 LTS (6000.3.27f1) in writing on 22 Oct 2026.
- Android targets API 36 (Android 16), so the portrait lock is ignored on large screens (tablets, foldables). All UI must also work in landscape on tablets.
- All runtime scripts compile into `Project.Runtime` (`Assets/_Project/Scripts/Project.Runtime.asmdef`); server URLs live in `Assets/_Project/Settings/Resources/ApiSettings.asset`. Use Git LFS for large assets and a standard Unity `.gitignore`.
- Gujarati text: HarfBuzz-based shaping plugin + Noto Sans Gujarati (TextMeshPro alone cannot shape Gujarati).
- **UI decision (Oct 2026, after the Gujarati test passed on Android; iPhone test pending):** the whole app uses **UI Toolkit** with the **Advanced text generator** (Unity's built-in HarfBuzz shaping; Project Settings → UI Toolkit → Enable Advanced Text stays on). Fonts: Noto Sans with Noto Sans Gujarati as fallback (`Assets/_Project/Fonts`, set in `UI/Settings/PanelTextSettings.asset`). No uGUI/TextMeshPro for app screens.
- **App structure:** `Boot.unity` is the only app scene (first in the build list; `GujaratiTest.unity` stays in the project, unticked). `AppBootstrap` creates `ApiClient` + `AuthService` once and owns the single `UIDocument`; `ScreenManager` shows one screen at a time (fade, back stack, Android back). Each screen = `UI/Resources/Screens/<Name>.uxml` + `.uss` + a `Scripts/UI/Screens/<Name>Screen.cs` controller (`AppScreen`, OnShow/OnHide). Shared UI (loading, toast, confirm popup, no-internet banner) lives in `AppShell`. Theme colours and button/input/card styles: `UI/Styles/Theme.uss` (loaded through `UI/Themes/DefaultRuntimeTheme.tss`).
- **No hard-coded UI text:** every string is in `Assets/_Project/Localization/en.json` and `gu.json` (same keys in both; EditMode tests enforce it). In UXML write `text="#key"`; in code use `Loc.Get("key")` or `SetText(label, "key")`.
- **Input decision (23 Oct 2026): Active Input Handling = "Input System Package (New)" only, for the whole project.** "Both" is not supported on Android (Unity 6.3 build warning: input and performance issues), and UI Toolkit works with the Input System. Do not use the old `Input` class or `KeyCode` in our code. Taps reach UI Toolkit through the "UI" map of the project-wide Input Actions (Point/Click have Touchscreen bindings); the Android back button is read as `Keyboard.escapeKey`. `Editor/BuildChecks.cs` switches the setting when the editor loads and blocks builds that use anything else. **When the Block Blast toolkit is imported, check that it supports the new Input System** (it may use the old `Input` class; if so, port its input calls rather than switching back to "Both"). The project-wide Input Actions asset `Assets/_Project/Settings/InputSystem_Actions.inputactions` (with its "UI" map) must stay assigned: without it Input System 1.20.1 fails player builds with "Destroy may not be called from edit mode" (`Editor/BuildChecks.cs` stops the build early with the fix).
- Networking: one API client class generated from the backend's `/api-docs.json`; access token + rotating refresh token; send the app version so the server can enforce `minAppVersion` from `/meta/config`.
- Offline-first: cache content and queue actions locally; the server verifies and finalises everything.
- Bhakti Blast uses the Block Blast Puzzle Toolkit (purchased in Loyadham's Unity Asset Store account). Cricket Quest ships as a visible "Coming Soon" screen with a trailer (Apple guideline 2.3.1).
- M1 screens: language choice, register, verify email, login, forgot password, avatar picker, age/DOB, parent account + child profiles, Parent PIN, profile switching, account deletion.
- **Auth screens (Part 5):** Register, Verify email, Login, Forgot password call `AuthService` only. Form rules in `Core/AuthRules.cs` mirror the backend exactly (password 8–72 with a letter and a number; phone `^+?[0-9 ()-]{7,20}# Satsang Spark — project context (read this first)

**Client:** Loyadham (committee). **Developer:** Abhinav (Singh Abhinav Arvind); team: Om Chevli (design, graphics, audio), Dhruv Rathod (testing/QA).
**Deal:** Version 1 for a fixed **$5,000** via Truelancer escrow; start date 11 Oct 2026; about 4 months. Contract: "Satsang_Spark_FINAL_Contract" (v3.4+; Annexure A has the ID pages). Written contract requirements win over mockups.
**The three repos:** `satsang-spark-backend` (Node.js/Express + MySQL), `satsang-spark-admin` (React Admin Panel), `satsang-spark-app` (Unity 6, Android + iOS). They are built together; the backend's `/api-docs` is the contract between them.

## How to work (applies to every task)
1. Work on a branch named `m<N>/<short-topic>` (for example `m1/auth`) and open a pull request. Never push to `main` directly. Abhinav reviews and merges.
2. Build only what the milestone in the contract lists. New ideas are **new scope** (chargeable, needs written approval from Loyadham first) — note them in the PR instead of building them.
3. Every feature needs automated tests where the stack allows, and the tests must pass before the PR is opened. State what was and was not verified.
4. Keep `/api-docs` (backend `src/openapi.js`) in step with every endpoint change; the Admin Panel and the app read it.
5. Never commit secrets, `.env` files, keystores or Apple/Google credentials.
6. Update `MILESTONES.md` checkboxes in the same PR.
7. If the contract is ambiguous, list the question in the PR description rather than guessing silently.

## Contract rules that shape the code
- **Two public modes only:** Sanatan (Hinduism) and Satsang (Loyadham + Swaminarayan). No access codes or per-mode revocation. Languages: English and Gujarati (Gujarati needs a HarfBuzz shaping plugin + a Gujarati OpenType font in Unity).
- **Accounts:** adult/independent (email + password + email verification) and parent accounts that create child profiles (no email/phone, no login of their own). **Player data belongs to the playable profile**: Sparks, Lifetime Sparks, streak, Daily Spin, personal bests, scores, Learn/Quiz progress, Dress Up items, saved Shangars. Referral link/code stays at account level.
- **Parent PIN** protects child-profile management and switching; resettable with the account password.
- **Age groups:** Shishu 0–4; Bals/Balikas A 5–7, B 8–9, C 10–12; Kishors/Kishoris A 13–15, B 16–18; Yuvak/Yuvatis A 19–35; Yuvaks/Yuvatis B 36–55; Vadil 56+. DOB is private; only the username is public.
- **Server is authoritative:** Sparks, purchases, streaks, spin, referrals, leaderboards. Game day = America/New_York (DST-aware); Daily Spin = rolling 24 h. The app must work offline (questions/answers cached encrypted, scores re-verified on sync, unique transaction IDs).
- **Privacy/COPPA/store compliance** is built in from the start; privacy-policy and consent wording come from Loyadham's counsel. Account deletion must be possible in-app and via an external web page.
- **Admin Panel:** roles Full Admin and Content Editor, TOTP 2FA, audit log.
- **Avatars:** 16 fixed (10 animal, 6 human). "Customize Profile Avatar" is Coming Soon (never "Mascot").
- **No hidden access:** no undisclosed admin accounts, backdoors, hard-coded credentials or tracking.
- Any paid dependency is included in the $5,000, except the Block Blast Toolkit ($24.99, reimbursed).

## Milestones (contract Section 11.2)
- **M1 Foundation, Accounts & Access (Month 1):** repo setup, wireframes/design approval, registration & login, avatars, age groups & parent controls, account/profile deletion, Admin Panel foundation (roles/2FA/audit log), privacy/COPPA architecture.
- **M2 Sparks, Dress Up, Home & Audio (Month 2):** Sparks ledger, Dress Up (Thakorji + Krishna), Home tab, audio/music, related admin sections.
- **M3 Learn, Quizzes, Puzzles & Bhakti Blast (Month 3):** Learn tab, Quizzes (200–350 questions), Puzzles (Guess the Difference, Jigsaw, Word Search), Bhakti Blast, related admin sections.
- **M4 Cricket Quest, Sync & QA (Month 4):** Cricket Quest, offline/online sync, device-compatibility pass, remaining admin sections, QA/UAT. Then production builds and store release (both stores).
Payments release only on approval of each milestone (see contract 11.1).

## This repo: satsang-spark-app
- Unity 6000.3.27f1 LTS (Unity 6.3 LTS; everyone uses exactly this version, as in `ProjectSettings/ProjectVersion.txt`), C#, Android + iOS (iOS built with Xcode). Note: Unity 6.0 LTS support ended 16 Oct 2026; Loyadham approved Unity 6.3 LTS (6000.3.27f1) in writing on 22 Oct 2026.
- Android targets API 36 (Android 16), so the portrait lock is ignored on large screens (tablets, foldables). All UI must also work in landscape on tablets.
- All runtime scripts compile into `Project.Runtime` (`Assets/_Project/Scripts/Project.Runtime.asmdef`); server URLs live in `Assets/_Project/Settings/Resources/ApiSettings.asset`. Use Git LFS for large assets and a standard Unity `.gitignore`.
- Gujarati text: HarfBuzz-based shaping plugin + Noto Sans Gujarati (TextMeshPro alone cannot shape Gujarati).
- **UI decision (Oct 2026, after the Gujarati test passed on Android; iPhone test pending):** the whole app uses **UI Toolkit** with the **Advanced text generator** (Unity's built-in HarfBuzz shaping; Project Settings → UI Toolkit → Enable Advanced Text stays on). Fonts: Noto Sans with Noto Sans Gujarati as fallback (`Assets/_Project/Fonts`, set in `UI/Settings/PanelTextSettings.asset`). No uGUI/TextMeshPro for app screens.
- **App structure:** `Boot.unity` is the only app scene (first in the build list; `GujaratiTest.unity` stays in the project, unticked). `AppBootstrap` creates `ApiClient` + `AuthService` once and owns the single `UIDocument`; `ScreenManager` shows one screen at a time (fade, back stack, Android back). Each screen = `UI/Resources/Screens/<Name>.uxml` + `.uss` + a `Scripts/UI/Screens/<Name>Screen.cs` controller (`AppScreen`, OnShow/OnHide). Shared UI (loading, toast, confirm popup, no-internet banner) lives in `AppShell`. Theme colours and button/input/card styles: `UI/Styles/Theme.uss` (loaded through `UI/Themes/DefaultRuntimeTheme.tss`).
- **No hard-coded UI text:** every string is in `Assets/_Project/Localization/en.json` and `gu.json` (same keys in both; EditMode tests enforce it). In UXML write `text="#key"`; in code use `Loc.Get("key")` or `SetText(label, "key")`.
- **Input decision (23 Oct 2026): Active Input Handling = "Input System Package (New)" only, for the whole project.** "Both" is not supported on Android (Unity 6.3 build warning: input and performance issues), and UI Toolkit works with the Input System. Do not use the old `Input` class or `KeyCode` in our code. Taps reach UI Toolkit through the "UI" map of the project-wide Input Actions (Point/Click have Touchscreen bindings); the Android back button is read as `Keyboard.escapeKey`. `Editor/BuildChecks.cs` switches the setting when the editor loads and blocks builds that use anything else. **When the Block Blast toolkit is imported, check that it supports the new Input System** (it may use the old `Input` class; if so, port its input calls rather than switching back to "Both"). The project-wide Input Actions asset `Assets/_Project/Settings/InputSystem_Actions.inputactions` (with its "UI" map) must stay assigned: without it Input System 1.20.1 fails player builds with "Destroy may not be called from edit mode" (`Editor/BuildChecks.cs` stops the build early with the fix).
- Networking: one API client class generated from the backend's `/api-docs.json`; access token + rotating refresh token; send the app version so the server can enforce `minAppVersion` from `/meta/config`.
- Offline-first: cache content and queue actions locally; the server verifies and finalises everything.
- Bhakti Blast uses the Block Blast Puzzle Toolkit (purchased in Loyadham's Unity Asset Store account). Cricket Quest ships as a visible "Coming Soon" screen with a trailer (Apple guideline 2.3.1).
- M1 screens: language choice, register, verify email, login, forgot password, avatar picker, age/DOB, parent account + child profiles, Parent PIN, profile switching, account deletion.
; 6-digit codes); error codes → messages in `AuthErrors` (401 never says which part was wrong). Shared form pieces in `UI/Forms.cs`: `FormField` (label above, error below, mobile keyboard type, Next), `PasswordEye`, `SwitchControl`, `CodeInput` (6 boxes, paste, auto-submit), `BusyButton` (breathing diya, no double submit), `KeyboardAvoider`. Forms use `AppScreen.Submit`. Never log field values, passwords or codes (`AuthTests` scans for it). Privacy Policy / Terms URLs: `Core/AppLinks.cs` (TODO until counsel publishes them). After any sign-in call `App.ShowSignedInStart()`: Profile setup (no playable profile) → Mode (no mode) → Home.
- **Sign-up order and age gate (contract 3.1 / 4.1, decided 24 Oct 2026):** Create account → account type. **Parent** → email/password + "I am 18 or older" (required). **Independent** ("adult" in the API) → "When is your birthday?" first (neutral wording, no hint of the cut-off) → only then email/password; no 18+ switch. Under the regional consent age (`/meta/config` `parentalConsentAge`, backend `PARENTAL_CONSENT_AGE`, 13 now) → "Please ask a parent to create a Parent account for you" before any personal detail is entered; nothing is stored, and `AppServices.AgeGateBlocked` keeps the birthday step closed until the app is closed. The server checks again at register (400 `PARENT_ACCOUNT_REQUIRED`, before the email check). The DOB is sent only with `POST /auth/register` (`dob`), never shown elsewhere and never logged. Independent users choose username/avatar in Part 6 with `POST /me/profile`.
- **Language and mode** are read and changed only through `AppServices.Settings` (`UserSettings`): saved on the device first, then `PATCH /me {language}` and `PATCH /profiles/{activeId} {language|mode}`; offline choices are re-sent at the next start (`SyncPending`). Start screen order is decided by `StartRoute` (first launch → Language; logged in without mode → Mode). After login (Part 5) call `App.ShowSignedInStart()`.

## Design & Motion (every screen follows this)
Style: calm, graceful, peaceful, warm, "a temple at sunrise". Premium and modern, never flashy or cartoon-bouncy. Contract: the app must feel "light, fast, devotional, modern". Mockups (Home, Shringar, Learn, Puzzles): warm cream, saffron/orange accents, deep brown text, gold highlights, soft rounded cards with light shadows, temple/lotus imagery. Om's final art is not ready: use the placeholders below, follow this spec.

**Where things live (one place each):** USS values in `Assets/_Project/UI/Styles/Theme.uss` (`:root` variables); C# timings, easing and colours in `Scripts/UI/Motion/AnimationConfig.cs`. `DesignMotionTests` fails if the shared colours/timings differ. Never hard-code a colour, size or duration in a screen's USS or C#; use the variables / `AnimationConfig`.

**Units:** 1 USS px ≈ 1 dp. `UiScale` sets the panel scale: phones are ~412 px wide, tablets get up to 600 px on the short side (more room, not a blown-up phone). Portrait first; content is a centred column (`--content-max-width` 520) so tablets and landscape never break. Safe area: `SafeArea.cs` (shell).

**Visual design (Theme.uss)**
- Colours (approximate until Om sends exact codes): background cream `#FFF6E5`, card white `#FFFFFF`, soft peach `#FFE3C2`; primary saffron `#F47B20`, pressed `#D9661A`; gold `#E8B04A`, gold glow `#FFD27A`; text deep brown `#3B2314`, secondary `#8A6A52`; success soft green `#4CAF7A`, error soft red `#E06A5A` (never harsh).
- Fonts: Noto Sans + Noto Sans Gujarati, Advanced text generator everywhere. Sizes: title 32 (`.title`), heading 24 (`.heading`), body 18 (`.body`), small 14 (`.small`). Bold for titles and buttons.
- Corners: buttons pill = radius 28, half the 56 px height (`--radius-button`; never 999px: UI Toolkit then draws an ellipse), cards 20, inputs 14, toast 24, circles 50%. Shadows: soft warm brown ~10 %, never black (`ShadowLayer`, added automatically).
- Buttons: `.btn` primary = saffron fill, white bold text, 56 tall; `.btn--secondary` = white, saffron text, thin peach border; `.btn--text`, `.btn--link` for quiet actions.
- Cards: `.card` white, 20 radius, soft shadow, 20 padding. `.choice-card` selected (`.choice-card--selected`) = gold border + gold glow + check mark blooming in.
- Inputs: `TextField class="input"`: white, peach border, saffron border on focus, label above, error text below (`.input--error` + a `.input__error` label).
- Text never breaks mid-word (English or Gujarati): wrapping only at spaces. `TextFit` (automatic on every Label and Button) shrinks the font slightly (≥ 72 %) if one word is wider than its box; text that already fits on one line is never touched (so links like "Terms" keep their size). Never set `white-space` to anything that splits words, and never make boxes so narrow that the shrink is needed on phones.
- Choice cards (`.choice-list` > `.choice-card` Buttons; structure `[optional .choice-card__icon] [.choice-card__text: title + hint] [.choice-card__radio > .art--check]`, radio always last): on phones they stack, one per row, check circle at the right; only when the list is ≥ 440 px wide (tablets, landscape) `ChoiceLayout` switches to `.choice-list--tiles`: side by side, equal width and height, check circle pinned top-right, titles at the same height.
- Switches: never Unity's `Toggle` (it draws a desktop checkbox); use a Button with `class="switch-row"` (label + `.switch` > `.switch__knob`), `.switch-row--on` when on.
- Dates and pickers: never Unity's `DropdownField` (desktop look: grey selected box, narrow lists that cut "September" or "2001", desktop scrollbar). Dates: a `.date-field` Button that shows the full date (`DatePicker.Format`, e.g. "5 May 2001", localized month) or a placeholder, and opens `App.Shell.PickDate(options)`: a bottom sheet with Day / Month / Year scroll wheels (`WheelColumn`: own touch handling, fling + snap, saffron centre band, no scrollbars; Day follows month and leap years). Birthdays: `BirthdayScreen.BirthdayOptions` (last 100 years, starts at a neutral middle year). Reuse it for the child's birthday (Part 8). Other single choices: choice cards. Tests enforce both rules (`DesignMotionTests`).

**Applied by class name** (`Decorations.Apply`, called for every screen and the shell): `.card`, `.choice-card`, `.btn` (not `--text`/`--link`), `.toast` get the shadow; `.choice-card` also the gold glow; `.art.art--KEY` gets Om's PNG or a placeholder; `.ambient-background` gets floating petals; `.diya-loader` the breathing diya.

**Motion (`Motion.cs`, `UiFade.cs`, `AnimationConfig.cs`)**
- Helpers: `FadeIn/FadeOut`, `SlideUp`, `Stagger`, `Press`, `Breathe`, `Shimmer`, `GlowSelect` (+ `Bloom`), `CountUp` (Sparks), `Celebrate` (glow + petal burst on the shell's FX layer), `GentleShake`, `PopIn`. `UnityEngine` also has a `Motion` class: outside `SatsangSpark.UI` write `using Motion = SatsangSpark.UI.Motion;`.
- Screens (ScreenManager): sequential, never overlapping: the old screen fades out (120 ms), then the new one fades in rising 16 px (260 ms, ease-out); Back reverses the direction. First appearance: the direct children of `.screen__content` stagger in 60 ms apart (`.stagger-group` = stagger its children; `.no-stagger` = opt out).
- Press: scale 0.97 + warmer colour, ~120 ms (USS `:active`). Card selection: gold border + glow + check bloom ~250 ms. Popup: backdrop fade, card 0.95 → 1 ~220 ms. Toast: slides up with fade, hides after ~2.5 s. Banner: slides down. Loading: breathing diya (`.diya-loader`), never a spinner.
- Splash: diya fades in and breathes, title rises, one golden shimmer. It must NEVER delay boot (cold start < 3 s): the next screen replaces it as soon as the server answers.
- Ambient: `<ui:VisualElement class="ambient-background" />` as a screen's first child (used on Splash, Language, Welcome, Mode).
- Celebrations (later parts): correct answer, Sparks earned (`CountUp`), Sabha completed, streak, Daily Spin, Shangar saved → `Motion.Celebrate`. Wrong answer → `Motion.GentleShake`, never red flashing.
- Performance: 60 fps mid-range, ≥ 30 fps on older phones. Animate only opacity / translate / scale / rotate; never block taps or slow navigation; loops pause off-screen.
- Scrolling (every ScrollView, automatic via `ScrollStyle` in `Decorations.cs`; look in Theme.uss `.app-scroll`): vertical only, never horizontal (content is never wider than the screen; no horizontal bar); elastic touch scrolling with a gentle rubber-band at the ends (clamped with reduce motion); no desktop scrollbar: a thin 4 px rounded warm-brown bar overlays the right edge, appears while scrolling and fades out ~0.9 s later. Do not set scroller visibility, mode or touch behaviour per screen.
- Keyboard (every screen, automatic via `UI/SoftKeyboard.cs`; tests in `KeyboardTests`): the keyboard closes (focused text field blurred) when the screen or step changes (`ScreenManager`; a step change calls `SoftKeyboard.Dismiss`), when a form's main button runs (`AppScreen.Submit`), and on any tap outside a text field (not while scrolling). **Android Back while the keyboard is open only closes it**; only the next Back navigates (`ScreenManager.HandleBackButton` → `SoftKeyboard.CloseForBack`). Unity's mobile input box (the dark bar/oval showing the typed text) is hidden for every TextField (`hideMobileInput`, applied by `Decorations`, plus `TouchScreenKeyboard.hideInput`). Never call `Focus()` on a field directly: use `SoftKeyboard.FocusIfShown` (or `FormField`/`CodeInput`/`UsernameField.Focus`), so a hidden screen or step, or a screen without text fields, never opens the keyboard.
- Reduce motion: Android "Remove animations" / iOS "Reduce Motion" (`ReduceMotionSetting`, re-read when the app returns to the foreground) or the developer toggle in UI preview → simple fades only (≤ 180 ms), no slides, scales, loops, shakes or particles.
- Developer check: UI preview → "Motion preview" (a button per animation + "Simulate reduce motion").

**Artwork from Om** (drop `Assets/_Project/UI/Resources/Art/<key>.png`; it replaces the vector placeholder with no code change; import settings are automatic). Deliver transparent PNG (sRGB) at 4× the slot size, trimmed with ~6 % padding, plus the SVG/AI source in the shared drive:

| Key | Use (slot size in dp) | PNG to deliver |
|---|---|---|
| `logo` | App emblem: Welcome 112, Language 72 | 512 × 512 |
| `diya` | Splash 128, loading 64 | 512 × 512 (flame and bowl; calm, not cartoon) |
| `lotus` | Decorative lotus (Home card, previews) 72–96 | 384 × 384 |
| `sanatan` | Mode card icon 56 (Hinduism: topics, PDF library) | 256 × 256 |
| `satsang` | Mode card icon 56 (Loyadham: Sabha library) | 256 × 256 |
| `check` | Selected mark on choice cards 28 (small lotus or check) | 112 × 112 |
| `petal` | Celebration + ambient particle 6–24 | 96 × 96 |
| `spark` | Celebration sparkle 14–24 | 96 × 96 |
| `glow` | Soft radial gold glow behind celebrations / loader 96–220 | 512 × 512 (soft alpha edge) |
| `offline`, `update`, `comingsoon` | Illustrations on those screens 104 | 416 × 416 |
| `mail` | Verify email / Forgot password illustration 104 | 416 × 416 |
| `eye` | Show/hide password icon 24 | 96 × 96 (a matching "eye-off" is optional) |
| `avatars/1` … `avatars/16` | The 16 fixed avatars (`Art/avatars/<avatarId>.png`; 1–10 animal, 11–16 human, ids from GET /avatars): grid tile ~70–85, Home 72, preview 120 | 512 × 512 each, circular composition (shown in a circle), full-bleed or transparent background, no text |

Also needed from Om (not slots yet): app icon (Android adaptive icon 432 × 432 foreground + background layers, Play Store 512 × 512; iOS 1024 × 1024 without alpha), Android 12+ splash icon 1152 × 1152 (centre 768 safe zone), an optional subtle cream background pattern (tileable 512 × 512, low contrast), and exact hex codes for the palette.
