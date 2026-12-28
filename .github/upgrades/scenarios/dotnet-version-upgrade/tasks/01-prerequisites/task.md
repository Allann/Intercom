# Verify the .NET 11 toolchain

## Objective

Confirm the .NET 11 SDK is installed and configure repository SDK selection without losing the user's existing `global.json` settings.

## Scope

- Repository `global.json`
- All 10 projects listed in the .NET upgrade assessment

## Steps

1. Check the installed SDK versions and the SDK selected from the repository root.
2. Confirm that the selected SDK supports `net11.0`.
3. If needed, change only the SDK version in `global.json`; retain the existing roll-forward and prerelease settings.
4. Confirm that all assessed projects remain in scope.

## Done when

`dotnet --version` from the repository selects an installed SDK that supports .NET 11, and the existing `global.json` settings are preserved.
