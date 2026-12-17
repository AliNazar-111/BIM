---
title: Working in the app
description: Moving round a view, tabs, tiled views and second screens, the theme, typing lengths, your own keyboard shortcuts, long jobs, and what happens when something goes wrong.
sidebar:
  order: 13
---

This page covers what is the same everywhere in the app:

- moving round a view, and arranging views and windows;
- typing lengths as you draw, and keyboard shortcuts;
- how long jobs and problems are handled.

## Moving round a view

### Pan

Drag with the right mouse button, or the middle one.

### Zoom

Turn the scroll wheel.

### Zoom to fit

Press `F`, or click **Zoom to Fit** on the view's bar. Turning a 3D view is covered in
[3D views](/views/3d-views/).

## Views and windows

### Views as tabs

Each view you open gets a tab over the drawing area, and the tabs of the views in sight are
lit. That covers floor and services plans, 3D views, elevations, walkthroughs, sections,
callouts, interior elevations and sheets.

- Pick a tab to bring its view back as it was.
- Its **✕** puts the view away. The floor plan is where the model is drawn, so closing it
  shows the tab beside it instead.
- **Close Inactive** closes all but the views in sight.

### Plan and 3D side by side

View tab → **Tile Views**, or the tile button on the quick access bar. Draw in the plan and
watch the model follow in 3D.

![The plan and the 3D view side by side: the house drawn on the left, the same house in 3D on the right.](../../../assets/screens/getting-started/tiled-views.png)

### The 3D view on a second screen

**Own Window** on the 3D view's bar moves it into a window of its own, on the second screen
if there is one. You can orbit there while you draw in the plan here. It follows every
change, and undo and redo work from it. **Dock** puts it back, and closing that window closes
the 3D view. A section, a sheet and a schedule each have **Own Window** too, and their bar and
buttons go with them.

### A plan on a second screen

**Own Window** on the plan's bar opens its storey's plan in a window of its own, also on the
second screen if there is one. A **Storey** picker there shows another storey, so the first
floor can be open there while you draw the ground floor here.

It draws the same project and follows every change, from whichever window it was made in.
What you pick in it is picked in the main window too, so Properties, its Modify tab,
**Delete** and the rest work on it, and you can drag things in it as you would here.
**Show Here** shows its storey in the main plan. The drawing tools stay with the main
window's plan. Opening another project closes it.

### A ribbon tab wider than the window

On a small screen the window opens full screen, and the main tabs fit a display 1366 pixels
wide. A tab that is still too wide, such as a selected wall's own tab, shows an arrow at
either end where there is more. Click the arrow, or turn the mouse wheel over the ribbon.

### Light or dark theme

Manage tab → **Dark Theme**. The change takes effect the next time the app starts.

## Drawing

### Switch tool

| Key | Tool |
| --- | --- |
| `S` | Select (Modify) |
| `W` | Wall |
| `D` | Door |
| `N` | Window |
| `R` | Room |

These are the defaults. Every tool can have keys of your own (see below).

### Type a length while drawing

When you have started a wall, gridline, section, beam, room separator, railing, outline or
sketch line, its length shows beside it as the cursor moves. Its angle shows too, where it
is not square.

1. Type a figure and a box opens to type into: `4200`, `4.2 m` or `12'6"`. In a US project
   a bare figure is in feet.
2. Press `Enter`. The next point goes that far along, the way the cursor points: square, or
   at 45° when the cursor is within 3° of it. The next line carries on from there.

`Backspace` corrects what you typed, and `Esc` leaves the box.

## Keyboard shortcuts

### Set your own keyboard shortcuts

Click the keyboard on the quick access bar, or File → **Keyboard Shortcuts**. The window lists
every command on the ribbon with its keys and where it is on the ribbon. **Find** and the tab
list narrow it down.

![The Keyboard Shortcuts window: each command, its keys and where it is on the ribbon.](../../../assets/screens/getting-started/keyboard-shortcuts.png)

