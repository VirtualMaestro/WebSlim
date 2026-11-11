# WebSlim Build Levers

A drop-in Unity 6 Editor package that applies measured Web build-size levers during a build, writes
a before/after size report, and **fails the build when a lever stops paying**.

It is an analyser plus a lever catalogue, **not a "delete unused" pass**. Nothing this package
removes was unused: every asset in the catalogue below was formally referenced — by a resource
container, by a scene's default lighting, by a renderer's shader list — and a tool that looked for
unreferenced assets would have found none of it.

## Why the guard is the point

On 2026-09-18, on the project these numbers come from, lever L7 looked for a folder that Core 17.6
had deleted, found nothing, returned normally, and shipped a build 79 KB fatter with no error, no
warning and no log line. It had been believed to work for three weeks. In the same session
Addressables stopped loading its catalog and the player started anyway, again with nothing in the
log.

A lever that cannot assert its own effect stops paying silently on the next engine release. So a
lever here declares, in code, what must be **absent** from the player if it did its job
(`IWebSlimLever.ExpectedAbsent`), and the guard checks exactly that against the build report. The
deny-list cannot drift away from the levers it guards, because the levers write it.

Two outcomes are deliberately different:

- **`NothingToDo`** — the lever ran and changed nothing. A warning naming the lever. This is the
  line whose absence cost a day.
- **A guard violation** — a lever reported `Applied` and the asset is still in the player, or still
  over the byte budget the lever promised. The build fails, naming the lever, the asset and its
  packed size.

Only levers that reported `Applied` contribute deny-list entries. That is what keeps "our lever
broke" distinguishable from "Unity fixed it".

## Installation

Add it to `Packages/manifest.json`:

```json
"com.virtualmaestro.webslim": "https://github.com/VirtualMaestro/WebSlim.git#v0.7.0"
```

Pin a tag. A bare URL tracks the default branch and re-resolves to whatever is on it, which is the
same silent drift this package exists to catch.

Then run `Tools/WebSlim/Create Settings Asset` and enable what applies. Without the asset the
package still runs, on in-memory defaults: every lever enabled, no extra deny patterns, and a guard
that fails the build.

### Requirements

Unity `6000.6` or newer and a Web build target. Measured on **6000.6.1f1**, **6000.6.2f1** and
**6000.6.3f1**, all URP 17.6. Releases up to 0.6.0 also installed on 6000.3.24f1 / URP 17.3; that
editor is no longer supported, and a project on it stays on the `v0.6.0` tag.

The core Editor assembly (`WebSlim.BuildLevers.Editor`) **references nothing** and runs on
`UnityEditor.Build.Reporting` alone, so it installs into a project that has no URP, no Web Stripping
Tool and no TextMeshPro. A test pins that. Three optional assemblies light up when their dependency
is present, resolved through `versionDefines`:

| Assembly | Needs | Adds |
|---|---|---|
| `…Editor.Urp` | `com.unity.render-pipelines.universal` ≥ 17.6 | L3, L4 |
| `…Editor.WebStripping` | `com.unity.web.stripping-tool` ≥ 1.3.0 | L2's build/profile/strip loop |
| `…Editor.TextMeshPro` | `com.unity.ugui` ≥ 2.0 | the font atlas rebuilder (L6) |

A missing dependency costs its levers and nothing else — the assembly is simply not compiled.

### Running the package's own tests

A package installed from a Git URL is not a testable by default, and the Test Runner will show none
of its tests while reporting **exit code 0 and a passing run**. To see them, add the package to
`testables`:

```json
"testables": [ "com.virtualmaestro.webslim" ]
```

92 EditMode tests, no scene and no play mode required.

## The levers

Every number below was measured on the reference project — **Unity 6000.6.1f1, URP 17.6, 2D
renderer, Addressables, WebGL2, Brotli** — as a matched pair, the same project built with and
without the levers. A number without an editor version is a false claim waiting to happen: the
6.3 → 6.6 upgrade changed L2's worth by 38 % and made L7 redundant outright.

