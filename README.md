# EuropaOdyssey

[![Game Version](https://img.shields.io/badge/Barotrauma-1.15.33.2-1f6feb)](https://store.steampowered.com/app/602960/Barotrauma/)
[![Framework](https://img.shields.io/badge/.NET-8.0%20%7C%20IBarotraumaPlugin-512bd4)](https://dotnet.microsoft.com/)
[![LuaCs](https://img.shields.io/badge/LuaCs-Not%20Required-2ea043)](#architecture--compatibility)

**EuropaOdyssey** is a native C# plugin (`IBarotraumaPlugin`, `.NET 8`, `0Harmony`) for **Barotrauma `1.15.33.2`**. It reshapes the vanilla 8–10 minute A→B corridor loop into a **slow-paced, large-sector deep-sea sandbox** focused on submarine life, long-range early-warning sensors, deterministic open-sea ecology, and zero save pollution.

> **EuropaOdyssey** 是面向《潜渊症（Barotrauma）》`1.15.33.2` 的原生官方 C# 插件（无需 `LuaCsForBarotrauma`），旨在将原版短平快的 A→B 走廊过关重塑为**慢节奏、大海域、重艇内生活感与远距预警**的深海远航沙盒体验。

---

## Implemented Features (Phase 0 – Phase 2)

### 1. Large Sectors & Engine-Level Performance (Phase 1)
- **Dynamic Sector Scaling (`1.00× – 3.00×`)**: Scales navigable `LocationConnection` levels up to `260,000 × 140,000 px` on the `2,000 px` grid (`Outpost` levels remain untouched), maps `Level.GetRealWorldDepth` proportionally, and restores original unscaled `LevelData.Size` during `LevelData.Save` so campaign saves stay clean.
- **`Level.Generate` $O(N^2)$ Optimization (Client & Server)**: Harmony IL transpiler replaces quadratic loops in `Level.Generate` (Voronoi cell overlap checks via `2,000 px` spatial grid, `edge.IsSolid` via `HashSet`, and Client cave wall partitioning via `Dictionary`).
- **16k Wall Frustum Chunking (Client)**: Partitions level wall vertex buffers (`WallBuffer`, `WallEdgeBuffer`, `WallInnerBuffer`) into `16,000 × 16,000` spatial chunks and culls off-screen chunks against `Camera.WorldView` every frame with zero per-frame allocations.

### 2. Deep-Sea Life Balance Sliders & Presets (Phase 1)
All balance adjustments apply **dynamically at runtime** without mutating `.sub` submarine saves or item XMLs, and sync via Barotrauma's native `ISettingsService` (`SettingSyncMode.ServerAuthority`).

| Preset | Fuel | Deterioration | Cruise Thrust | Corridor Monsters | Sector Scale | Sonar Range | Routine Loot |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Deep Sea Life (Default)** | `0.50×` | `0.50×` | `1.25×` | `0.50×` | `2.00×` | `2.00×` | `0.75×` |
| **Vanilla Hardcore** | `1.00×` | `1.00×` | `1.00×` | `1.00×` | `2.00×` | `2.00×` | `1.00×` |
| **Relaxed Voyage** | `0.30×` | `0.30×` | `1.35×` | `0.30×` | `2.00×` | `2.50×` | `0.75×` |

- **Natural Deterioration**: Only slows passive wear when `ForceDeteriorationTimer <= 0f`; flood, combat, overload, and sabotage damage stay at full vanilla severity.
- **Corridor Monsters Only**: Scales wandering `MainPath | SidePath` ambient events without diluting Ruins, Wrecks, Caves, Abyss, or Beacon Stations.
- **Routine Loot Moderation**: Moderates routine auto-placed loot in Wrecks and Beacon Stations while protecting player subs, outposts, ruins, and `alien` / `artifact` / `geneticmaterial` / `logbook` / `idcard` / `missionitem` / `genesplicer` items.

### 3. Extended Sensors, Optical Periscope, A-Life & Abyss Basin (Phase 2)
- **Three-Tier Submarine Sonar (Client)**: Adds a compact tier button (`SHORT` / `CRUISE` / `DEEP`, e.g. `100m / 200m / 350m` at default `2.00×`, capped at `45,000 px`) to ship-mounted terminals (handheld sonars untouched).
  - Breaks the vanilla `Level.GetCells(..., 7)` 140m terrain ceiling dynamically (`7–26` grid depth).
  - Applies adaptive `CreateBlipsForLine` step LOD, `DrawBlip` scale compensation, `Steering` click-to-steer range alignment, a 50% calibration ring, and a 4-quadrant non-overlapping cursor distance readout.
  - Temporarily scopes `Sonar.range` only during HUD/draw calls and decouples `AITarget.SoundRange` (`1.00× / 1.15× / 1.35×`) for compatibility with mods like **Real Sonar**; disabling `eo_enable_extended_sensors` skips all `Sonar` patches so **Extended Sonar Range (ESR)** can take over cleanly.
- **Optical Zoom Periscope & Rangefinder (Client)**: Smooth scroll-wheel zoom (`0.45× – 1.40×`, middle-click reset) with wide-angle lookahead boost (up to `1.85×`) and a bottom-center `OPTICS | RNG | BRG` HUD bar on `FocusOnSelected` periscopes/turrets.
- **A-Life Dormant MacroAgent Ecology & MP Sync**: Continuously simulates out-of-range (`!Enabled`) large creatures and abyssal leviathans at `2 Hz`, projects faint long-range active sonar echoes (with `LEVIATHAN ECHO` highlight rings), syncs up to 32 dormant contacts at `1 Hz` over `IGameNetwork`, and calls `Character.TeleportTo` cleanly right before `DisableDistance` wake-up.
- **Deterministic Open Abyss Boss Basin (Client & Server)**: Uses a 64-bit FNV-1a hash of `Level.Seed` (consuming zero `Barotrauma.Rand` calls) to depress seafloor ridges and route abyss islands around an open boss arena in large abyss zones.

---

## Console Commands (`F3`)

| Command | Description |
| :--- | :--- |
| `eo_status` | Prints active module toggles, sliders, effective fuel multiplier, level size, Abyss Basin bounds, sensor patch states, and A-Life `MacroAgent` counts. |
| `eo_preset <life\|hardcore\|relaxed>` | Switches the balance preset and persists it immediately. |
| `eo_perf` | Prints `Level.Generate` timings, IL transpiler site counts, `16k` wall chunk culling telemetry, and A-Life wake-up sync stats. |

---

## Building from Source

> Requirements: **.NET 8 SDK**, a local installation of **Barotrauma (`1.15.33.2`)**, and `Barotrauma.exe` closed before building.

```powershell
# Default path: E:\SteamLibrary\steamapps\common\Barotrauma
.\build.ps1

# Or specify a custom Barotrauma install directory
.\build.ps1 -BarotraumaDir "D:\Games\Barotrauma"
```

`build.ps1` automatically:
1. Builds `EuropaOdyssey.Client.dll` (`bin\Client\`) and `EuropaOdyssey.Server.dll` (`bin\Server\`).
2. Runs the **xUnit test suite** (`Tests\EuropaOdyssey.Tests.csproj`).
3. Verifies 100% localization key parity between `Content\Texts\ChineseSimplified.xml` and `Content\Texts\English.xml` (`KEY_DIFF = 0`) and zero `<Override>` XML tags.
4. Audits `EuropaOdyssey.Server.dll` PE metadata to guarantee **0 forbidden Client UI/Graphics/Input TypeRefs**.

---

## Architecture & Compatibility

- **Official C# Plugin**: Uses `PluginInfo.xml` + `IBarotraumaPlugin` (`ClientSource`, `ServerSource`, `SharedSource`, `Tests`) — no `LuaCsForBarotrauma` dependency.
- **Zero `<Override>` XML**: No vanilla XML overrides in `Content/`.
- **Modular Toggles**: Independent toggles for Big Sectors, Balance Sliders, Extended Sensors, Optical Periscope, A-Life MacroEcology, Abyss Boss Basin, `O(N²)` LevelGen Fix, and 16k Wall Chunking.
- **DedicatedServer Safe**: Server assembly compiles against `DedicatedServer.dll` with zero Client graphics/UI dependencies.

---

## Roadmap

- [x] **Phase 0**: Dual-target `IBarotraumaPlugin` project scaffolding, `ISettingsService` UI, bilingual localization, CI build & audits
- [x] **Phase 1**: Dynamic sector scaling (`1.0×–3.0×`), `Level.Generate` $O(N^2)$ transpiler fix, `16k` wall frustum chunking, and 7 runtime balance sliders
- [x] **Phase 2**: 3-tier adaptive sonar + `Steering` sync, optical zoom periscope + rangefinder, A-Life dormant `MacroAgent` echoes + MP sync, and deterministic Abyss Boss Basin
- [ ] **Phase 3**: Multi-POI sector director (4–6 POIs), Home Outpost Pit-Stop return with exploration ledger, Star-Map Multi-Exit tunnels, and speculative async Voronoi pre-generation + cruise transition
- [ ] **Phase 4**: Safe anchor checkpointing (Sidecar JSON save/load) & full multiplayer/modpack compatibility polish

See [HANDOFF.md](HANDOFF.md) and [AGENTS.md](AGENTS.md) for detailed engine internals and contributor guidelines.
