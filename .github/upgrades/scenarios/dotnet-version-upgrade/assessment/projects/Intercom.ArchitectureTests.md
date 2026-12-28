# tests\Intercom.ArchitectureTests\Intercom.ArchitectureTests.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows10.0.19041.0
- **Proposed Target Framework:** net11.0--windows10.0.19041.0
- **SDK-style**: True
- **Project Kind:** DotNetCoreApp
- **Dependencies**: 2
- **Dependants**: 0
- **Number of Files**: 3
- **Number of Files with Incidents**: 1
- **Lines of Code**: 45
- **Estimated LOC to modify**: 0+ (at least 0.0% of the project)

## Related Projects

**Depends on (2)** — projects this one references:

- [M:\Intercom\src\Intercom.App.Runtime\Intercom.App.Runtime.csproj](../projects/Intercom.App.Runtime.md)
- [M:\Intercom\src\Intercom.Core\Intercom.Core.csproj](../projects/Intercom.Core.md)

## Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["Intercom.ArchitectureTests.csproj"]
        MAIN["<b>📦&nbsp;Intercom.ArchitectureTests.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        click MAIN "../projects/Intercom.ArchitectureTests.md"
    end
    subgraph downstream["Dependencies (2)"]
        P6["<b>📦&nbsp;Intercom.Core.csproj</b><br/><small>net10.0-windows</small>"]
        P5["<b>📦&nbsp;Intercom.App.Runtime.csproj</b><br/><small>net10.0-windows</small>"]
        click P6 "../projects/Intercom.Core.md"
        click P5 "../projects/Intercom.App.Runtime.md"
    end
    MAIN --> P6
    MAIN --> P5

```

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 66 |  |
| ***Total APIs Analyzed*** | ***66*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| xunit | 2.9.3 | — | 🔵 Optional | NuGet package is deprecated |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