> **These are per-lever worths against each other, and they stand.** They come from a pair built
> before the reference project fixed an Addressables preservation bug, so the *absolute* totals of
> that pair are the sizes of an under-preserved build. Each lever's figure was still measured inside
> one pair on one day, which is what makes it comparable. The current headline for the reference
> project, re-measured on **6000.6.2f1** with correct preservation and a 0.5.0 zero point, is
> **11,524,374 B → 6,075,959 B, −47.3 %** for all levers together, L9 and L10 included. Of the
> other levers, only L3, L9, L10 and L1's two 0.5.0 settings have been re-measured on that editor.

| Lever | Measured worth (6000.6.1f1) | Verified by |
|---|---|---|
| L1 wasm release profile | part of −871,100 B (L1 + L3–L5); on 6000.6.2f1 `OptimizeSize` alone −744,536 B (−10.0 %) and `High` alone −1,393,716 B (−17.2 %) | wasm and `.data` size |
| L2 submodule stripping | wasm −1,158,688 B (−19.8 %) | wasm size |
| L3 URP resource containers | ≈0 on a 2D project (−624 B on 6000.6.2f1); strips the XR and VRS containers, while URP 17.6 strips the debug-shader one itself | the strippers' own record, Core's stripping dump |
| L4 shader variants | Shaders 439.1 → 175.0 KB | report category |
| L5 skybox / lighting data | `unity_builtin_extra` 538,829 to 6,476 B | guard + report |
| L6 font atlas | −197 KB uncompressed, −54 KB on the wire | report category |
| L10 3D physics backend off (opt-in) | −500,653 B (−7.6 %) on 6000.6.2f1, 2D project | wasm size, the `L10:` log line |
| L11 UI Toolkit out (opt-in) | −795,957 B (−13.1 %) on 6000.6.8f1, after the L2 pass, uGUI-only 2D project | the engine-module guard, the `L11:` log lines |
| L9 Brotli window 24 | −110,541 B on 6000.6.2f1 (wasm −107,952, `.data` −2,589) | file sizes, the `L9:` log line |

### L1 — wasm release profile

**Removes:** exception-handling code, debug symbols, unoptimised code size, per-type copies of
generic code, and managed code nothing statically reaches. `exceptionSupport = None`,
`debugSymbolMode = Off`, `codeOptimization = DiskSizeLTO`, IL2CPP code generation `OptimizeSize`,
managed stripping `High`, and optionally `wasm2023`.

**Measured on 6000.6.2f1 (2026-09-24), one setting at a time against the full levers-on build:**
IL2CPP `OptimizeSize` is worth −744,536 B (−10.0 %; wasm −478,872, `.data` −265,664), and managed
stripping `High` −1,393,716 B (−17.2 %; wasm −705,329, `.data` −688,360). The two do not add up,
because each was measured with the other one on. Both shrink `.data` too, through the IL2CPP
metadata that ships with the surviving types, so judge them on the whole build and not on wasm
alone.

**Mechanism:** player settings, written to the global settings during the build's preprocess
callback. A build profile carrying serialized overrides silently shipped a 33 MB wasm on the
reference project once, so this deliberately does not use one.

**⚠ Browser floor.** `wasm2023` raises the minimum browser to **Chrome 91, Firefox 89, Safari
16.4**. It is off until you set `wasmProfile.allowBrowserFloorRaise`, and the lever warns on every
build while it is off. `exceptionSupport = None` is equally aggressive in a different way: a runtime
exception kills the player instead of being caught. It is on by default because that is the measured
configuration; turn it off with `wasmProfile.disableExceptions`.

**⚠ Generic code gets slower.** `OptimizeSize` ("Optimize for code size and build time") turns on
IL2CPP full generic sharing: one shared body per generic instead of one per value type. Code that
leans on value-type generics in hot loops pays for it at runtime. Turn it off with
`wasmProfile.optimizeCodeSize`.

