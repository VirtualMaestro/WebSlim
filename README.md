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
"com.virtualmaestro.webslim": "https://github.com/VirtualMaestro/WebSlim.git#v0.5.0"
```

Pin a tag. A bare URL tracks the default branch and re-resolves to whatever is on it, which is the
same silent drift this package exists to catch.

Then run `Tools/WebSlim/Create Settings Asset` and enable what applies. Without the asset the
package still runs, on in-memory defaults: every lever enabled, no extra deny patterns, and a guard
that fails the build.

### Requirements

Unity 6 (`6000.3` or newer) and a Web build target. Verified on **6000.3.24f1 / URP 17.3**,
**6000.6.1f1 / URP 17.6** and **6000.6.2f1 / URP 17.6**.

The core Editor assembly (`WebSlim.BuildLevers.Editor`) **references nothing** and runs on
`UnityEditor.Build.Reporting` alone, so it installs into a project that has no URP, no Web Stripping
Tool and no TextMeshPro. A test pins that. Three optional assemblies light up when their dependency
is present, resolved through `versionDefines`:

| Assembly | Needs | Adds |
|---|---|---|
| `…Editor.Urp` | `com.unity.render-pipelines.universal` ≥ 17.0 | L3, L4 |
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
> project, re-measured on **6000.6.2f1** with correct preservation, is **8,776,164 B → 6,727,179 B,
> −23.3 %** for all levers together. The individual levers were not re-measured on that editor.

| Lever | Measured worth (6000.6.1f1) | Verified by |
|---|---|---|
| L1 wasm release profile | part of −871,100 B (L1 + L3–L5) | wasm size |
| L2 submodule stripping | wasm −1,158,688 B (−19.8 %) | wasm size |
| L3 URP resource containers | ≈0 on a 2D project (−624 B on 6000.6.2f1); strips the XR and VRS containers, while URP 17.6 strips the debug-shader one itself | the strippers' own record, Core's stripping dump |
| L4 shader variants | Shaders 439.1 → 175.0 KB | report category |
| L5 skybox / lighting data | `unity_builtin_extra` 538,829 to 6,476 B | guard + report |
| L6 font atlas | −197 KB uncompressed, −54 KB on the wire | report category |

### L1 — wasm release profile

**Removes:** exception-handling code, debug symbols, unoptimised code size, per-type copies of
generic code, and managed code nothing statically reaches. `exceptionSupport = None`,
`debugSymbolMode = Off`, `codeOptimization = DiskSizeLTO`, IL2CPP code generation `OptimizeSize`,
managed stripping `High`, and optionally `wasm2023`.

**Not yet measured:** the IL2CPP code generation and managed stripping settings were added in
0.5.0, after the −871,100 B above was measured. Their worth needs its own matched pair, with
`StockWasmProfile.Apply` run before the zero-point half — it now resets both.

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

**How to verify it paid:** the recorded wasm delta in the log and in the run record.

### L3 — URP resource containers

**Removes:** `UniversalRenderPipelineRuntimeXRResources`, `UniversalRenderPipelineDebugShaders`,
and — only when WebGPU is not a target graphics API — `VrsRenderPipelineRuntimeResources`, together
with everything they reference.

**Mechanism:** `IRenderPipelineGraphicsSettingsStripper<T>`, the sanctioned Core hook. Consumers of
all three null-check (`TryGet`), which is why these three and no others.

**⚠ Never strip `UniversalRenderPipelineRuntimeTextures`.**
`UniversalRenderPipeline.SetupPerFrameShaderConstants` dereferences `bayerMatrixTex` on it **every
frame with no null check**. It is listed in `UrpResourceLever.UnsafeContainers` and two tests fail
if a stripper for it is ever added.

**Precondition:** URP's own `Strip Unused Variants` must be on. With it off every URP asset-level
stripper early-returns, including these, and the lever would report `Applied` while doing nothing —
so it refuses instead, naming the setting.

**How it fails silently:** the container layout moved between URP 17.3 and 17.6 (`m_RuntimeSettings`
emptied, the SSAO container renamed). The lever therefore does not claim its own outcome: it arms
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
from a release build by itself, so L3's `removed 3` log line counts one container it did not need
to remove. The same 1528 packed sources ship either way, and the settings asset shrinks by 624 B.
wasm is byte-identical.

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
  is worth knowing on 6.3 and 6.5: rename a package's `Resources` folder to `Resources~` for the
  duration of the build — Unity skips anything ending in `~` — and rename it back afterwards. Keep
  the sibling folders; `Prefabs/Scripts` holds types the pipeline itself uses.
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
- **There is no analyser.** "What holds this asset" and "which packages ship a `Resources` folder"
  are the two questions that found most of this catalogue, and both were answered by hand.
- **Only the 2D renderer is verified.** `UniversalRendererData.postProcessData`, the 3D path's
  largest asset lever, is not exercised by the reference project.
