# PalaceSimEngine — Unity Setup & Optimization Guide

This folder (`/Users/rayma/PalaceSimEngine-Unity`) is a **Unity-ready copy** of `PalaceSimEngine` with all Unity-readiness improvements applied while leaving your original `/Users/rayma/PalaceSimEngine` untouched.

## What Changed vs. Original

1. **Local Unity UPM Packages + `.asmdef` Isolation**
   - `GameEngine.Core/` now includes `package.json` (`com.palacesim.core`), `GameEngine.Core.asmdef` (`noEngineReferences: true`), and `link.xml`.
   - `Directory.Build.props` redirects `dotnet` build outputs into `.build/` so Unity never sees conflicting `bin/` or `obj/` files inside `GameEngine.Core/`.
   - `UnityIntegration/` is a ready-to-import UPM package (`com.palacesim.unity`) containing `PalaceGameDataAsset`, `UnityServerTimeProvider`, `PalaceSimBootstrap`, and `PalaceHudPresenterBase`.
2. **IL2CPP Stripping Protection (`GameEngine.Core/link.xml`)**
   - Preserves all `GameEngine.Core` reflection-deserialized state/config types, `BigNumberJsonConverter`, and `Newtonsoft.Json.Converters.StringEnumConverter` for iOS, Android, and WebGL IL2CPP builds.
3. **Compact & Atomic Saves (`SaveManager.cs`)**
   - Defaults to `Formatting.None` (~30–50% smaller JSON saves; pass `prettyPrint: true` for debug exports).
   - Writes atomically via a `.tmp` file + `File.Replace` to prevent save corruption on mobile kills.
4. **Zero-Allocation Hot-Path Queries & Due-Only Timer Sync**
   - `PlayerState`: `CountActiveHeirs()`, `CountAdultHeirs()`, `FillActiveHeirs(buffer)`, `FillAdultHeirs(buffer)`.
   - `HeirManager` & `AcademyManager`: replaced per-call LINQ scans with `for` loops and added `FillReadyHeirs(buffer)` and `PeekNext...UnixTime()`.
   - `SimulationEngine`: `GetNextTimerExpiryUnixTime()`, `HasPendingTimerExpiry()`, and `SyncTimersIfDue()` so Unity only syncs timers when an expiry is reached.
5. **Monotonic Server-Anchored Clock (`SyncedTimeProvider` / `UnityServerTimeProvider`)**
   - Prevents players from fast-forwarding offline rewards, levies, or gacha free pulls by changing their device clock once synced with a server timestamp.

---

## Importing into a Unity 2D URP Project

1. Create a new Unity project using the **2D (URP)** template (`com.unity.template.universal-2d`).
2. Install Unity's Newtonsoft.Json package via Package Manager (`com.unity.nuget.newtonsoft-json`) — UPM will also resolve it automatically from `com.palacesim.core`.
3. In **Window → Package Manager → `+` → Add package from disk...**, add:
   - `/Users/rayma/PalaceSimEngine-Unity/GameEngine.Core/package.json`
   - `/Users/rayma/PalaceSimEngine-Unity/UnityIntegration/package.json`
4. Copy the 7 JSON files from `Data/` into `Assets/GameData/` (Unity imports them as `TextAsset`s).
5. Right-click in the Project window → **Create → PalaceSim → Game Data Asset**, and assign the 7 `TextAsset`s.
6. Add `PalaceSimBootstrap` to a scene GameObject, assign the `PalaceGameDataAsset`, and subclass `PalaceHudPresenterBase` for your UI Toolkit or uGUI views.

---

## Recommended Next Steps in Unity

- **UI System**: Use **UI Toolkit** (UXML/USS maps cleanly to `GameEngine.VisualGui`) or **uGUI + TextMeshPro** (easier if you want particle/shader VFX layered into gacha pulls).
- **Draw Calls**: Pack retainer/consort portraits and HUD icons into **SpriteAtlas** assets.
- **Fonts & Localization**: Add `com.unity.localization` and configure TextMeshPro fallback atlases early if supporting CJK locales.
- **Live-Ops & Anti-Cheat**: Add `com.unity.addressables` for portraits/banners, and Unity Gaming Services (`com.unity.services.authentication`, `cloudsave`, `cloudcode`, `remote-config`) to move gacha rolls, gem spends, and `SyncServerTime()` server-side.
