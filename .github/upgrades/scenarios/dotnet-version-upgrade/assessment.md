# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v11.0.

Detailed findings live alongside this file in `assessment/`. This page is the index: read it first, then open only the documents you need.

## Table of Contents

- [Executive Summary](#executive-summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
- [Top API Migration Challenges](#top-api-migration-challenges)
  - [Technologies and Features](#technologies-and-features)
  - [Most Frequent API Issues](#most-frequent-api-issues)
- [Detailed Reports](#detailed-reports)
  - [Projects Relationship Graph](assessment/project-graph.md)
  - [Aggregate NuGet packages details](assessment/nuget/aggregate-packages.md)
  - [Most Frequent API Issues (complete list)](assessment/api-issues/most-frequent-api-issues.md)
  - [Project Details](#project-details)

## Executive Summary

### Highlevel Metrics

| Metric | Count | Status |
| :--- | :---: | :--- |
| Total Projects | 10 | All require upgrade |
| Total NuGet Packages | 49 | 4 need upgrade |
| Total Code Files | 248 |  |
| Total Code Files with Incidents | 40 |  |
| Total Lines of Code | 34895 |  |
| Total Number of Issues | 179 |  |
| Proposed Target Framework | net11.0, net11.0--windows, net11.0--windows10.0.19041.0, net11.0-windows10.0.22000.0 |  |
| Estimated LOC to modify | 165+ | at least 0.5% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Test Coverage | Package Issues | API Issues | Binding Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| [prototypes\14-lan-resilience\lan-resilience.csproj](assessment/projects/lan-resilience.md) | net9.0 | 🟢 Low | — | 0 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |
| [prototypes\15-audio-jitter-buffer\jitter-buffer.csproj](assessment/projects/jitter-buffer.md) | net9.0 | 🟢 Low | — | 0 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |
| [prototypes\16-push-to-talk-input\push-to-talk.csproj](assessment/projects/push-to-talk.md) | net9.0-windows | 🟢 Low | — | 0 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |
| [src\Intercom.App.Runtime\Intercom.App.Runtime.csproj](assessment/projects/Intercom.App.Runtime.md) | net10.0-windows | 🟢 Low | — | 0 | 0 | 0 |  | ClassLibrary, Sdk Style = True |
| [src\Intercom.App\Intercom.App.csproj](assessment/projects/Intercom.App.md) | net10.0-windows10.0.19041.0 | 🟢 Low | 🧪 Recommended | 1 | 101 | 0 | 101+ | WinForms, Sdk Style = True |
| [src\Intercom.Core\Intercom.Core.csproj](assessment/projects/Intercom.Core.md) | net10.0-windows | 🟢 Low | 🧪 Recommended | 1 | 54 | 0 | 54+ | ClassLibrary, Sdk Style = True |
| [tests\Intercom.App.Tests\Intercom.App.Tests.csproj](assessment/projects/Intercom.App.Tests.md) | net10.0-windows | 🟢 Low | — | 1 | 10 | 0 | 10+ | DotNetCoreApp, Sdk Style = True |
| [tests\Intercom.ArchitectureTests\Intercom.ArchitectureTests.csproj](assessment/projects/Intercom.ArchitectureTests.md) | net10.0-windows10.0.19041.0 | 🟢 Low | — | 1 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |
| [tests\Intercom.Discovery.Integration\Intercom.Discovery.Integration.csproj](assessment/projects/Intercom.Discovery.Integration.md) | net10.0-windows | 🟢 Low | — | 0 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |
| [tools\Intercom.AudioMeasurement\Intercom.AudioMeasurement.csproj](assessment/projects/Intercom.AudioMeasurement.md) | net10.0-windows | 🟢 Low | — | 0 | 0 | 0 |  | DotNetCoreApp, Sdk Style = True |

🧪 **Test Coverage** — projects risky enough to add behavior-locking tests before upgrading, to catch regressions the upgrade may introduce. Requires the **dotnet-test** plugin.

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 45 | 91.8% |
| ⚠️ Incompatible | 3 | 6.1% |
| 🔄 Upgrade Recommended | 1 | 2.0% |
| ***Total NuGet Packages*** | ***49*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 51 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 114 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 42403 |  |
| ***Total APIs Analyzed*** | ***42568*** |  |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |
| T:System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute | 58 | 35.2% | Behavioral Change |
| T:System.Uri | 22 | 13.3% | Behavioral Change |
| T:System.Security.Cryptography.DataProtectionScope | 12 | 7.3% | Source Incompatible |
| M:System.Uri.#ctor(System.String) | 8 | 4.8% | Behavioral Change |
| F:System.Security.Cryptography.DataProtectionScope.CurrentUser | 6 | 3.6% | Source Incompatible |
| M:System.Text.Json.JsonSerializer.Deserialize''1(System.String,System.Text.Json.JsonSerializerOptions) | 6 | 3.6% | Behavioral Change |
| T:System.Security.Cryptography.ProtectedData | 6 | 3.6% | Source Incompatible |
| T:Windows.UI.Color | 5 | 3.0% | Source Incompatible |
| M:System.IO.MemoryStream.#ctor | 4 | 2.4% | Behavioral Change |
| M:System.Security.Cryptography.ProtectedData.Protect(System.Byte[],System.Byte[],System.Security.Cryptography.DataProtectionScope) | 3 | 1.8% | Source Incompatible |

The table above is the top 10. See [the complete list](assessment/api-issues/most-frequent-api-issues.md) for every affected API.

## Detailed Reports

- [Projects Relationship Graph](assessment/project-graph.md)
- [Aggregate NuGet packages details](assessment/nuget/aggregate-packages.md)
- [Most Frequent API Issues (complete list)](assessment/api-issues/most-frequent-api-issues.md)

### Project Details

- [prototypes\14-lan-resilience\lan-resilience.csproj](assessment/projects/lan-resilience.md)
- [prototypes\15-audio-jitter-buffer\jitter-buffer.csproj](assessment/projects/jitter-buffer.md)
- [prototypes\16-push-to-talk-input\push-to-talk.csproj](assessment/projects/push-to-talk.md)
- [src\Intercom.App.Runtime\Intercom.App.Runtime.csproj](assessment/projects/Intercom.App.Runtime.md)
- [src\Intercom.App\Intercom.App.csproj](assessment/projects/Intercom.App.md)
- [src\Intercom.Core\Intercom.Core.csproj](assessment/projects/Intercom.Core.md)
- [tests\Intercom.App.Tests\Intercom.App.Tests.csproj](assessment/projects/Intercom.App.Tests.md)
- [tests\Intercom.ArchitectureTests\Intercom.ArchitectureTests.csproj](assessment/projects/Intercom.ArchitectureTests.md)
- [tests\Intercom.Discovery.Integration\Intercom.Discovery.Integration.csproj](assessment/projects/Intercom.Discovery.Integration.md)
- [tools\Intercom.AudioMeasurement\Intercom.AudioMeasurement.csproj](assessment/projects/Intercom.AudioMeasurement.md)