**⚠ High stripping fails at runtime, not at build time.** Anything reached only through reflection,
`SendMessage`, a string type name, or a type that only appears inside an asset bundle is removed
unless a `link.xml` or `[Preserve]` keeps it, and the build succeeds either way. A `link.xml`
inside a *package* is not read by the linker; it has to live under `Assets/`. Play every scene of
the build once after enabling it, and re-record the L2 profile: the code the profile was recorded on
has changed. Turn it off with `wasmProfile.highManagedStripping`.

**Precondition:** a non-development WebGL build.

**How it fails silently:** `codeOptimization` lives in `Library/EditorUserBuildSettings.asset`,
which is per-machine and not committed, so a fresh clone or a CI runner starts without it. The lever
writes it every build rather than trusting it.

**How to verify it paid:** the wasm size, and the one-line `WasmProfile:` entry in the build log
naming all six settings with their before/after values. The size report's header prints the
code generation and stripping level the build actually used.

**The guard cannot check L1** — it changes code generation, not the asset set — so it declares
nothing and takes the "declares nothing the guard can check" warning. That is correct and expected.

### L2 — Web submodule stripping

**Removes:** engine submodules the game never reaches, from the finished wasm.

**Mechanism:** Unity's Web Submodule Stripping Tool, replaying a profile recorded from an
instrumented build. It is **not** a build callback: `Tools/WebSlim/Submodule Stripping/Build For
Stripping`, then `Build + Add Profiling`, play through every feature in a browser, save the report,
then `Strip From Report`.

**Precondition:** a build with `debugSymbolMode = Embedded` — the tool maps wasm functions to
submodules through the debug symbols and fails with `Build is missing debug information` without
them. The package handles the handover between L1 and L2 automatically; L1 would otherwise take the
symbols away mid-build.

**⚠ The profile is bound to the editor version that produced it.** The 6.3 → 6.6 re-record went
from 184 submodules (50 used) to 165 (67 used), with the taxonomy itself changed: UI Toolkit no
longer splits per widget, Animation and Box2D now do. Replaying across versions strips the wrong
things and says nothing. Profiles live at
`<profileDirectory>/submodule_report-<version>.json`, and a profile whose filename names another
version is refused.

**How it fails silently:** the tool logs an error, returns `false`, **and batchmode still exits 0**.
Judge it by the wasm size, never the exit code — the package records the before/after bytes and
fails loudly if the wasm did not shrink. In `release` mode (`MissingSubmoduleErrorHandling = Ignore`)
an unplayed code path dies silently in the browser, which is why the package defaults to `LogError`
instead: the first run should surface a missing path as a console line, not a dead build.

**Second `-Oz` pass (since 0.6.0).** After the strip, L2 runs `wasm-opt -Oz` once more over the
stripped wasm. The tool's own pass has already run by then, but the whole `-Oz` pipeline still found
**−41,937 B** on the wire on 6000.6.2f1 (4,812,241 → 4,770,304 B). All three demos of the reference
project played. `--converge` found only −185 B more and took twelve minutes, so the package runs a
single pass. It runs only on a `wasm2023` build, because the feature set it enables is wasm2023's.
If validation or the pass itself fails, the stripped wasm is kept and a warning is logged. Turn it
off with `submoduleStripping.secondOptimizePass`.

**⚠ A stale backup is stripped instead of the new build.** `StripBuild` treats an existing
`WebGL.wasm.unityweb.bak` under `Library/com.unity.web.stripping-tool/` as "stripped before". It
restores that file over the wasm it was given, and strips the restored file. The tool deletes the
backup before a rebuild only when `build-guid.txt` is still in the output folder. So deleting the
output folder and rebuilding an unchanged project (same build GUID) strips the *previous* build,
while the log still reports the new build's size as "before". The only sign is the tool's
`Restoring original wasm file for stripping.` line. Since 0.6.0, `Build For Stripping` deletes those
backups before it builds.

**How to verify it paid:** the recorded wasm delta in the log and in the run record.

### L3 — URP resource containers

**Removes:** `UniversalRenderPipelineRuntimeXRResources` and — only when WebGPU is not a target
graphics API — `VrsRenderPipelineRuntimeResources`. `UniversalRenderPipelineDebugShaders` is left to
URP, which removes it from a release build itself since 17.6; the stripper L3 carried for it up to
0.6.0 is gone.

