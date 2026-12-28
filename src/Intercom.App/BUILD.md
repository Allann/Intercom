# Building and installing Intercom.App

Intercom is a packaged, x64 WinUI 3 application. The .NET SDK builds the app and
its MSIX package. Visual Studio is not necessary.

The package includes the .NET runtime, so other PCs do not need to install it.
Windows Update does not update that runtime: build a new package with a current
.NET SDK to get .NET security fixes.

## Prerequisites

- The .NET SDK selected by the repository's `global.json`.
- PowerShell running as the Windows user who will install the test package.

## Compile without producing an installer

```powershell
dotnet build src\Intercom.App -c Debug -p:Platform=x64
```

## Speech model

The first build of the app needs an internet connection. It downloads the
speech model (164 MB) to `artifacts\models` and checks its SHA-256 hash. Later
builds use that file. The model and its voices are part of the MSIX, which is
about 290 MB. See [ADR-0006](../../docs/adr/0006-local-neural-voice-for-spoken-chat.md).

## Produce a signed MSIX

From the repository root:

```powershell
& .\src\Intercom.App\build-msix.ps1 -Configuration Release
```

The script:

1. Reuses or generates a five-year `CN=Intercom Development` code-signing
   certificate in `Cert:\CurrentUser\My`.
2. Exports its public certificate under `artifacts\msix`.
3. Generates and signs the x64 package under `artifacts\msix`.

Increase `Version` in `Package.appxmanifest` before you make a package for other
PCs. Windows does not install a changed package that has the same version, and
the script replaces an earlier package of the same version.

Package creation requires no elevation. The private key stays in the user's
certificate store and is never written into the repository or artifacts
directory.

Windows AppX deployment currently requires a self-signed package certificate
in the local machine's Trusted People store. Trusting it therefore requires a
one-time elevated command:

```powershell
Import-Certificate `
    -FilePath .\artifacts\msix\Intercom-Development.cer `
    -CertStoreLocation Cert:\LocalMachine\TrustedPeople
```

This conflicts with ADR-0003's current-user/no-elevation assumption. A package
signed by a trusted public, enterprise, or managed signing certificate is the
way to retain installation without administrative machine setup.

Install the generated `.msix` by double-clicking it or with:

```powershell
Add-AppxPackage .\artifacts\msix\Intercom.App_1.0.0.0_x64_Test\Intercom.App_1.0.0.0_x64.msix
```

The package declares `IntercomStartupTask`. On first run, Intercom enables it;
Windows still retains authority over user-disabled and policy-disabled states.

## Manual acceptance checks

1. Install and launch the signed MSIX without elevation.
2. Close the main window; verify the process and tray icon remain.
3. Launch Intercom again; verify the existing window opens rather than a second
   process being created.
4. Exercise tray Open and Quit with both mouse and keyboard.
5. Verify a startup-task launch remains hidden.
6. Force-terminate Intercom, launch it again, and verify the unexpected-close
   notice appears in the window.
