# Working on Game Routines

Game Routines is a Playnite Desktop extension for per-game routines, checklists and reminders. Keep the core experience usable with the stock Default theme.

## Architecture and compatibility

- `source/GameRoutines.cs` coordinates Playnite events, windows, the scheduler, persistence and tag updates. Keep calculations and state rules in `source/Services/` so they can be tested without Playnite.
- `source/Settings/` owns the saved models, legacy migrations and settings editor. Check both the settings page and standalone editors in `Views/` and `ViewModels/` when changing a field. Settings use a clone for Cancel. Manage Checklist commits schedule edits as they happen.
- Preserve saved IDs, ordering, enum numbers, completion flags, local timestamps and user preferences. Give additive fields compatible defaults. Test existing saves and both legacy migration paths. A schema change needs explicit loading and migration logic.
- Schedules use local wall time. Process the latest due occurrence once, including after startup. When a schedule changes, establish a baseline so past occurrences do not fire immediately. Keep game-level Custom Reminders independent of checklist resets. Preserve pending notifications and their IDs across restarts.
- Respect checklist-driven completion, participation in overall status and optional automatic management of the `Tasks Available!` tag. See [README.md](README.md) for user-visible rules.
- Preserve the optional control contracts in [THEME_INTEGRATION.md](THEME_INTEGRATION.md). Keep theme-specific files under `Integrations/` out of the extension package.

## Build and verify

Use Windows, .NET Framework 4.6.2 and the pinned PlayniteSDK 6.16.0 package. The installer declares API 6.6.0. Both projects use explicit project items and `packages.config`. From the repository root in Developer PowerShell with MSBuild and VSTest on PATH, run each step and check its result.

```powershell
msbuild GameRoutines.sln -t:Restore -p:RestorePackagesConfig=true
msbuild GameRoutines.sln -t:Rebuild -p:Configuration=Release '-p:Platform=Any CPU'
vstest.console.exe tests/GameRoutines.Tests/bin/Release/GameRoutines.Tests.dll
git --no-pager diff --check
git --no-pager diff --cached --check
```

Add deterministic MSTest cases in `tests/GameRoutines.Tests/` using fixed dates and synthetic data. The test serializer is a substitute for Playnite's serializer. Verify UI, real save and restart behavior, notifications and upgrades in an isolated Playnite profile before release. Never use a live library as test data.

Run the validation scripts in PowerShell 7 from a clean checkout after building. Set `TOOLBOX_PATH` to the verified Toolbox executable. [CI](.github/workflows/ci.yml) specifies the archive, checksum and PR checks.

```powershell
./scripts/ci/Test-Repository.ps1 -RepositoryRoot $PWD
$package = ./scripts/ci/New-ValidationPackage.ps1 -RepositoryRoot $PWD -ToolboxPath $env:TOOLBOX_PATH | Select-Object -Last 1
./scripts/ci/Test-ValidationPackage.ps1 -RepositoryRoot $PWD -PackagePath $package
```

## Changes and releases

- Keep diffs focused, follow existing formatting and update user documentation when behavior changes. Review staged files for private paths, secrets, generated files and unrelated edits.
- Package only the manifest, extension DLL, icon and English localization dictionary. Keep inventory, binary privacy and integrity checks intact.
- Keep release preparation separate from feature work. Preserve the add-on ID and installer history. Coordinate `source/extension.yaml`, both assembly versions, `installer.yaml` and `CHANGELOG.md` for a release. Verify public package URLs once assets are available. Validation packages are for testing only. Merging, tagging and publishing require maintainer approval.
- Use the exact extension version (for example, `1.2.3`) for new Git tags, release titles and the tag segment of installer URLs. Preserve the original tags and download URLs for `v0.9.0`, `v1.0.0` and `v1.1.0`.
