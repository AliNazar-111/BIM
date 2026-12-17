---
title: Install
description: What BIMDesigner needs, what the installer puts in, where your work is kept, and Smart App Control.
sidebar:
  order: 1
---

## What it needs

- 64-bit Windows 10 or Windows 11.
- Nothing else: the app is self-contained and carries its own .NET.

## Install it

Get `BIMDesigner-<version>-x64.msi` from the [download page](/download/) and open it. The
installer:

- puts BIMDesigner in **Program Files**, for every user of the computer;
- adds a **Start menu** shortcut;
- sets `.bimx` files (BIMDesigner projects) to open in BIMDesigner, with its icon;
- offers BIMDesigner under **Open With** for `.ifc` files.

A newer installer replaces an older one, so to update just install the new version.

## The first start

A splash says what the app is getting ready, then the **home screen** opens. On the right it
offers **New project**, **Open a project**, **Open an IFC file**, **Open the example house**,
or an empty project without the steps. On the left it lists the projects opened or saved
before, newest first, each with a picture of its plan.

![The home screen: recent projects on the left, and New project, Open a project, Open an IFC file and the example house on the right.](../../../assets/screens/getting-started/home-screen.png)

New projects are saved in **Documents\BIMDesigner Projects** unless you choose another
folder. Go on to [your first project](/getting-started/first-project/).

## Where your work is kept

- **Projects** are `.bimx` files wherever you save them. They are plain JSON.
- **Recovery copies** are kept in `%LOCALAPPDATA%\BIMDesigner\Recovery` every five minutes
  while there are changes not saved. If the app stops without saving, the home screen
  offers the work back next time. See
  [Get your work back after a crash](/getting-started/projects-and-files/#get-your-work-back-after-a-crash).

## Smart App Control

Windows 11's **Smart App Control** judges programs by their signature and reputation. A
release signed with a trusted code-signing certificate is accepted. An unsigned build is
blocked, and the app then shows **BIMDesigner could not start** and names the file that was
blocked.

To confirm that Smart App Control is the cause, open Event Viewer and look under
*Applications and Services Logs → Microsoft → Windows → CodeIntegrity → Operational* for a
block naming the file. On a computer you manage yourself, it can be turned off under
**Windows Security → App & browser control → Smart App Control settings**. On many versions
of Windows 11 it cannot be turned back on without resetting Windows, so decide that for the
computer, not for one program. On a managed computer, ask whoever manages it.

## Remove it

Windows **Settings → Apps → Installed apps**, then **BIMDesigner → Uninstall**. Your projects
are not touched.