**Mechanism:** `IRenderPipelineGraphicsSettingsStripper<T>`, the sanctioned Core hook. Consumers of
both null-check (`TryGet`), which is why these two and no others.

**⚠ Never strip `UniversalRenderPipelineRuntimeTextures`.**
`UniversalRenderPipeline.SetupPerFrameShaderConstants` dereferences `bayerMatrixTex` on it **every
frame with no null check**. It is listed in `UrpResourceLever.UnsafeContainers` and two tests fail
if a stripper for it is ever added.

**Precondition:** URP's own `Strip Unused Variants` must be on. With it off every URP asset-level
stripper early-returns, including these, and the lever would report `Applied` while doing nothing —
so it refuses instead, naming the setting.

**How it fails silently:** the container layout moves between URP releases — between 17.3 and 17.6
`m_RuntimeSettings` was emptied and the SSAO container renamed. The lever therefore does not claim its own outcome: it arms
the strippers, and a post-build callback asks them what they actually removed, downgrading the
outcome to `NothingToDo` and dropping the deny entries if the answer is nothing.

**How to verify it paid:** the `L3 removed …` line in the build log, and SRP Core's stripping dump,
which the size report copies in because batchmode wipes `Temp/`.

**Measured verdict on URP 17.6 (2026-09-18):** the lever still works — all three containers are
removed from the player. It still pays close to nothing on a 2D project, and now for a reason worth
knowing: the shaders those containers referenced largely **stay in the build anyway**, because they
have a second referrer. `HDRDebugView.shader`, `DebugReplacement.shader`, three `Shaders/XR/*`
shaders and two VRS shaders were all still present in a build where every container had been
removed. That is why L3 declares nothing for the guard to check: removing a container does not imply
the absence of what it referenced. Keep the lever — it is free, and on a 3D project the containers
are not nearly empty.

**Re-measured on 6000.6.2f1 (2026-09-23):** L3 alone, as a single-lever pair. With it, two
containers leave the player, not three: URP 17.6 already strips `UniversalRenderPipelineDebugShaders`
from a release build by itself, so L3's `removed 3` log line counted one container it did not need
to remove. The same 1528 packed sources ship either way, and the settings asset shrinks by 624 B.
wasm is byte-identical. That third stripper was deleted when the floor moved to 6000.6; a build
with the two remaining strippers has not been measured yet.

### L4 — shader variant stripping

**Removes:** every compiled variant of the configured shaders. By default the URP 2D light and
shadow set: `Hidden/Light2D` (229,376 B on URP 17.6 by itself), `Hidden/ShadowProjected2D`, and the
four `Hidden/Shadow2D*` shaders.

**Mechanism:** a plain `IPreprocessShaders` at `callbackOrder = -1000`, which clears the variant
list before URP's own stripper looks at it. It is deliberately **not** an `IShaderVariantStripper`:
Core's `ShaderPreprocessor.CanRemoveVariant` combines every registered stripper with `.All(...)`, so
a variant is dropped only when URP's own stripper votes to drop it too — and URP votes to keep the
2D light variants. A stripper registered that way removes nothing. Do not re-litigate this.

**⚠ Precondition, and it is the whole risk.** Clearing these variants is free on a project with no
`Light2D` and no `ShadowCaster2D`, and invisible damage on one that has them: the shader objects
stay, so nothing throws and nothing null-dereferences — **the lights simply stop rendering, with no
error**. The lever refuses to run until `Tools/WebSlim/Generate Precondition Tests` has written a
test into your project and you have set `shaderVariants.preconditionAcknowledged`.

`Sprite-Lit-Default` and `Mesh2D-Lit-Default` are **not** in the default set and must not be added:
they are the default sprite materials of the 2D renderer.

**How it fails silently:** a configured shader name that no longer exists is never compiled, so the
lever clears nothing and the list quietly rots. Each such entry is warned about by name.

**How to verify it paid:** the recorded cleared-variant count per shader, and the Shaders category
in the report between two builds. The guard cannot check a cleared variant list by asset presence.

