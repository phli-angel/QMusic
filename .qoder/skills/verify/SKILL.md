---
name: verify
description: Run the repository's only quality gate — a zero-warning Release build. Use before reporting any change as done.
---

QMusic has no tests; the zero-warning build is the entire verification gate.

1. Check the SDK: `command -v dotnet`. If missing, report "verification not possible: no .NET SDK on this machine" and stop. Never claim a build passed without running it.
2. Build: `dotnet build QMusic.sln -c Release` (on Linux/non-Windows add `-p:EnableWindowsTargeting=true`). The first run may restore NuGet packages.
3. Any warning fails the gate. Fix warnings introduced by the change; report pre-existing ones you did not touch.
4. Do not run the app outside Windows — WPF targets `net10.0-windows`.

Report: pass/fail, warning count, and any remaining warnings with file and line.
