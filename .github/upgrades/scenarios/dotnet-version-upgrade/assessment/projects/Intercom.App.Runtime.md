# src\Intercom.App.Runtime\Intercom.App.Runtime.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows
- **Proposed Target Framework:** net11.0--windows
- **SDK-style**: True
- **Project Kind:** ClassLibrary
- **Dependencies**: 1
- **Dependants**: 3
- **Number of Files**: 1
- **Number of Files with Incidents**: 1
- **Lines of Code**: 40
- **Estimated LOC to modify**: 0+ (at least 0.0% of the project)

## Related Projects

**Depends on (1)** — projects this one references:

- [M:\Intercom\src\Intercom.Core\Intercom.Core.csproj](../projects/Intercom.Core.md)

**Depended on by (3)** — projects that reference this one:

- [M:\Intercom\src\Intercom.App\Intercom.App.csproj](../projects/Intercom.App.md)
- [M:\Intercom\tests\Intercom.App.Tests\Intercom.App.Tests.csproj](../projects/Intercom.App.Tests.md)
- [M:\Intercom\tests\Intercom.ArchitectureTests\Intercom.ArchitectureTests.csproj](../projects/Intercom.ArchitectureTests.md)

## Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph upstream["Dependants (3)"]
        P4["<b>📦&nbsp;Intercom.App.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        P7["<b>📦&nbsp;Intercom.App.Tests.csproj</b><br/><small>net10.0-windows</small>"]
        P8["<b>📦&nbsp;Intercom.ArchitectureTests.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        click P4 "../projects/Intercom.App.md"
        click P7 "../projects/Intercom.App.Tests.md"
        click P8 "../projects/Intercom.ArchitectureTests.md"
    end
    subgraph current["Intercom.App.Runtime.csproj"]
        MAIN["<b>📦&nbsp;Intercom.App.Runtime.csproj</b><br/><small>net10.0-windows</small>"]
        click MAIN "../projects/Intercom.App.Runtime.md"
    end
    subgraph downstream["Dependencies (1)"]
        P6["<b>📦&nbsp;Intercom.Core.csproj</b><br/><small>net10.0-windows</small>"]
        click P6 "../projects/Intercom.Core.md"
    end
    P4 --> MAIN
    P7 --> MAIN
    P8 --> MAIN
    MAIN --> P6

```

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 35 |  |
| ***Total APIs Analyzed*** | ***35*** |  |

