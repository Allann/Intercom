# Progress

## Files modified
- `Directory.Packages.props`
- `src/Intercom.App/Intercom.App.csproj`
- `src/Intercom.Core/Intercom.Core.csproj`
- `tests/Intercom.App.Tests/Intercom.App.Tests.csproj`
- `tests/Intercom.ArchitectureTests/Intercom.ArchitectureTests.csproj`

## Validation
- Restored all 10 project files successfully after removing the remaining project-level package version from `coverlet.collector`.
- Built all 10 project files successfully before changing target frameworks; no build errors.
- Existing `VersionOverride` values preserve the test SDK, xUnit, and xUnit runner versions that differed between test projects.
- Central versions retain SixLabors.ImageSharp 3.2.0.
