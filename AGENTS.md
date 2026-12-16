# EuropaOdyssey Contributor & AI Agent Guide

Before designing, scaffolding, modifying, or reviewing any code in this repository:

1. **Read [HANDOFF.md](HANDOFF.md) first** to get the complete product vision, verified `Barotrauma.dll` (`1.15.33.2`) source findings, 5-subsystem architecture, slider balance design, community reference matrix, and Phase 0–4 roadmap.
2. **Official C# Plugin Architecture (`IBarotraumaPlugin`)**:
   - Build for official Barotrauma C# plugins (`PluginInfo.xml`, `ClientSource` + `ServerSource` + `SharedSource` + `Tests`, `.NET 8`, `0Harmony.dll`), **not** legacy LuaCsForBarotrauma.
   - Reference sibling project `..\XenoEnergistics` for proven `.csproj`, `build.ps1`, `ISettingsService`, and `Plugin.cs` patterns on this machine.
3. **Verify Against `Barotrauma.dll` Before Patching**:
   - Never guess Barotrauma method signatures or engine internals from memory. Inspect `E:\SteamLibrary\steamapps\common\Barotrauma\Barotrauma.dll` directly (e.g., via isolated `AssemblyLoadContext` + bundled `ICSharpCode.Decompiler.dll`) before writing any Harmony patch.
4. **Compatibility & Save-Safety Rules**:
   - **Zero `<Override>`**: Never add `<Override>` tags in `Content/` XML; modify level/balance behavior dynamically at runtime.
   - **Never pollute `.sub` saves**: Balance multipliers (fuel, deterioration, engine thrust, sonar range) must apply dynamically at runtime rather than overwriting serialized item/component properties.
   - **Deterministic level generation**: Client and Server must produce bit-consistent level geometry from the same seed and synced `ServerAuthority` settings.
   - **Strictly safe .NET plugin**: No external network calls, no arbitrary host filesystem access outside sanctioned mod/save hooks, no `DllImport` / `unsafe` / `Process.Start`, and never commit `bin/`, `obj/`, `.dll`, or `.pdb` artifacts.
5. **Mandatory Verification Before Finishing Any Code Change**:
   - Confirm `Barotrauma.exe` is not running, then run `./build.ps1` (Client + Server + xUnit Tests).
   - Verify 100% key parity between `Content/Texts/ChineseSimplified.xml` and `Content/Texts/English.xml`.
   - Verify `Server.dll` TypeRefs contain zero Client-only UI/Graphics/Input types.

## Code Intelligence Workflow (Serena + rg/ast-grep + Stop Gate)

The efficiency discipline for this repository is three tracked pieces working
together — read
[.agents/rules/code-intelligence-tooling.md](.agents/rules/code-intelligence-tooling.md)
in full before large-scale reading or refactoring; this section is the map:

1. **Own code, symbol-level (Serena MCP):** activate the `EuropaOdyssey`
   project; symbol overview before reading large files, targeted extraction
   instead of whole-file slices, diagnostics immediately after editing.
   `SharedSource` changes must be clean in both Client and Server assembly
   contexts. C# symbol-path pitfalls are recorded in the rules file only
   after real-use verification.
2. **Vanilla Barotrauma tree, text + structure (`rg` + `ast-grep`):** `rg`
   for full-text search of decompiled sources and vanilla Content,
   `ast-grep` YAML `kind:` rules for structural audit (Harmony patch targets
   in both attribute and `TargetMethod` forms, multi-line signatures).
   Never point Serena at the decompiled vanilla tree; summarise large JSON
   output instead of pasting it into context.
3. **Stop gate (`.agents/hooks.json` → `tools/stop_gate_hook.py`):** runs
   localisation parity, XML well-formedness, and zero-`<Override>` checks on
   dirty files before an agent may stop. Second-scale complement to
   `./build.ps1`, never a replacement for it.

For client UI changes, prefer the offline preview loop when a sibling
`BaroUiPreview` checkout is available: render English and Chinese (plus
1280x720 for dense panels), inspect the PNGs directly, and keep preview
artifacts outside the shipped mod folder.