1. Pick a command.
2. Click in **Press new keys** and press them. Keys can be:
   - a run of up to five letters typed one after another, such as `WA`;
   - a key held with `Ctrl`, `Alt` or `Shift`;
   - a function key.
3. Click **Assign**. If another command had those keys, they are taken off it and the window
   says so.

A run of letters that begins a longer run waits a moment for the rest, and the status bar
says what it could be. A drawing tool's keys wait for the plan: pressed in 3D or on a sheet,
they say so. Undo, redo, new, open and save keep their own keys.

Your keys are kept for you, whatever project is open. **Export** writes them to a file to
hand round an office, and **Import** reads one in. That can be a file from another BIM
program too: its commands are matched to these by name. **Reset All** goes back to the
defaults.

## When things go wrong

### When something goes wrong

BIMDesigner does not just close. A window says what happened in plain words, and whether
your work is safe.

![The window that says something went wrong: an edit that could not be done has been taken back, and the work is safe.](../../../assets/screens/getting-started/something-went-wrong.png)

| Button | Does |
| --- | --- |
| **Carry On** | Goes back to work |
| **Copy Details** | Copies the full report, to send on |
| **Open Log Folder** | Shows the logs |
| **Close BIMDesigner** | Closes as usual, asking about saving first |

An edit that went wrong part-way has been taken back: the model is as it was before it, and
the edit is not in the undo list. If taking it back went wrong too, the window says the model
may be left part changed, so look it over or reopen it. The project then counts as changed.

Other things the app does when something goes wrong:

- **One element cannot be drawn.** It is left out of the plan, the section or the 3D view, or
  out of an analysis worked out in the background, and the status bar says so. The rest of
  the building is drawn.
- **The model changes during a daylight calculation.** The result is marked as out of date.
- **The same problem keeps happening.** It is shown once a minute at most, so a problem that
  happens at every repaint never stops you working.

Where a dialog's footer is too long to fit, hover over it to read it in full.

Logs are kept for a fortnight in `%LOCALAPPDATA%\BIMDesigner\Logs`, one file a day. A
recovery copy of unsaved work is kept as well: see
[Get your work back after a crash](/getting-started/projects-and-files/#get-your-work-back-after-a-crash).

### Long jobs

Some jobs take long enough to show a small window saying what is being done and, where it
knows, how far along it is:

- saving;
- exporting IFC, IFC2x3, COBie, gbXML, SAF, DWG and DXF, glTF and FBX, or the operation and
  maintenance manual;
- opening IFC, and linking and reloading models;
- sharing, synchronising and reloading the central model;
- analysing the structure, a clash run, and a video.

The main window is not changed meanwhile. A job done within a moment shows no window.

An IFC export, a clash run and a video have **Stop**. When stopped, no file is written: a
file that was there before is left as it was, and a clash run records nothing, so the
results stay as they were. A recovery copy, and the checks of the central model and the
links, wait until the job is done.

## Speed

### Plan views stay quick

A plan keeps its drawing of the model, and of the storey under it, between repaints.
Hovering, picking and panning show the drawing again as it was, moved with the view, without
working anything out. Zooming draws it again from what was worked out already. The drawing is
made afresh the moment anything it shows changes: an edit done or undone, an element added
or taken away, a view setting. While something is dragged, what is dragged is worked out
again as it goes, and the rest when it is let go.

### Big buildings stay quick

What the rules work out about the whole building, such as each storey's escape routes, a
wall's sound and fire separation, or what the doors are used for, is worked out once. It is
kept until the model changes, and shared by everything that asks: the plan and its
clearances, Properties, the project browser, schedules, sheets and the 3D view.

Big models are measured and exported in seconds:

- An office 60 m by 30 m on two storeys, with 82 rooms, goes in as one step in about 4
  seconds. Properties for one of its walls, rooms or doors show in under half a second.
- A grid of 840 walls is added and drawn in about three seconds, saved in two, and exported
  as IFC in under ten.