### L5 — skybox and built-in lighting data

**Removes:** `Resources/unity_builtin_extra` — 538,829 B uncompressed on the reference project,
Textures 632.4 KB → 120.2 KB.

**Mechanism:** `IProcessSceneWithReport`, on the temporary build copy of each scene. Nothing on disk
is touched, so there is no revert step and nothing to keep in sync. It nulls `RenderSettings.skybox`,
switches ambient to `Flat`, clears the custom reflection, and — the line that matters —
nulls `Lightmapping.lightingDataAsset`. Nulling the skybox material alone removed 7,840 B; the
524,492 B `Default-Skybox-Cubemap` is held by the **LightingData** asset, not by the material.

**Precondition:** the lever reads the enabled build scenes as text (never opening them) and refuses,
naming the scene, when any of them has a camera that clears to the skybox, a reflection probe, real
baked lighting, or cannot be read at all.

**How it fails silently:** it does not — this is the one lever whose effect the guard checks
directly, by denying `unity_builtin_extra`.

**⚠ It empties the container, it does not remove it.** `Resources/unity_builtin_extra` was measured
at 538,829 B with the lever off and **6,476 B** with it on: an ordinary project also uses a handful
of built-in assets that live there. L5's claim to the guard is therefore a **byte budget** (65,536 B)
rather than absence — which still catches the 524,492 B cubemap coming back, and does not fail every
build for kilobytes the lever never claimed.

**How to verify it paid:** the guard's `0 violations` line, and `Resources/unity_builtin_extra` down
to a few kilobytes in the packed-asset table.

### L6 — font atlas rebuild (a tool, not a build lever)

**Removes:** atlas pixels. On the reference project, a 512² SDF subset atlas rebuilt at 256²@24pt is
−197 KB uncompressed and −54 KB on the wire.

**Mechanism:** `Tools/WebSlim/Rebuild Font Atlas`, or batchmode with
`WEBSLIM_FONT_ATLAS=256x256x24x2` (and optionally `WEBSLIM_FONT_PNG` for a dump). It rebuilds the
asset **in place**, keeping its path and GUID, because TMP Settings and your tests point at it.

It is a tool and never a build callback, because it rewrites a project asset. The result is
committed like any other content change.

**⚠ The step order is load-bearing.** The atlas size goes in *before* `ClearFontAssetData`, which
allocates the texture at the stored size; the point size goes in *after*, because the clear restores
`m_FaceInfo`. Getting it the other way round makes the packer and the texture disagree and
**segfaults the editor — exit 139, no exception, no log line**. `m_FaceInfo.m_PointSize` also cannot
be written through `SerializedObject`: it is back to its old value by the time `LoadFontFace` reads
it, and that version looks correct.

**How it fails silently:** twice over, and both were found the hard way. Sizing does not follow from
glyph count, and it does not follow from the requested size alone either — it depends on the face the
rebuild starts from. On the reference asset `64x64x24x2` loses 94 of 109 characters while
`256x256x20x2` loses none, although an earlier measurement of the same project at that second size
recorded 57 lost. A silently shrunk subset is invisible until someone types the missing character.
And writing the point size without the rest of the face info left `m_LineHeight` at 68.99 (60 pt
units) beside glyph metrics in 24 pt units: the atlas dump looked perfect, most labels were fine, and
one button caption sat below its box.

The tool checks both **before anything reaches disk**, and restores the asset when either check
fails — it does not write a damaged font and report it afterwards, which is what it did until that
was measured.

### L10 — 3D physics backend off (opt-in)

