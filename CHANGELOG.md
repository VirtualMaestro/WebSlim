# Changelog

All notable changes to `com.webslim.buildlevers` are recorded here.

## [0.1.0] — 2026-09-18

First release. Extracted from the editor scripts of the URPOptimization test bed, where every
number in the catalogue was measured.

### Added

- **Reporting.** `SizeReport` writes one markdown file per build: the build summary, the player
  settings that decide size and are invisible otherwise, the bytes actually on disk, the biggest
  packed assets, and SRP Core's own stripping dump. `PackedAssetIndex` is the single source of
  packed-asset data for the package. `IReportSink` is the extension point; a sink that throws is
  logged and skipped.
- **The lever contract.** `IWebSlimLever` requires a lever to declare, in code, what must be absent
  from the player if it worked. `LeverOutcome.NothingToDo` is distinct from both skip values and is
  logged as a warning.
- **The guard.** `LeverGuard` fails the build when an asset a lever reported removing is still in
  the player, naming the lever, the asset and its packed size. Keyed on levers that reported
  `Applied`, so "our lever broke" stays distinguishable from "Unity fixed it".
- **Levers.** L1 wasm release profile, L2 submodule stripping, L3 URP resource containers, L4
  shader variant stripping, L5 skybox and built-in lighting data.
- **Tools.** Font atlas rebuilder (L6), precondition test generator for L4, and
  `Tools/WebSlim/Explain Last Guard Run`.
- **Optional assemblies** for URP, the Web Stripping Tool, Build Report Tool and TextMeshPro. The
  core references nothing and installs into a project that has none of them.

### Notes

- L7 (Rendering Debugger assets) is deliberately not shipped: Core 17.6 deleted
  `Runtime/Debugging/Prefabs`, so the assets it used to hide are gone on their own. The mechanism is
  documented in the README for hosts on 6.3 or 6.5.
- `wasm2023` is opt-in. It raises the browser floor to Chrome 91 / Firefox 89 / Safari 16.4, and a
  package must not do that to a host project silently.
