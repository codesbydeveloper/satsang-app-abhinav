# Satsang Spark — Unity App

Unity app (Android + iOS) for Satsang Spark Version 1. So far this repo holds the project setup, the **networking layer** and the **app structure** (boot scene, screen manager, shared UI, localization, theme) for Milestone 1; the feature screens come next.

## Unity version
**Unity 6000.3.27f1 LTS (Unity 6.3 LTS).** Unity 6.0 LTS support ended 16 Oct 2026; Loyadham approved Unity 6.3 LTS (6000.3.27f1) in writing on 22 Oct 2026. Everyone on the team uses the exact version in `ProjectSettings/ProjectVersion.txt`. Do not open the project with a newer editor (for example 6000.4+); Unity would upgrade the project files.

## First-time setup (on your computer)
1. Install Unity Hub and **Unity 6000.3.27f1 LTS** (the version in `ProjectSettings/ProjectVersion.txt`) with **Android Build Support** (incl. OpenJDK and Android SDK & NDK) and **iOS Build Support**.
2. In this folder run `git lfs install` once, then `git lfs pull`.
3. In Unity Hub choose **Add → Add project from disk** and pick this folder.
4. Run the tests: **Window → General → Test Runner → EditMode → Run All**.

## Run the app in the editor
1. First time only: **Satsang Spark → Setup → Build Boot Scene**. It creates `Assets/_Project/Scenes/Boot.unity`, puts it first in the build list (GujaratiTest unticked) and sets Active Input Handling to *Input System Package (New)* (Unity asks to restart once).
2. Open `Assets/_Project/Scenes/Boot.unity` and press **Play**. Choose the screen under **Satsang Spark → Dev → Screen Size** (phones, Galaxy Z Flip, Galaxy Fold closed / open, tablets, iPads; also while playing: Fold cover → Fold open is the folding test). The layout uses the real Game view size; device pixels such as 1080×2400 work too.
3. First launch: Splash → Language → Welcome (Explore / Sign Up / Login). With a stored login you go to Home; with an Explore profile (no login) to Explore Home, even without the backend. Without the backend and without Explore you see "No internet" with **Try again**. Escape in the editor = Android back.
4. Start again like a fresh install: stop Play, then **Satsang Spark → Dev → Reset to First Launch** (clears the editor's saved language, Explore profile and session). On a phone: Settings → Apps → Satsang Spark → Storage → **Clear storage** (or uninstall).

## What is here
- `Assets/_Project/Scripts/` — all runtime code, compiled into the `Project.Runtime` assembly.
  - `Core/` — `AppBootstrap` (the one long-lived object: services, UI shell, start-up flow, back button), `BootFlow` (config → minimum version → resume session), `AppServices`, `StoreLinks`.
  - `UI/` — `ScreenManager` (one screen at a time, fade, back stack), `AppScreen` (base class for screens), `AppShell` (loading overlay, toast, confirm popup, no-internet banner), `SafeArea`, `UiFade`, `Spinner`; `UI/Screens/` holds one controller per screen.
  - `Localization/` — `Loc` (`Loc.Get("key")`, language switching) and `LocBinder` (fills `#key` texts in UXML).
  - `Networking/` — `ApiClient` (HTTP, Bearer token, automatic refresh once on an expired token), `AuthService` (register, verify email, login, forgot/reset password, logout, startup config + minimum-version check), `TokenStore` (`SecureTokenStore`: refresh token in secure storage, access token in memory only), `ApiModels`, `ApiException`, `ApiSettings`.
- `Assets/_Project/UI/` — `Resources/Screens/*.uxml|uss` (one pair per screen), `Resources/Shell/AppShell.*`, `Styles/Theme.uss` (colours, buttons, inputs, cards), PanelSettings and the runtime theme.
- `Assets/_Project/Localization/en.json`, `gu.json` — every UI string. Add a key to **both** files; the tests fail otherwise.
- `Assets/_Project/Settings/Resources/ApiSettings.asset` — server addresses.
- `Assets/_Project/Tests/EditMode/` — tests for response parsing, error mapping, version check and boot flow, API settings, localization, screen manager, Gujarati samples and safe area.

## Adding a screen
1. `Assets/_Project/UI/Resources/Screens/MyThing.uxml` (+ `MyThing.uss`, referenced with `<Style src="MyThing.uss" />`). Texts are keys: `text="#mything.title"`.
2. `Assets/_Project/Scripts/UI/Screens/MyThingScreen.cs`: `class MyThingScreen : AppScreen { protected override string UxmlPath => "Screens/MyThing"; }`, wire buttons in `OnCreate`, refresh data in `OnShow`.
3. Open it with `App.Screens.Push(new MyThingScreen())` (Back returns) or `ResetTo(...)` (new root, e.g. after login).

## Set the server address
Select `Assets/_Project/Settings/Resources/ApiSettings.asset` and pick the **Environment** (Development / Staging / Production). Development defaults to `http://localhost:3000/api/v1`; on an Android emulator use `http://10.0.2.2:3000/api/v1`. Staging and Production must use HTTPS. Plain HTTP is allowed in development builds only (Player Settings → *Allow downloads over HTTP*). The environment applies to the editor and development builds only: **release builds always use Production, over HTTPS** (`ApiSettings.UrlFor`), and the build stops if the Production URL is missing or not HTTPS.

## Player settings
Company `Loyadham`, product `Satsang Spark`, bundle ID `org.loyadham.satsangspark` (to be confirmed by Loyadham), version `0.1.0`, Android version code 1, iOS build number 1, portrait only. Android: min SDK 26, target SDK 36, IL2CPP, ARM64, managed stripping **Low** (also iOS; set by `Editor/BuildChecks.cs`; `Assets/link.xml` keeps `Project.Runtime` whole because Newtonsoft fills the API models by reflection). iOS: minimum 15.0.

## Android build fails at "ManagedStripped" / UnityLinker
If a build stops with *Building LibraryBeeartifactsAndroidManagedStripped failed* / *Fatal error in Unity CIL Linker*, an *IL2CPP error for method ...*, or Gradle leaves `hs_err_pid*.log` files in the project root, look in `%LOCALAPPDATA%UnityEditorEditor.log` for *Out of memory* / *Insufficient system resources* / *insufficient memory for the Java Runtime Environment*. That is the PC running out of memory (diagnosed 29 Oct 2026 on a 7.8 GB RAM laptop with 0.9 GB of commit left), not a stripping or link.xml problem, and deleting `Library/Bee` does not fix it. `BuildChecks` now stops Android / iOS builds early when less than 4 GB can be committed (`Editor/BuildMemory.cs`). Close other programs (local MySQL servers you do not need, Postman, browser tabs, other Unity windows) or enlarge the Windows page file, then build again. Command-line builds (Unity closed): `Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod SatsangSpark.Editor.CommandLineBuild.AndroidDevelopment -logFile -` (or `AndroidRelease`, which needs the https Production URL); output in `Builds/Android`.

## Secure storage
The refresh token and the queued daily time are kept in secure storage (`Core/SecureStore.cs`), never in plain PlayerPrefs: Android = AES-256-GCM with a key in the Android Keystore (`Assets/Plugins/Android/SatsangSecureStore.java`); iOS = Keychain, *after first unlock, this device only* (`Assets/Plugins/iOS/SecureStore.mm`, **untested until a Mac is available**); editor / desktop = a plain PlayerPrefs fallback for development only. The access token lives in memory only. A token left in PlayerPrefs by an older build is moved once and deleted. Log out, account deletion and "already deleted" clear it all. PlayerPrefs keep device choices only (language, unsent language/mode choice, a "secure storage ready" flag).

## Release build
A release build is any build **without** *Development Build* ticked. Development builds keep today's behaviour (UI preview, `[Boot]` logs, HTTP to a local server). `Editor/BuildChecks.cs` stops a release build that breaks the first four points.
1. `ApiSettings.asset`: **Production URL filled in and `https://`** (release builds ignore the selected environment and always use Production).
2. File → Build Profiles: *Development Build*, *Script Debugging*, *Autoconnect Profiler* and *Deep Profiling* **off**.
3. Player Settings → *Allow downloads over HTTP* = **Allowed in development builds** (release builds: HTTPS only).
4. Scenes in build: **`Boot.unity` only** (GujaratiTest unticked).
5. Unity Services / Analytics / Cloud Diagnostics / Ads / Performance Reporting **off** (the build stops if one is on; `SecurityTests` checks the project too). No analytics, ads or tracking packages.
6. Android: signed with the upload keystore (never committed); minify stays off unless a ProGuard rule keeps `org.loyadham.satsangspark.secure.**` (called through JNI).
7. Run the EditMode tests (all green), install the build and check: no "UI preview (developer)" button on Welcome / Home, login survives an app restart, log out returns to Welcome.
8. iOS: build on a Mac with Xcode and test the Keychain (see MILESTONES Part 9).
