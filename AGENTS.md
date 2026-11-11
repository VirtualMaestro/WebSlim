# AGENTS.md — WebSlim Build Levers

Operating surface for an AI agent working in a project that has this package installed.
**No numbers live here on purpose.** What each lever is worth, how it fails silently, and why it
exists are in `README.md`; duplicating them here would let the two copies drift.

## The two rules that break measurements

1. **Judge a build by `Build succeeded` in the log, never by the exit code.** A failed build leaves
   the *previous* build's output on disk, and its size reads exactly like a result. `StripFromReport`
   in particular logs an error, returns `false`, and batchmode still exits 0.
2. **A size claim is a matched pair on one editor version**: the same project built twice, once with
   `WEBSLIM_LEVERS_OFF=1` and once without, on the same tree on the same day. A total from another
   editor or another project state is not a comparison point. See `README.md` → "The matched-pair
   method".

## Settings

`Assets/Settings/WebSlimSettings.asset` in the host project decides which levers run. Create it with
`Tools/WebSlim/Create Settings Asset`. Without the asset nothing runs.

## Environment variables

Read at build time, so they work in batchmode.

| Variable | Effect |
|---|---|
| `WEBSLIM_LEVERS_OFF=1` | Skips every lever **and disables the guard** — this is the zero point of a matched pair |
| `WEBSLIM_STRIP_MODE=release` | L2 sets `MissingSubmoduleErrorHandling = Ignore`. Anything else, including unset, keeps the `LogError` default |
| `WEBSLIM_PROFILE_REPORT=<path>` | Which recorded submodule profile L2 replays. Profiles are per editor version; replaying the wrong one strips the wrong things and says nothing about it |
| `WEBSLIM_FONT_ATLAS=<W>x<H>x<pad>x<mode>` | L6 font atlas rebuild, e.g. `256x256x24x2` |
| `WEBSLIM_FONT_PNG=<path>` | Optional atlas dump alongside `WEBSLIM_FONT_ATLAS` |

`WEBSLIM_QUIET` is **not** an environment variable — it is a compile define that turns the verbose
logging half off. Verbose is the default by policy: a lever that fails silently is the normal
failure mode here, so the build log is the product.

## Entry points

All are `public static void`, callable via `-executeMethod`.

| Method | Purpose |
|---|---|
| `WebSlim.BuildLevers.Core.WebSlimSettings.CreateSettingsAsset` | First-run setup |
| `WebSlim.BuildLevers.Levers.StockWasmProfile.Apply` | Restores stock wasm player settings. **Run before a zero-point build** — skipping L1 does not undo the release profile it wrote on the previous build |
| `WebSlim.BuildLevers.WebStripping.SubmoduleStrippingTool.BuildForStripping` | L2 step 1: a build the strip pass can work on |
| `WebSlim.BuildLevers.WebStripping.SubmoduleStrippingTool.StripFromReport` | L2 step 2: replays the profile onto that build's wasm |
| `WebSlim.BuildLevers.WebStripping.SubmoduleStrippingTool.BuildAndInstrument` | Records a new profile by playing the game |
| `WebSlim.BuildLevers.Tools.PreconditionTestGenerator.Generate` | Writes L4's precondition test into the host project. L4 refuses to run until it exists |
| `WebSlim.BuildLevers.TextMeshPro.FontAtlasRebuilder.Rebuild` | L6, a tool rather than a build lever |
| `WebSlim.BuildLevers.Guard.LeverGuard.ExplainLastRun` | Why the guard passed or failed |
| `WebSlim.BuildLevers.Levers.UiToolkitLever.Restore` | Puts back the package files L11 rewrote, if a build left them rewritten |

## Assemblies and gating

`WebSlim.BuildLevers.Editor` is the core and **references nothing** beyond
`UnityEditor.Build.Reporting`, so it installs into a project with no URP, no Web Stripping Tool and
no TextMeshPro. The rest light up through `versionDefines`:

| Assembly | Define | Present when |
|---|---|---|
| `WebSlim.BuildLevers.Editor.Urp` | `WEBSLIM_URP` | `com.unity.render-pipelines.universal` |
| `WebSlim.BuildLevers.Editor.WebStripping` | `WEBSLIM_STRIPPING_TOOL` | `com.unity.web.stripping-tool` |
| `WebSlim.BuildLevers.Editor.TextMeshPro` | `WEBSLIM_TMP` | `com.unity.ugui` |

If a lever appears to do nothing, check its assembly is compiled at all before debugging the lever.

Not every lever is a pre-build callback. L9 (Brotli window 24) runs after the build, and again at
the end of L2's strip pass. L10 (3D physics backend off) is opt-in through `disable3dPhysics`, and it
persists a project setting, as L1 does. L11 (UI Toolkit out) is opt-in through `stripUiToolkit` and
persists nothing: it rewrites package files for the length of the build and restores them.

## The guard

The guard fails the build when an asset a lever reported removing is still in the player. That is
the package's point: a lever that quietly stops paying after an engine upgrade is indistinguishable
from a lever the engine made redundant, and both read as a zero delta. `WEBSLIM_LEVERS_OFF=1`
disables it, because a zero-point build is *supposed* to contain every denied asset.

A second guard, `EngineModuleGuard`, compares the engine modules the build links with
`allowedEngineModules`, when that list is not empty. Every size report lists the modules and the
reasons the build gives for each one.

## Do not

- Do not report a size without naming the editor version it was measured on.
- Do not compare submodule **counts** across editor versions — the taxonomy changes; only wasm bytes
  compare.
- Do not edit anything under `Library/PackageCache` — it is non-deterministic and lost on resolve.
  **One exception, L11**, which cannot work any other way: it rewrites package asmdefs and two
  Input System sources for the length of a build. The conditions are the rule: a copy on disk
  and a `pending-restore.txt` line before each write, and a restore in the same process. Do not
  add a restore trigger that an Asset Import Worker can reach — a worker loads the editor domain
  in the middle of a build, and it put the files back before the player compiled.
