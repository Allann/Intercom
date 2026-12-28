# Progress

## Files modified
- `global.json` — changed the selected SDK from 10.0.400 to the installed .NET 11 SDK 11.0.101; preserved `rollForward` and `allowPrerelease`.

## Validation
- `dotnet --version` from the repository root: 11.0.101.
- `dotnet --list-sdks`: .NET 11.0.101 is installed.

## Issues resolved
- The prior global SDK selection resolved to .NET 10.0.405, which did not match the selected .NET 11 target.