**Removes:** PhysX. Every player whose 3D physics backend is PhysX (Unity's default) links it and
starts a PhysX scene, even when nothing in the game has a collider. L10 sets
`Project Settings > Physics > GameObject SDK` to none (`m_CurrentBackendId` 0xDECAFBAD in
`DynamicsManager.asset`). The engine-code stripper then drops PhysX.

**Measured on 6000.6.2f1, reference 2D project:** −500,653 B for the build, −7.6 % (wasm
4,662,352 → 4,165,104 B, `framework.js` −4,186 B, `.data` within noise). All three demos played, and 2D physics, which is a
separate module, was unaffected.

**⚠ Opt-in, because it fails silently.** In a project that uses 3D physics, rigidbodies stop moving
and raycasts hit nothing, and the build still succeeds. Turn it on with `disable3dPhysics`. Even
then, the lever refuses when any `.unity` or `.prefab` under `Assets/` carries a 3D physics
component (Rigidbody, any 3D collider, CharacterController, joints, Cloth, ArticulationBody). The
scan covers every scene and not only the build scenes, so Addressables scenes are included.
**Script-only use is not visible to it**, for example `Physics.Raycast` against colliders that are
added at runtime.

**Mechanism:** a persisted project setting, like L1's player settings. The backend stays none after
the build, in the editor too. `StockWasmProfile.Apply` puts PhysX back for a zero-point build. If a
3D physics component appears after the backend was set to none, the lever logs an **error** naming
it. It does not switch the backend back itself, because that is the project's decision.

**How to verify it paid:** the wasm size, and the player's own log line
`[Physics::Module] Initialized fallback backend` with no `Selected backend ... PhysX` after it.

**The guard cannot check L10:** PhysX is engine code, not an asset.

### L11 — UI Toolkit out (opt-in)

**Removes:** the `UIElements` engine module and what only it needs (`HierarchyCore`, `InputForUI`,
`Properties` on 6000.6). Unity links it into every player, also one that draws with uGUI only,
because uGUI, Core RP, URP and the Input System each reach it.

**Mechanism, for the length of one build, nothing persisted:**

1. The `versionDefines` entries that name `com.unity.modules.uielements` are removed from the
   asmdefs of registry packages, so `PACKAGE_UITOOLKIT`, `ENABLE_UIELEMENTS_MODULE` and the like are
   not set and the code behind them is not compiled.
2. The Input System's `UIElements.PointerId` constants are replaced with their integer values. In
   1.20.1 there are seven uses in two files, and they are the only UI Toolkit use in its player code.
3. The module's inclusion is set to `ForceExclude` through the internal
   `UnityEditor.ModuleMetadata`. Any use that is left is then a **compiler error naming its file**,
   not a build that quietly keeps the module.
4. The roots for `UnityEngine.UIElementsModule` are removed from `TypesInScenes.xml` and
   `SerializedTypes.xml` before UnityLinker reads them. URP's global settings reference the
   `PanelSettings` of the runtime Rendering Debugger, and that asset alone roots the module.

Steps 1 and 2 **rewrite files under `Library/PackageCache`**. Each file is copied to
`Library/WebSlim/uitoolkit/` first and listed in `pending-restore.txt`. The restore runs when the
build ends, when the editor quits (a failed batchmode build), on the next editor load, and by hand
with `-executeMethod WebSlim.BuildLevers.Levers.UiToolkitLever.Restore`. If none of that helps,
delete `Library/PackageCache`; Unity fetches the packages again.

**⚠ Opt-in, because it fails silently.** A UI Toolkit panel in such a player draws nothing, and the
runtime Rendering Debugger is gone. Turn it on with `stripUiToolkit`. The lever refuses when
`Assets/` holds a `.uxml`, `.uss`, `.tss` or `PanelSettings` asset outside an `Editor` folder, and
when the editor does not expose the module setting. Embedded and local packages are not rewritten:
their UI Toolkit use shows as a compiler error, which is yours to guard.

**Measured on 6000.6.8f1, reference 2D project, every other lever on and the L2 pass in release
mode:** 6,076,441 → 5,280,484 B for the build, −795,957 B, −13.1 % (wasm 4,173,012 → 3,697,466 B,
`.data` 1,728,064 → 1,407,684 B), 36 → 32 engine modules. Played headless: the menu and all three
demos, pointer clicks, back to the menu. The L2 profile recorded with UI Toolkit in the player
replayed onto the player without it (wasm −36.7 %) and that build is the one that was played.
Step 4 removed nothing on this project: with the module excluded the root files did not name it.

**A build that fails puts the files back too.** Measured: a build forced to fail in `-batchmode`
logged `L11: restored 6 file(s), triggered by the editor quitting`, and all six files were
byte-identical to before, timestamps included.

**How to verify it paid:** remove `UIElements Module`, `HierarchyCore Module`, `InputForUI Module`
and `Properties Module` from `allowedEngineModules`. The module guard then fails any build they
return to.

**Not verified:** touch input; an Input System version other than 1.20.1; a project that has UI
Toolkit content of its own, beyond the refusal; an interactive (not batchmode) failed build.

The mechanism is the one of [`media.lightside.lean`](https://github.com/LightSideKittens/media.lightside.leanbuild)
(MIT). The Input System rewrite and the same-process restore are additions.

### L9 — Brotli window 24

**Removes:** transport bytes. Unity compresses the build with its bundled `brotli` at the encoder's
default window, 22 bits (4 MB). A stripped wasm is ~18 MB uncompressed, so a 4 MB window cannot see
repeats that are further apart than that. L9 decompresses every Brotli file in `Build/` and
recompresses it at window 24 (16 MB), the largest *standard* window. It keeps Unity's
`UnityWeb Compressed Content (brotli)` marker, which the loader uses to tell Brotli from gzip.

**Measured on 6000.6.2f1:** −110,541 B for the whole build (wasm 4,770,304 → 4,662,352 B, `.data`
1,737,298 → 1,734,709 B, `framework.js` not smaller and left alone). Offline, on the plain stripped
wasm, window 24 alone was worth −107,743 B.

**Mechanism:** a post-build callback, plus a second run at the end of L2's strip pass. The strip
pass rewrites the wasm with Unity's window. A file is replaced only if its recompressed form
decompresses back to the same bytes and is smaller. The player gets identical bytes; only the
encoding on the wire changes.

**⚠ Never go past 24.** Brotli's "large window" extension is not decodable by browsers. Window 24 is
decoded by every browser's native `Content-Encoding: br` and by Unity's JavaScript fallback decoder.
The reference project was verified through the fallback decoder (served without the header).

**Precondition:** Brotli compression. A gzip `.unityweb` has no marker and is skipped.

**How it fails silently:** it does not shrink anything and says so in the `L9:` line. A missing
`brotli` binary (Web module not installed) is a warning, and the build keeps Unity's compression.

**How to verify it paid:** the `L9: Brotli window 24: X to Y B` log line, and the file sizes.

Set `brotliWindow` to 22 to turn it off, or add `L9` to `disabledLeverIds`.

## Engine modules: report and guard

Every size report has an **Engine modules** section. It lists each module the player links, with the
reasons `BuildReport.strippingInfo.GetReasonsForIncluding` gives for it. A reason such as
`Required by UIElements Module` means removing that module removes this one too. On the reference 2D
project the section showed UI Toolkit held by four native classes (`PanelRenderer`, `UIRenderer`,
`UIAnimationBinder`, `UIAnimationClip`), and IMGUI, InputForUI, TextCoreTextEngine and part of
Physics held by UI Toolkit.

Set `allowedEngineModules` to the modules the project means to ship, and a build that links any
other module becomes a guard violation (same `guardSeverity` as the asset guard). The violation names
the module and its reasons. Removing a module saves little once stripping works. The value of the
list is enforcement: a stray `Rigidbody` or a package that brings UI Toolkit in fails the build on
the day it lands. An empty list checks nothing.

## The matched-pair method

Every number in this catalogue comes from the same project built twice on the same editor: once with
`WEBSLIM_LEVERS_OFF=1` and once without.

```
WEBSLIM_LEVERS_OFF=1 Unity.exe -quit -batchmode -projectPath <project> \
  -executeMethod <your build entry point> -logFile <log>
```

`WEBSLIM_LEVERS_OFF=1` skips every lever **and disables the guard**, because a zero-point build is
supposed to contain every denied asset.

A historical baseline from another editor version, or from an older state of the project, is **not**
a comparison point. The reference project's 6.3 baseline was 8,915,369 B and its 6.6 baseline is
8,588,702 B; attributing that 327 KB to a lever would have been wrong by a whole engine release.

## What is not here, and why

- **L7 — Rendering Debugger assets.** Redundant from Core 17.6, which deleted
  `Runtime/Debugging/Prefabs` and moved the Rendering Debugger to UI Toolkit; the assets it used to
  hide (`DebugUICanvas.prefab`, `PerfectDOSVGA437.ttf`, ~79 KB) no longer ship at all. The mechanism
  outlives the lever: rename a package's `Resources` folder to `Resources~` for the duration of the
  build — Unity skips anything ending in `~` — and rename it back afterwards.
- **A build-mode toggle.** The reference project removes its own tooling packages before a player
  build. That is host-specific plumbing, not a size lever.
- **`decompressionFallback` off.** It is worth **90,892 B of `loader.js`** (−58,161 B after Brotli)
  on 6000.6.2f1 and changes no other file, byte for byte. It only works when the host sends
  `Content-Encoding: br`; on a host that does not, such as GitHub Pages, the first load stops on a
  `SyntaxError` alert. The right value depends on the host, not the build, so a lever cannot choose
  it. The size report prints the current value.
- **Stripping the utility shaders** (`CoreBlit`, `CoreBlitColorAndDepth`, `CoreCopy`, `CopyDepth`,
  `FallbackError`, `Sampling`). Clearing every variant of all six, which gives a player that cannot
  draw, was worth **−10,596 B** on the wire on 6000.6.2f1 (−92,668 B uncompressed). `CoreBlit`'s
  25 passes carry almost one variant each, so only whole passes could go. `Blitter` is public API,
  and a wrong pass renders nothing, with no error. A safe subset is at the noise floor and would need
  a per-project allowlist, so there is no lever.

## The L4 precondition test

L4 is the one lever that can damage what it does not remove: it clears the variant lists of the URP
2D light and shadow shaders, which is free while the project has no `Light2D` and no
`ShadowCaster2D`, and invisible damage the moment it has one — the shader objects stay, nothing
throws, the lights simply stop rendering. So L4 refuses to run until the host project holds a test
that fails the day someone adds a light.

`Tools/WebSlim/Generate Precondition Tests` writes that test. **Point
`shaderVariants.preconditionTestPath` at the folder your own EditMode tests live in**, not at the
default, unless that default happens to be it.

The path has to land in an EditMode test assembly, and both the generator and the lever now check
that rather than checking that a file exists. A file in a folder no `.asmdef` governs compiles into
a predefined assembly, which the Test Runner never collects: it looks like a guard, it is not one,
and until 0.3.0 L4 accepted it. The refusal names the assembly it found and why it was rejected.

After generating, run your EditMode tests once and confirm `WebSlimPreconditionTests` is in the run.
The run is the guard; the file is only where it lives.

## Known gaps

- **L1, L2 and L3 declare nothing the guard can check.** Code generation and submodule removal are
  invisible in `packedAssets`; and L3 removes containers whose assets can still reach the player
  through a second referrer, so their absence is not implied. All three record numeric effects into
  the run record instead, and all three warn that they are unguarded.
- **`sourceAssetPath` is empty for generated content**, so a lever targeting generated output cannot
  be guarded by asset presence at all. L4 is in this category and is checked by variant count.
- **L2's cross-version check reads the editor version out of the profile's filename.** A profile
  named anything other than `submodule_report-<version>.json` is not checked — the tool exposes no
  list of the submodules it knows about, which would be the stronger check. The lever warns when it
  is handed such a file.
- **Only half an analyser.** "Why is this engine module in my build" is answered since 0.6.0: the
  size report lists every module with the reasons the build gives for it, and `allowedEngineModules`
  turns that list into a guard. "What holds this asset" and "which packages ship a `Resources`
  folder" are still answered by hand.
- **Only the 2D renderer is verified.** `UniversalRendererData.postProcessData`, the 3D path's
  largest asset lever, is not exercised by the reference project.
