# tests\Intercom.Discovery.Integration\Intercom.Discovery.Integration.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows
- **Proposed Target Framework:** net11.0--windows
- **SDK-style**: True
- **Project Kind:** DotNetCoreApp
- **Dependencies**: 1
- **Dependants**: 0
- **Number of Files**: 1
- **Number of Files with Incidents**: 1
- **Lines of Code**: 118
- **Estimated LOC to modify**: 0+ (at least 0.0% of the project)

## Related Projects

**Depends on (1)** — projects this one references:

- [M:\Intercom\src\Intercom.Core\Intercom.Core.csproj](../projects/Intercom.Core.md)

## Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["Intercom.Discovery.Integration.csproj"]
        MAIN["<b>📦&nbsp;Intercom.Discovery.Integration.csproj</b><br/><small>net10.0-windows</small>"]
        click MAIN "../projects/Intercom.Discovery.Integration.md"
    end
    subgraph downstream["Dependencies (1)"]
        P6["<b>📦&nbsp;Intercom.Core.csproj</b><br/><small>net10.0-windows</small>"]
        click P6 "../projects/Intercom.Core.md"
    end
    MAIN --> P6

```

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 157 |  |
| ***Total APIs Analyzed*** | ***157*** |  |

