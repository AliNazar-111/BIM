---
title: Projects and files
description: The home screen, the New Project steps, opening and saving, closing, and getting work back after a crash.
sidebar:
  order: 10
---

A **project** is one building, kept in one `.bimx` file: its levels, everything drawn on
them, its types and materials, its views, sheets and schedules. Each project opens in its
own window. When no project is open you are on the **home screen**.

## The home screen

### Start BIMDesigner

A splash screen says what the app is getting ready, then the home screen opens.

![The home screen: recent projects on the left, each with a picture of its plan, and the ways to get started on the right.](../../../assets/screens/getting-started/home-screen.png)

**Open recent**, on the left, lists the projects opened or saved before, newest first, under
Today, Yesterday, This week and so on. Each one shows a picture of its plan as it was last
seen, its folder and when it was opened.

- Type in **Search recent projects** to find one by its name or folder.
- Click a project's pin to keep it at the top, under **Pinned**.
- Right-click a project to open its folder, or to take it off the list.
- A project that has been moved or deleted since is marked as gone.

**Get started**, on the right, offers:

| Choice | What it does |
| --- | --- |
| **New project** | A building from a template, step by step. See [Start a new project](#start-a-new-project). |
| **Open a project** | A `.bimx` file on this computer or the network. |
| **Open an IFC file** | A model from another program, read into a new project. |
| **Open the example house** | A house with its walls already drawn, to look round and try the tools on. Save it to keep it. |
| **Or start an empty project, without the steps** | A project from the England house template's defaults, ready to draw in. |
| **Recover unsaved work** | Shown only when BIMDesigner stopped without saving. See [Get your work back after a crash](#get-your-work-back-after-a-crash). |

`Ctrl+N` (new) and `Ctrl+O` (open) work on the home screen too.

## Starting a project

### Start a new project

Click **New project** on the home screen, or File → **New Project** (`Ctrl+N`) in a project.
The steps are shown across the top. The **Your project** panel on the right sums up what has
been chosen so far. Everything chosen here can be changed later in the project's
Properties.

![The first of the five New Project steps: choosing a template.](../../../assets/screens/getting-started/new-project-template.png)

1. **Template** – what the project is drawn and checked to. Its wall, floor and fitting
   types, its rules and its climate come from the template.

   | Template | Checked to | Units |
   | --- | --- | --- |
   | **House – England** | The Approved Documents for an accessible and adaptable home (M4(2)), BS 7671 for the electrics, BS EN 12831 for the heat loss, and CIBSE's climate | Millimetres |
   | **Wheelchair user home – England** | Approved Document M's wheelchair user dwelling (M4(3)): wider doors, turning circles and clear spaces, with the rest of the Approved Documents | Millimetres |
   | **House – United States** | The IRC, the NEC and ASHRAE 62.2: clearances, egress, receptacles and the jurisdiction's design temperature | Feet and inches |

2. **Project** – its name, number, client, site address and building type. These show on
   every sheet's title block and in the files sent out. For the England house there is
   also **A planning condition asks for an accessible and adaptable home, M4(2)**. Untick it
   and the home is checked as a visitable dwelling, M4(1), which is all a new home must meet
   when no condition asks for more (Approved Document M Volume 1, 0.3).

3. **Site** – in England, the nearest of CIBSE Guide A's weather stations, the site's
   altitude and the ground. In the US, the jurisdiction's winter design temperature, ground
   snow load and frost line depth (from its Table R301.2), and the ground.

4. **Storeys** – how many storeys above the ground (one to six), their height floor to floor,
   and whether there is **A basement under the ground floor**. The levels they make are drawn
   as you choose. Heights are in millimetres, or for the US in feet and inches, starting at
   10'-0".

   ![The Storeys step: two storeys of 3000 mm, and the levels they make.](../../../assets/screens/getting-started/new-project-storeys.png)

5. **Save** – a file name (the project's name to start with) and a folder (Documents\BIMDesigner
   Projects to start with). With **Save it there now** ticked, the project is saved there as
   soon as it is made. Untick it to save later.

Each step is checked before you can go on: the project needs a name, the altitude has to be
an altitude, the height a height. A file that is already there is never written over.
**Back** returns to the step before, and **Back to Home** to the home screen.

The project opens with a level for each storey, one for the roof over them and one for the
basement under them if there is one, and with the template's types and rules. To draw your
first building, follow [Your first project](/getting-started/first-project/).

## Opening projects

### Open a project

**Open a project** on the home screen, or File → **Open Project** (`Ctrl+O`). File →
**Open Recent** lists the projects opened before, as the home screen does. A file that will
not open is said on the home screen, which stays open.

### Open an IFC file from another program

**Open an IFC file** on the home screen, or File → **Open IFC**, reads an IFC2x3 or IFC4
model into a new project: its storeys, walls with their layers, doors and windows, floors,
roofs, ceilings, rooms and grids. See [IFC](/coordination/ifc/#open-an-ifc-file).

### Open .bimx files by double-clicking

The installer sets this up: a `.bimx` file double-clicked in Explorer opens straight into
its project. For a copy of the app built from the source, File → **Open .bimx Files with
This Copy** does the same, for you alone. IFC files then list BIMDesigner under **Open With**,
but still open in whatever opened them before.

### Open a project with something wrong in it

If a file holds things that cannot be brought back, the project still opens, with a
message saying what was left out, kind by kind. For example: a family whose shape would not
unpack, a WC whose family is gone, or something on a level that was deleted. The message
reads like "2 components could not be placed – their level, host or type gone – and were
left out".

### Open a project saved by another version

- **A newer version.** The project opens saying what it holds that this version does not
  know. Saving over it then asks first, because the file would lose those things. Update the
  app, or save under another name.
- **An earlier version.** The project's library types are given their Uniclass codes as it
  opens, as a new project's are.

## Saving and closing

### Save a project

| Command | Keys |
| --- | --- |
| File → **Save** | `Ctrl+S` |
| File → **Save As** | `Ctrl+Shift+S` |

The first save of a project that has no file yet asks for a name and a folder. A large
project shows a small window while it saves. A `.bimx` file is plain JSON, so it can be
compared, searched and, at a pinch, mended by hand.

### Close a project

File → **Close Project** asks about anything not saved, then goes back to the home screen.
Closing the home screen, or closing a project window any other way, stops BIMDesigner.

## Recovering work

### Get your work back after a crash

While a project has changes that are not saved, a **recovery copy** is kept:

- every five minutes, though not in the middle of a drag;
- whenever something goes wrong.

The copies are kept in `%LOCALAPPDATA%\BIMDesigner\Recovery`. Saving throws the copy away,
and so does closing the project, whether you save or not.

If BIMDesigner stops without either (a crash, a power cut, Windows restarting), the next
start offers the work back on the home screen:

- **Recover unsaved work** opens it as it was, not yet saved anywhere. Saving it saves to the
  file it came from, or asks for a name.
- **Throw that work away** throws it away.
- Leave it, and it is offered again next time.

If you open a project straight from Explorer, you are asked about the kept work instead:
**Yes**, **No**, or **Cancel** to be asked again next time. A copy kept by another
BIMDesigner that is still running is left alone.

:::tip
A recovery copy is a safety net, not a backup. Save with `Ctrl+S` as you go.
:::

## See also

- [US projects](/getting-started/us-projects/): feet and inches, and the US rules and
  catalogue.
- [When something goes wrong](/getting-started/working-in-the-app/#when-something-goes-wrong).
- [The project file](/developers/project-files/), for how a `.bimx` file is read.
