# Progress

## Files modified
- `Directory.Packages.props`
- `prototypes/14-lan-resilience/lan-resilience.csproj`
- `prototypes/15-audio-jitter-buffer/jitter-buffer.csproj`
- `prototypes/16-push-to-talk-input/push-to-talk.csproj`
- `src/Intercom.App/Intercom.App.csproj`
- `src/Intercom.App.Runtime/Intercom.App.Runtime.csproj`
- `src/Intercom.Core/Intercom.Core.csproj`
- `tests/Intercom.App.Tests/Intercom.App.Tests.csproj`
- `tests/Intercom.ArchitectureTests/Intercom.ArchitectureTests.csproj`
- `tests/Intercom.Discovery.Integration/Intercom.Discovery.Integration.csproj`
- `tools/Intercom.AudioMeasurement/Intercom.AudioMeasurement.csproj`

## Validation
- `dotnet restore` succeeded for all 10 projects after aligning Windows SDK Build Tools to 10.0.26100.4654, required by Microsoft.WindowsAppSDK 2.7.2.
- `dotnet build --no-restore` succeeded for all 10 projects with 0 errors. The Windows app reports three CsWinRT1032 warnings in generated WinRT source paths.
- `dotnet test --no-build --no-restore` passed for `Intercom.App.Tests`: 757 passed, 5 skipped, 0 failed.
- `Intercom.ArchitectureTests` passed: 3 passed, 0 failed.
- `Intercom.Discovery.Integration` returned successfully from `dotnet test` but has no test SDK/test target in its project file.
- Five live-loopback TLS pairing tests are explicitly skipped because they require an interactive supported-Windows host.

## Issues resolved
- Updated incompatible Microsoft.WindowsAppSDK from 1.6.250108002 to 2.7.2.
- Updated System.Security.Cryptography.ProtectedData from 9.0.0 to 11.0.1.
- Updated Microsoft.Windows.SDK.BuildTools from 10.0.26100.1742 to the minimum version required by Windows App SDK 2.7.2, 10.0.26100.4654.
- The SDK originally selected from `global.json` was .NET 10.0.405. Updated its version to the installed .NET 11.0.101 SDK and preserved the existing roll-forward and prerelease settings.
