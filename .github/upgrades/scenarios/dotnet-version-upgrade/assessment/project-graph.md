# Projects Relationship Graph

[← Back to the assessment index](../assessment.md)

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart LR
    P1["<b>📦&nbsp;lan-resilience.csproj</b><br/><small>net9.0</small>"]
    P2["<b>📦&nbsp;jitter-buffer.csproj</b><br/><small>net9.0</small>"]
    P3["<b>📦&nbsp;push-to-talk.csproj</b><br/><small>net9.0-windows</small>"]
    P4["<b>📦&nbsp;Intercom.App.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
    P5["<b>📦&nbsp;Intercom.App.Runtime.csproj</b><br/><small>net10.0-windows</small>"]
    P6["<b>📦&nbsp;Intercom.Core.csproj</b><br/><small>net10.0-windows</small>"]
    P7["<b>📦&nbsp;Intercom.App.Tests.csproj</b><br/><small>net10.0-windows</small>"]
    P8["<b>📦&nbsp;Intercom.ArchitectureTests.csproj</b><br/><small>net10.0-windows10.0.19041.0</small>"]
    P9["<b>📦&nbsp;Intercom.Discovery.Integration.csproj</b><br/><small>net10.0-windows</small>"]
    P10["<b>📦&nbsp;Intercom.AudioMeasurement.csproj</b><br/><small>net10.0-windows</small>"]
    P4 --> P6
    P4 --> P5
    P5 --> P6
    P7 --> P6
    P7 --> P5
    P8 --> P6
    P8 --> P5
    P9 --> P6
    P10 --> P6
    click P1 "projects/lan-resilience.md"
    click P2 "projects/jitter-buffer.md"
    click P3 "projects/push-to-talk.md"
    click P4 "projects/Intercom.App.md"
    click P5 "projects/Intercom.App.Runtime.md"
    click P6 "projects/Intercom.Core.md"
    click P7 "projects/Intercom.App.Tests.md"
    click P8 "projects/Intercom.ArchitectureTests.md"
    click P9 "projects/Intercom.Discovery.Integration.md"
    click P10 "projects/Intercom.AudioMeasurement.md"

```

