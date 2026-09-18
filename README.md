# WebSlim Build Levers

A drop-in Unity 6 Editor package that applies measured Web build-size levers during a build, writes
a before/after size report, and fails the build when a lever stops paying — because a lever failing
silently is the normal failure mode, not the exceptional one. The core assembly references nothing
and runs on `UnityEditor.Build.Reporting` alone; URP support, Web Stripping Tool support and Build
Report Tool support each live in their own optional assembly and are skipped when absent.

The catalogue of levers, with the measured number and the editor version each was measured on,
arrives with the package's documentation.
