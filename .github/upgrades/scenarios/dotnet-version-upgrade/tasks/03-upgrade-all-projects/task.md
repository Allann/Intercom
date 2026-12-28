# Upgrade all projects to .NET 11

## Objective

Retarget every assessed project to .NET 11 and resolve required package and compile-time compatibility changes in one atomic upgrade.

## Scope

- `src/Intercom.App`
- `src/Intercom.App.Runtime`
- `src/Intercom.Core`
- `tests/Intercom.App.Tests`
- `tests/Intercom.ArchitectureTests`
- `tests/Intercom.Discovery.Integration`
- `tools/Intercom.AudioMeasurement`
- `prototypes/14-lan-resilience`
- `prototypes/15-audio-jitter-buffer`
- `prototypes/16-push-to-talk-input`

## Steps

1. Update all target frameworks together, preserving Windows platform identifiers and minimum platform versions.
2. Update the incompatible Microsoft.WindowsAppSDK package and the recommended .NET 11 System.Security.Cryptography.ProtectedData package version. Resolve other package requirements only when restore or compilation requires them.
3. Fix source-incompatible APIs required for compilation. Review behavioral-change notices as risks and change behavior only when code or test evidence shows it is required.
4. Restore all project files.
5. Build all projects and correct compile errors.
6. Run existing automated test projects. Test baseline generation was skipped because `test-engineer` was unavailable.

## Assessment findings and dispositions

- All 10 assessed projects require a target-framework update. The three prototypes on .NET 9 and the seven production, test, and tool projects on .NET 10 now target .NET 11.
- `Intercom.App` has 19 source-incompatible API findings, mainly Windows Runtime and Windows UI types. It builds successfully with the upgraded Windows App SDK and Windows SDK Build Tools.
- `Intercom.Core` has 30 source-incompatible API findings, including ProtectedData calls. The recommended ProtectedData 11.0.1 package is in use, and the project builds.
- `Intercom.App.Tests` has two source-incompatible `Path.Combine` findings; the test project builds and its tests pass.
- The assessment recommends `Microsoft.WindowsAppSDK` 2.7.2 and `System.Security.Cryptography.ProtectedData` 11.0.1. Restore also identified that Windows App SDK 2.7.2 requires Windows SDK Build Tools 10.0.26100.4654 or later; that minimum compatible version is centrally pinned.
- The assessment marks xUnit deprecated but optional. The existing xUnit package versions remain unchanged; a major test-framework migration is outside this framework upgrade.

## Behavioral API review

- **Windows Runtime generated code** — The assessment's 82 `Api.0003` findings for `Intercom.App` point to generated WinRT source under the previous `obj/Debug/net10.0...` output. The target project builds successfully after regeneration for .NET 11. No behavior change in authored application code was established from these findings. Reference: [assessment breaking-change guidance](https://go.microsoft.com/fwlink/?linkid=2262679).
- **Serialization, URI parsing, streams, and TLS** — The assessment reports 24 `Api.0003` findings in `Intercom.Core`, including `JsonSerializer`, `Uri`, `MemoryStream`, and `SslStream`. The existing automated test suite passed, but this does not establish runtime behavior for every persisted payload or network path. The five live-loopback TLS pairing tests are explicitly skipped because they require an interactive supported-Windows host. Do not treat those scenarios as verified; run live pairing/TLS and stored-JSON compatibility checks on a supported Windows host.
- **Test-only notices** — The assessment's behavioral notices in `Intercom.App.Tests` apply to test code. The test project compiled and its runnable tests passed.

## Done when

All 10 projects target .NET 11 with compatible platform settings; restore succeeds; all projects build without errors; existing automated tests pass; and no unresolved dependency conflicts remain.
