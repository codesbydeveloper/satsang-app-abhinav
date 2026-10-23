# Satsang Spark — Unity App

Unity app (Android + iOS) for Satsang Spark Version 1. So far this repo holds the project setup and the **networking layer** for Milestone 1; the screens and scenes come next.

## Unity version
**Unity 6000.3.27f1 LTS (Unity 6.3 LTS).** Unity 6.0 LTS support ended 16 Oct 2026; Loyadham approved Unity 6.3 LTS (6000.3.27f1) in writing on 22 Oct 2026. Everyone on the team uses the exact version in `ProjectSettings/ProjectVersion.txt`. Do not open the project with a newer editor (for example 6000.4+); Unity would upgrade the project files.

## First-time setup (on your computer)
1. Install Unity Hub and **Unity 6000.3.27f1 LTS** (the version in `ProjectSettings/ProjectVersion.txt`) with **Android Build Support** (incl. OpenJDK and Android SDK & NDK) and **iOS Build Support**.
2. In this folder run `git lfs install` once, then `git lfs pull`.
3. In Unity Hub choose **Add → Add project from disk** and pick this folder.
4. Run the tests: **Window → General → Test Runner → EditMode → Run All**.

## What is here
- `Assets/_Project/Scripts/` — all runtime code, compiled into the `Project.Runtime` assembly.
  - `Networking/` — `ApiClient` (HTTP, Bearer token, automatic refresh once on an expired token), `AuthService` (register, verify email, login, forgot/reset password, logout, startup config + minimum-version check), `TokenStore`, `ApiModels`, `ApiException`, `ApiSettings`.
- `Assets/_Project/Settings/Resources/ApiSettings.asset` — server addresses.
- `Assets/_Project/Tests/EditMode/` — tests for response parsing, error mapping, version comparison and API settings.

## Set the server address
Select `Assets/_Project/Settings/Resources/ApiSettings.asset` and pick the **Environment** (Development / Staging / Production). Development defaults to `http://localhost:3000/api/v1`; on an Android emulator use `http://10.0.2.2:3000/api/v1`. Staging and Production must use HTTPS. Plain HTTP is allowed in development builds only (Player Settings → *Allow downloads over HTTP*). Release builds must use **Production**.

## Player settings
Company `Loyadham`, product `Satsang Spark`, bundle ID `org.loyadham.satsangspark` (to be confirmed by Loyadham), version `0.1.0`, Android version code 1, iOS build number 1, portrait only. Android: min SDK 26, target SDK 36, IL2CPP, ARM64. iOS: minimum 15.0.
