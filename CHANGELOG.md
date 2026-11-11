# Changelog

All notable changes to `com.virtualmaestro.webslim` are recorded here.

## [0.7.0] — 2026-11-11

A new opt-in lever, L11, and the minimum editor moves to Unity 6000.6. On the reference project,
6000.6.8f1, stripping-tool 1.4.0: zero point 11,489,932 B, all levers without L11 6,076,441 B
(−47.1 %), with L11 5,280,484 B (−54.0 %). EditMode passes on 6000.6.8f1 (12 URP tests, 133 core
tests). Not verified: an install outside the reference project.

### Added

- **L11 — UI Toolkit out (opt-in, `stripUiToolkit`).** −795,957 B (−13.1 %), 36 → 32 engine
  modules. For the length of a build it rewrites package asmdefs and two Input System sources under
  `Library/PackageCache`, excludes the `UIElements` module and trims its linker roots, then restores
  every file — also after a failed build. `UiToolkitLever.Restore` is the manual entry point. The
  mechanism is `media.lightside.lean`'s (MIT). Not verified: touch, an Input System version other
  than 1.20.1.

### Changed

- **Breaking: `"unity": "6000.6"`** (was `6000.3`). Every current number in the README was measured
  on 6000.6.x; on 6000.3 the package was only ever seen to compile and pass its tests. A project on
  6000.3 stays on the `v0.6.0` tag.
- **`WEBSLIM_URP` needs URP 17.6.0** (was 17.0.0). On an older URP the `Editor.Urp` assembly is not
  compiled, so L3 and L4 are absent instead of running against a container layout they were not
  measured on.

### Removed

- **L3's `DebugShadersStripper`.** URP 17.6 removes `UniversalRenderPipelineDebugShaders` from a
  release build itself, so the stripper removed nothing and L3's log counted three containers where
  it took two (single-lever pair on 6000.6.2f1, 2026-09-23).

## [0.6.0] — 2026-09-24

Two new levers, a second optimisation pass in L2, and a fix for L2 stripping the wrong build. On the
reference project, 6000.6.2f1, the build goes from 6,731,381 B (0.5.0) to 6,075,959 B. That is
−47.3 % against a zero point that now includes Unity's default IL2CPP settings and PhysX.

### Added

- **L9, Brotli window 24.** Every Brotli file in `Build/` is recompressed at window 24 (16 MB)
  instead of Unity's 22 (4 MB), with Unity's loader marker kept. It runs after the build and again
  at the end of L2's strip pass. A file is replaced only if it round-trips byte for byte and got
  smaller. Measured on 6000.6.2f1: −110,541 B for the reference build. Setting `brotliWindow`,
  default 24; 22 or less turns it off.
- **L10, 3D physics backend off (opt-in).** It sets the physics backend to none so that PhysX is
  stripped: −500,653 B (−7.6 %) on the 2D reference project, 6000.6.2f1. It refuses when a scene
  or prefab carries a 3D physics component, and logs an error if one appears after the backend was
  turned off. Setting `disable3dPhysics`, default off. `StockWasmProfile.Apply` now resets the
  backend to PhysX.
- **Engine modules in the size report, and a module guard.** The report lists every engine module
  with the reasons the build gives for it (`BuildReport.strippingInfo`). A non-empty
  `allowedEngineModules` fails the build, or warns under `guardSeverity: WarnOnly`, when a module
  outside the list is linked.
- **L2 runs `wasm-opt -Oz` once more** over the stripped wasm, on wasm2023 builds only:
  −41,937 B on 6000.6.2f1. Setting `submoduleStripping.secondOptimizePass`, default on.

### Fixed

- **L2 could strip the previous build instead of the new one.** The stripping tool restores an
  existing `.bak` from `Library/` over the wasm it is given. It deletes that backup before a
  rebuild only if `build-guid.txt` survived in the output folder. With the output folder deleted
  and the project unchanged, a fresh 8,032,634 B wasm was stripped from the previous build's
  8,022,646 B backup, and the log reported the fresh size as "before". `Build For Stripping` now
  deletes the backups first.

### Measured

