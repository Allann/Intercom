# Centralize package versions

## Objective

Move direct NuGet package versions for the assessed projects to Central Package Management.

## Scope

All 10 SDK-style projects in the assessment, their direct `PackageReference` entries, and a new `Directory.Packages.props`.

## Steps

1. Inventory direct package references and versions across the assessed projects.
2. Add central package versions and remove per-project `Version` attributes.
3. Preserve current package versions, including SixLabors.ImageSharp 3.2.0, until the .NET 11 upgrade task addresses compatibility changes.
4. Restore the projects and check for package conflicts or downgrades.

## Done when

All assessed projects restore using centralized package versions, with no unintended version changes or package downgrade warnings.
