# src\Intercom.Core\Intercom.Core.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net10.0-windows
- **Proposed Target Framework:** net11.0--windows
- **SDK-style**: True
- **Project Kind:** ClassLibrary
- **Dependencies**: 0
- **Dependants**: 6
- **Number of Files**: 132
- **Number of Files with Incidents**: 14
- **Lines of Code**: 12779
- **Estimated LOC to modify**: 54+ (at least 0.4% of the project)

## Related Projects

**Depended on by (6)** — projects that reference this one:

- [M:\Intercom\src\Intercom.App.Runtime\Intercom.App.Runtime.csproj](../projects/Intercom.App.Runtime.md)
- [M:\Intercom\src\Intercom.App\Intercom.App.csproj](../projects/Intercom.App.md)
- [M:\Intercom\tests\Intercom.App.Tests\Intercom.App.Tests.csproj](../projects/Intercom.App.Tests.md)
- [M:\Intercom\tests\Intercom.ArchitectureTests\Intercom.ArchitectureTests.csproj](../projects/Intercom.ArchitectureTests.md)
- [M:\Intercom\tests\Intercom.Discovery.Integration\Intercom.Discovery.Integration.csproj](../projects/Intercom.Discovery.Integration.md)
- [M:\Intercom\tools\Intercom.AudioMeasurement\Intercom.AudioMeasurement.csproj](../projects/Intercom.AudioMeasurement.md)

## Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph upstream["Dependants (6)"]
        P4["<b>📦&nbsp;Intercom.App.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        P5["<b>📦&nbsp;Intercom.App.Runtime.csproj</b><br/><small>net10.0-windows</small>"]
        P7["<b>📦&nbsp;Intercom.App.Tests.csproj</b><br/><small>net10.0-windows</small>"]
        P8["<b>📦&nbsp;Intercom.ArchitectureTests.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
        P9["<b>📦&nbsp;Intercom.Discovery.Integration.csproj</b><br/><small>net10.0-windows</small>"]
        P10["<b>📦&nbsp;Intercom.AudioMeasurement.csproj</b><br/><small>net10.0-windows</small>"]
        click P4 "../projects/Intercom.App.md"
        click P5 "../projects/Intercom.App.Runtime.md"
        click P7 "../projects/Intercom.App.Tests.md"
        click P8 "../projects/Intercom.ArchitectureTests.md"
        click P9 "../projects/Intercom.Discovery.Integration.md"
        click P10 "../projects/Intercom.AudioMeasurement.md"
    end
    subgraph current["Intercom.Core.csproj"]
        MAIN["<b>📦&nbsp;Intercom.Core.csproj</b><br/><small>net10.0-windows</small>"]
        click MAIN "../projects/Intercom.Core.md"
    end
    P4 --> MAIN
    P5 --> MAIN
    P7 --> MAIN
    P8 --> MAIN
    P9 --> MAIN
    P10 --> MAIN

```

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 30 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 24 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 11350 |  |
| ***Total APIs Analyzed*** | ***11404*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| System.Security.Cryptography.ProtectedData | 9.0.0 | 11.0.1 | 🟡 Potential | NuGet package upgrade is recommended |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

