# .NET Version Upgrade

## Pre-Initialization
- Target framework: `net11.0`
- Scope: folder `M:\Intercom`
- Assessment mode: `folder`
- Workflow mode: automatic

## Source Control
- Source branch: `main`
- Working branch: `main`
- Create branch: No
- Commit strategy: Single Commit at End
- Starting commit: `7c2bcd4bb2f89ed8ac75eee9915ae627a488278d`
- Preserve pre-existing changes in `global.json`, `src/Intercom.Core/Intercom.Core.csproj`, and `tests/Intercom.ArchitectureTests/Intercom.ArchitectureTests.csproj`. Do not include unrelated pre-existing changes in the upgrade commit.

## Upgrade Options

### Strategy
- Upgrade Strategy: All-At-Once

### Project Structure
- Package Management: Central Package Management (CPM)

### Compatibility
- Unsupported API Handling: Fix Inline

### Reliability
- Test Coverage: Skip

## Test Baseline
- Status: skipped
- Reason: The `test-engineer` agent was not available after the user refreshed VS Code.

## Strategy
**Selected**: All-At-Once
**Rationale**: The assessment found 10 SDK-style projects on .NET 9 or .NET 10 and a clear dependency structure.

### Execution Constraints
- Upgrade all project target frameworks and dependent code together; do not phase by dependency tier.
- Verify SDK selection before editing target frameworks; preserve existing `global.json` settings except for the required SDK version.
- Validate the Central Package Management conversion before applying framework-specific package changes.
- Restore and build all projects after the atomic upgrade, then run the existing test projects.
- Keep behavioral API notices advisory unless runtime behavior or test evidence requires a correction.
