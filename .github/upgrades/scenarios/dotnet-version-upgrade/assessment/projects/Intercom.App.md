# src\Intercom.App\Intercom.App.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows10.0.19041.0
- **Proposed Target Framework:** net11.0-windows10.0.22000.0
- **SDK-style**: True
- **Project Kind:** WinForms
- **Dependencies**: 2
- **Dependants**: 0
- **Number of Files**: 35
- **Number of Files with Incidents**: 13
- **Lines of Code**: 8888
- **Estimated LOC to modify**: 101+ (at least 1.1% of the project)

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
    subgraph current["Intercom.App.csproj"]
        MAIN["<b>📦&nbsp;Intercom.App.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        click MAIN "../projects/Intercom.App.md"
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
| 🟡 Source Incompatible | 19 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 82 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 13261 |  |
| ***Total APIs Analyzed*** | ***13362*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| Microsoft.WindowsAppSDK | 1.6.250108002 | 2.7.2 | 🔴 Mandatory | NuGet package is incompatible |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

