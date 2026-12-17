---
title: "Building and releasing"
description: "Build and run the app from source, the tests, Smart App Control, and making the installer."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

:::note
This part is for people working on the app's code. To use the app, start at [Getting started](/getting-started/).
:::

WPF has no visual designer in VS Code, so the loop is **edit → run → look**:

```powershell
dotnet run --project BIMDesigner.UI          # build and open the window
dotnet watch --project BIMDesigner.UI run    # same, but reloads when you save
dotnet test                                  # run the test suite
```

Or press **F5** in VS Code (uses `.vscode/launch.json`, with breakpoints).
Requires the C# Dev Kit extension for IntelliSense and debugging.

## Windows 11 and Smart App Control

If **Smart App Control** is on, Windows may refuse to load a freshly built
`BIMDesigner.Core.dll` or another of the project's own libraries. It judges programs by
reputation, and every build is new, unsigned code, so a build it let through yesterday can be
blocked today. The symptoms:

- the tests all fail with *"An Application Control policy has blocked this file"*
  (`0x800711C7`);
- the app shows **BIMDesigner could not start** and names the blocked file, rather than
  crashing.

To confirm it is this, look in Event Viewer under *Applications and Services Logs →
Microsoft → Windows → CodeIntegrity → Operational* for a Smart App Control block naming the
file.

On a machine used to build software, turn it off: **Windows Security → App & browser control
→ Smart App Control settings → Off**. On many Windows 11 versions it cannot be turned back on
without resetting Windows, so treat that as a decision for the machine, not for the build. On
a managed machine the block may come from your organisation's own policy instead; that has to
be allowed by whoever manages it.

People installing a released copy are not expected to do this. Released builds are signed
with a trusted code-signing certificate, which is what Smart App Control accepts - see
**Making a release** below.

## Making a release

```powershell
./build/release.ps1                                        # tests, publishes, builds the installer
./build/release.ps1 -CertificateThumbprint 0123...ABCD     # and signs it, with a certificate in the store
./build/release.ps1 -PfxPath sign.pfx -PfxPassword ...     # or one in a file
```

It runs the tests, publishes BIMDesigner self-contained for 64-bit Windows (no .NET to install
first), signs the program and its own libraries, builds `artifacts/BIMDesigner-<version>-x64.msi`
from `installer/` with WiX, and signs that. The installer puts it in Program Files for every
user, with a Start menu shortcut, `.bimx` files opening in it with its icon, and BIMDesigner
offered under Open With for `.ifc` files; a newer installer replaces an older one. Signing
needs `signtool` from the Windows SDK and a trusted code-signing certificate - from a
certificate authority, or a cloud signing service - which no build machine has of its own.
Given none, the script builds everything unsigned and says so: fine to try out, not to give
anyone, as Smart App Control will block it. The certificate can also come from the
`BIMDESIGNER_SIGN_THUMBPRINT`, `BIMDESIGNER_SIGN_PFX` and `BIMDESIGNER_SIGN_PASSWORD`
environment variables. The version is the one in `BIMDesigner.UI.csproj`, or `-Version`.
