# Satsang Spark — Unity App

Unity 6 app (Android + iOS) for Satsang Spark Version 1. This repo holds the **networking layer** for Milestone 1 so far; the screens and scenes come next.

## First-time setup (on your computer)
1. Install Unity Hub + **Unity 6 (6000.0 LTS)** with Android and iOS build support.
2. In this folder run `git lfs install` once.
3. In Unity Hub choose **Add project from disk** and pick this folder. If Unity says the folder is not a project, create a new **Universal 2D/3D** project in a temporary folder and copy its `ProjectSettings/` and `Packages/` here, so the existing `Assets/` is kept. Commit those two folders.
4. Open **Window → Package Manager → + → Add package by name** and add `com.unity.nuget.newtonsoft-json`.
5. Open the Test Runner (Window → General → Test Runner → EditMode) and run the tests.

## What is here
- `Assets/_Project/Scripts/Networking/` — `ApiClient` (HTTP, Bearer token, automatic refresh once on an expired token), `AuthService` (register, verify email, login, forgot/reset password, logout, startup config + minimum-version check), `TokenStore`, `ApiModels`, `ApiException`.
- `Assets/_Project/Tests/EditMode/` — tests for response parsing, error mapping and version comparison.

## Set the server address
Change `ApiConfig.BaseUrl` in `ApiClient.cs` (default `http://localhost:3000/api/v1`; on an Android emulator use `http://10.0.2.2:3000/api/v1`). Production must use HTTPS.

## Status
Written without access to the Unity editor, so it has **not been compiled or run**. Open it in Unity, fix anything the compiler reports and tell me, and I will correct it.