- **L1's two 0.5.0 settings, priced on 6000.6.2f1** (2026-09-24), one at a time against the full
  levers-on build: IL2CPP `OptimizeSize` is worth −744,536 B (−10.0 %) and managed stripping `High`
  −1,393,716 B (−17.2 %). Both shrink `.data` as well as wasm. With the 0.5.0 zero point, the
  reference project's total becomes 11,524,374 B → 6,731,381 B, −41.6 %.

## [0.5.0] — 2026-09-24

L1 now owns two more player settings. A project that updates builds a different player: that is
the point, and it is why this is a minor version.

### Changed

- **L1 sets IL2CPP code generation to `OptimizeSize`** ("Optimize for code size and build time"),
  which turns on full generic sharing, and **managed stripping to `High`**. Both are on by default
  and each has its own opt-out, `wasmProfile.optimizeCodeSize` and
  `wasmProfile.highManagedStripping`. Opting out leaves the host's own value in place rather than
  choosing another one. Both appear in the `WasmProfile:` log line with before/after values, and
  either one differing is enough for L1 to report `Applied`.
- **`StockWasmProfile.Apply` resets both** to Unity's defaults for a new IL2CPP project,
  `OptimizeSpeed` and `Minimal`. Without that a levers-off build would quietly keep what L1 wrote
  on the previous build, which is the failure `StockWasmProfile` exists to prevent. A zero point
  taken with 0.4.x is therefore not a zero point for 0.5.0.

### Not measured

- Neither setting has a matched pair on the reference project yet. The L1 figure in the README
  predates them and says so. High stripping breaks reflection-only code at runtime with a build
  that succeeds, so the README asks for one full play-through and a re-recorded L2 profile after
  enabling it.

### Added

- `Research~/2026-09-size-levers-6000.3-6000.6.md`: research on further size levers
  for 6000.3 and 6000.6 — hypotheses for matched pairs, not a catalogue.

## [0.4.2] — 2026-09-23

Documentation only. No code changed since 0.4.0.

### Changed

- README, L3: re-measured on 6000.6.2f1 as a single-lever pair. It takes two containers off the
  player, the XR and VRS ones, and pays −624 B on a 2D project. URP 17.6 strips
  `UniversalRenderPipelineDebugShaders` by itself, so L3's `removed 3` log line counts one container
  it did not need to remove. The lever table says so too.
- README, "What is not here": the utility shaders (`CoreBlit` and five more). The ceiling with every
  variant stripped is −10,596 B on the wire, so there is no lever.

## [0.4.1] — 2026-09-23

Documentation only. No code changed, so a project on 0.4.0 builds the same player.

### Added

- **`AGENTS.md`**: the package's operating surface for an agent installing it. It lists the
  settings asset, the environment variables, the `-executeMethod` entry points, the
  `versionDefines` gates, and the two rules a measurement must follow. It has no numbers.

### Changed

- README: **6000.6.2f1 / URP 17.6** added to the verified editors, and the per-lever worths are
  said to come from a pair measured before the reference project fixed its Addressables
  preservation. They still compare lever against lever; the current headline is
  8,776,164 → 6,727,179 B (−23.3 %).
- README: `decompressionFallback` is listed under "What is not here, and why". Turning it off saves
  90,892 B of `loader.js` and works only on a host that sends `Content-Encoding: br`.

## [0.4.0] — 2026-09-19

One lever written, measured and deleted in the same day, and the measurement is the release.

### Added

- **`AssetFileBackup.MatchesFileOnDisk`** — whether the file is still byte-for-byte the copy,
  without writing anything. A destructive lever that intends to leave the asset untouched needs this
  and not a restore. The bytes stay private on purpose: the first attempt at the comparison lived in
  the caller, re-read the file and compared it with itself, which is a check that passes always. The
  test asserts both directions, because that is the one it would have failed.

### Not shipped: L8, URP internal resource containers

URP 17.6 adds 109,876 B of shaders that no stripper touches — the colour and depth mip pyramids
(71,475 B), the screen-space reflection shaders (34,407 B) and `UIBackdropFilterComposite`
(3,994 B). Their containers are `internal` to the pipeline assembly, so
`IRenderPipelineGraphicsSettingsStripper<T>`, which takes the container as a compile-time generic
argument, cannot be implemented for them. L8 reached the settings list through public API instead and
removed the entries for the duration of a build.

It was worth **−815 B**, and 332 B of that was the settings asset itself shrinking in the player. All
six shaders shipped in both halves of the pair, identical bytes, 1530 packed sources either way.

