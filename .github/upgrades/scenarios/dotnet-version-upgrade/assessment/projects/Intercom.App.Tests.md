# tests\Intercom.App.Tests\Intercom.App.Tests.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows
- **Proposed Target Framework:** net11.0--windows
- **SDK-style**: True
- **Project Kind:** DotNetCoreApp
- **Dependencies**: 2
- **Dependants**: 0
- **Number of Files**: 87
- **Number of Files with Incidents**: 6
- **Lines of Code**: 12033
- **Estimated LOC to modify**: 10+ (at least 0.1% of the project)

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
    subgraph current["Intercom.App.Tests.csproj"]
        MAIN["<b>📦&nbsp;Intercom.App.Tests.csproj</b><br/><small>net10.0-windows</small>"]
        click MAIN "../projects/Intercom.App.Tests.md"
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
| 🟡 Source Incompatible | 2 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 8 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 15755 |  |
| ***Total APIs Analyzed*** | ***15765*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| xunit | 2.9.2 | — | 🔵 Optional | NuGet package is deprecated |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

