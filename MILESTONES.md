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

### Features
- [ ] Project setup, folder structure, scene flow, Git LFS
- [ ] English/Gujarati text + Gujarati shaping plugin, real-device sample (iPhone + Android) in week 1 — Android done, iPhone pending
- [x] API client, token storage, min-app-version check (written, not yet compiled in Unity)
- [ ] Register (adult / parent), verify email, login, forgot/reset password
- [ ] Avatar picker (16), DOB/age group, username availability check
- [ ] Parent PIN, child profiles, profile switching, activity heartbeat
- [ ] Account/profile deletion screens
- [ ] Wireframes + visual design approved by Loyadham
- [ ] Verified by Abhinav and merged