Two further edits, each a real build, said why: deleting the containers from the asset on disk had
URP regenerate them on load, and nulling their shader fields on disk had URP refill them via the
`ResourcePath` reload. The shaders are pulled in by the AssetDatabase dependency scan over the global
settings asset, and URP repairs that asset before a build can see any edit to it.

So L8 is deleted rather than kept for a future URP version: its mechanism edits the in-memory list,
which is not what the scan reads. It could not have paid on any version, not merely on this one. A
lever that cannot deliver the category it is named after is the silent failure this package exists to
prevent, one level up.

The SSR half remains a genuine upstream defect — `ScreenSpaceReflectionRendererFeature` and URP's own
stripper for that container are both inside `#if URP_SCREEN_SPACE_REFLECTION` while the container is
not, and it declares `isAvailableInPlayerBuild => true`. With the define off, 34,407 B ship for a
feature whose type does not exist. Only a fix upstream can collect it.

Measured on Unity 6000.6.2f1 / URP 17.6. Recorded in `docs/webgl-size-levers.md` in the reference
project.

## [0.3.0] — 2026-09-19

The defect the first foreign install found, fixed at its root, plus the rename that was cheapest to
do while there is exactly one consumer.

### Fixed

- **A precondition test that never ran was accepted as a guard.** L4 refuses to clear the 2D light
  and shadow variants until the host project holds a test that fails the day someone adds a
  `Light2D`. Both the generator that writes that test and the lever that requires it checked only
  that a file existed at the configured path — and a path is not a test. A file in a folder no
  `.asmdef` governs compiles into a predefined assembly, which the Test Runner never collects, so
  the generator logged success, the lever saw the file, and L4 shipped believing it was guarded.
  Reproduced in a real project: 329 tests ran and the fixture was not one of them.

  `TestAssemblyProbe` now answers the question both of them were guessing at — is this path
  compiled into an assembly the EditMode Test Runner collects — by walking up to the nearest
  `.asmdef` exactly as Unity assigns scripts to assemblies, and requiring it to reference
  `UnityEditor.TestRunner` and target the Editor platform only. The generator checks before writing,
  because a file that will be rejected is worse than no file; the lever checks at build time,
  because that is where the decision has a price. An `.asmref` is refused rather than resolved: it
  names its assembly by GUID, and a guard that guesses is the thing this package exists to stop.
- **`Generate Precondition Tests` could silently overwrite the host's file in batch mode**, where
  `EditorUtility.DisplayDialog` answers for the user without showing anything. It now refuses and
  says so.

### Changed

- **The package id is `com.virtualmaestro.webslim`** (was `com.webslim.buildlevers`), matching the
  author's other packages and no longer claiming a reverse domain that is not his. Update the
  manifest entry and, if you had one, the `testables` entry. Done now because the only consumer is
  the author's; after a real user it would be a breaking rename for no gain.

## [0.2.0] — 2026-09-19

First release from the package's own repository, and the first install into a project that is not
the reference project: **WatterEscape, Unity 6000.3.24f1, URP 17.3** — two minors below the bed the
catalogue was measured on. It compiled with no errors, all three optional assemblies resolved, and
89/89 EditMode tests passed there. The portability claim is now observed rather than asserted.

### Removed

- **The Build Report Tool adapter** (`Editor.BuildReportTool`, `BrtApi`, `BrtReportSink`,
  `BrtReportCommand`) and the `WEBSLIM_BRT` detector that fed it. It was an optional per-asset
  report table over a paid Asset Store asset; the core markdown report already answers the same
  question, and the adapter charged every project that did *not* own the asset two Unity warnings
  per compile (`…asmdef will not be compiled because it exists outside the Assets folder`) plus a
  committed, target-group-scoped scripting define that churned `ProjectSettings.asset` between
  machines. The `IReportSink` seam it plugged into stays, along with the tests that exercise it —
  an outside reporter can still be added without the core learning about it.
- **The `WEBSLIM_URP_17_6_OR_NEWER` version define.** Declared since the port and never used by a
  single line: L3 and L4 compile unchanged against URP 17.3 and 17.6, which the WatterEscape install
  demonstrated. A define nothing reads is a version claim nothing enforces.

### Documented

