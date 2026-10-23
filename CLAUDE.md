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
- **Language and mode** are read and changed only through `AppServices.Settings` (`UserSettings`): saved on the device first, then `PATCH /me {language}` and `PATCH /profiles/{activeId} {language|mode}`; offline choices are re-sent at the next start (`SyncPending`). Start screen order is decided by `StartRoute` (first launch → Language; logged in without mode → Mode). After login (Part 5) call `App.ShowSignedInStart()`.
