# .NET 11 Upgrade Plan

## Upgrade Options

| Option | Selected | Why |
|--------|----------|-----|
| Upgrade Strategy | All-At-Once | The assessment covers 10 modern SDK-style projects with a clear dependency graph. |
| Package Management | Central Package Management (CPM) | The projects use per-project package versions and have package-version differences. |
| Unsupported API Handling | Fix Inline | The assessment found 51 source-incompatible API instances. |
| Test Coverage | Skip | The `test-engineer` agent was unavailable, so generated baseline tests were skipped. |

### Selected Strategy
**All-At-Once** — All projects are upgraded simultaneously in a single operation.
**Rationale**: 10 projects, all on .NET 9 or .NET 10, with a clear dependency structure and no .NET Framework projects.

## Projects

All projects are included in one atomic upgrade:

- **Application and libraries**: `src/Intercom.App`, `src/Intercom.App.Runtime`, `src/Intercom.Core`
- **Tests**: `tests/Intercom.App.Tests`, `tests/Intercom.ArchitectureTests`, `tests/Intercom.Discovery.Integration`
- **Tools and prototypes**: `tools/Intercom.AudioMeasurement`, `prototypes/14-lan-resilience`, `prototypes/15-audio-jitter-buffer`, `prototypes/16-push-to-talk-input`

### 01-prerequisites: Verify the .NET 11 toolchain

Confirm that the installed SDK can build .NET 11 projects and that the repository's `global.json` selects a compatible SDK. Keep the user's existing `global.json` changes, including its roll-forward policy, and change only what is needed to select the installed .NET 11 SDK.

**Done when**: `dotnet --version` from the repository selects a compatible SDK, and all project files in the assessment are included in the upgrade scope.

### 02-central-package-management: Centralize package versions

Add Central Package Management for the 10 SDK-style projects. Move direct package versions into `Directory.Packages.props` and remove version attributes from project package references. Preserve current package versions unless the .NET 11 assessment identifies an incompatibility or recommends a version change. In particular, retain the existing SixLabors.ImageSharp 3.2.0 update.

**Done when**: All scoped project package references restore through the central version file, with no unintended version changes or package downgrade warnings.

### 03-upgrade-all-projects: Upgrade all projects to .NET 11

Retarget all 10 assessed projects to .NET 11 together. Preserve Windows platform targeting and minimum platform requirements, and align project-reference target compatibility. Update `Microsoft.WindowsAppSDK` to the assessment's compatible version, `System.Security.Cryptography.ProtectedData` to the recommended .NET 11 version, and resolve any package conflicts found during restore. Address source-incompatible APIs required for compilation. Review behavioral-change notices as risks; change behavior only where testing or code evidence shows the new behavior is incorrect. No generated test baseline is available, so run the existing test suites after the build.

**Done when**: All 10 projects target .NET 11 with compatible platform settings; restore succeeds; all projects build without errors; existing automated tests pass; and no unresolved dependency conflicts remain. Record deferred Central Package Management recommendations only if any scoped project cannot use CPM.

## Strategy
**Selected**: All-At-Once
**Rationale**: The assessment found 10 SDK-style projects on .NET 9 or .NET 10 and a clear dependency structure.

### Execution Constraints
- Upgrade all project target frameworks and dependent code together; do not phase by dependency tier.
- Verify SDK selection before editing target frameworks; preserve existing `global.json` settings except for the required SDK version.
- Validate the Central Package Management conversion before applying framework-specific package changes.
- Restore and build all projects after the atomic upgrade, then run the existing test projects.
- Keep behavioral API notices advisory unless runtime behavior or test evidence requires a correction.