- **`Tools/WebSlim/Generate Precondition Tests` can write a file that never runs.** Its default path
  is `Assets/Tests/EditMode/`, and in a project whose tests live elsewhere that folder is covered by
  no test asmdef: the file compiles into a predefined assembly, the Test Runner never collects it,
  and L4 ships believing it is guarded. Reproduced in WatterEscape — 329 tests ran, the fixture was
  absent, the command logged success and the build exited 0. Recorded under Known gaps; the refusal
  that should replace the silent write is not written yet.
- **A package installed from a Git URL is not a testable**, so its tests are invisible until the
  host adds `"testables": [ "com.virtualmaestro.webslim" ]`. Until then `-runTests` reports
  `testcasecount="0"`, `result="Passed"` and exit code 0. The README now says so next to the install
  line.
- The README's install section now names a Git URL and a pinned tag, states the verified
  Unity/URP pairs, and says what a missing optional dependency costs.

## [0.1.2] — 2026-09-18

A second independent review, over the 0.1.1 fixes. Two of its three findings were defects **in those
fixes**, and one was a test of mine that guarded nothing.

### Fixed

- **The font rebuilder restored on every logged return, but not on a throw.** Between attaching the
  source font and detaching it again the asset is emptied, in Dynamic mode, with the TTF attached —
  and the reflection into `m_FaceInfo`, which depends on a private TMP field name, is a realistic
  thrower. An exception left exactly that on disk, 300 KB of font included. The destructive window
  now restores and rethrows.
- **The restore cleared the dirty state before writing the backup**, so a failure in the first step
  meant the copy never reached disk at all. The bytes go down first now.
- **`Resolve_ReturnsTheSameInstanceEveryTime` passed for the wrong reason.** This project has a
  settings asset, so both calls returned it and the cached-default branch never ran — the test
  passed with the fix reverted. It now exercises that branch through an internal seam.

### Added

- `AssetFileBackup` — the capture/restore/compare mechanism, lifted out of the font rebuilder,
  with the ordering constraints documented where they are enforced.
- `AssetFileBackupTests`, the regression test the restore never had. Verified by breaking the
  restore on purpose: `Restore_LeavesNothingDirtyToBeFlushedLater` fails without the fix. The first
  version of this test did not — it saved the asset before restoring, which clears the dirty flag
  and removes the very condition the bug needs.

### Changed

- `WEBSLIM_BUILD_LOG` is one shared constant rather than a magic string in two files.
- The generated precondition test says in its header that its namespace is the package's, not the
  host's, and may be renamed.

## [0.1.1] — 2026-09-18

Fixes from the first independent review of 0.1.0. Two of them are the same mistake the package is
built to catch: a step that reported success without checking.

### Fixed

- **L6 destroyed the font asset before verifying it.** The rebuild saved to disk and *then* reported
  which characters had been lost. It now verifies first and writes only on success; every failure
  path — including a `LoadFontFace` error after the asset has already been cleared — restores the
  file.
- **The L6 restore did not hold, and said it had.** Writing the backup and reimporting is not
  enough: the rebuild leaves the loaded objects dirty and Unity flushes them back over the file at
  quit. The restore now clears the dirty state, forces the save while it is still observable, and
  compares the bytes before claiming the asset is untouched.
- **L2 logged where it had to fail.** A strip that reported failure, or that did not shrink the
  wasm, now throws `WebSlimStripFailedException`. The stripping tool logs an error and lets
  batchmode exit 0, so nothing downstream could tell a stripped build from an unstripped one.
- **Build Report Tool could never produce a report named after the build step.** The sink was only
  reachable from inside a build, where the log does not yet contain the build. Added
  `Tools/WebSlim/Generate Build Report From Log`, which is what the three ported workarounds were
  written for.
- `?.` on a `UnityEngine.Object` in the font rebuilder, which bypasses Unity's overloaded `==`.
- `WebSlimSettings.Resolve()` created a new `ScriptableObject` on every call in a project with no
  settings asset — the exact case the package is for.

### Changed

- L2 warns when the profile it is handed does not name an editor version in its filename; that is
  the only cross-version check available, so a file it cannot check now says so.
- The generated precondition test is emitted into a namespace.
- Known gaps in the README now list L3 among the levers the guard cannot check, the filename-based
  limit of the cross-version check, and the `WEBSLIM_BRT` define being a committed per-target-group
  project setting.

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
