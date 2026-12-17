---
title: Families
description: "Components of your own: sketched solids and voids, parameters and formulas, or a 3D model loaded in."
sidebar:
  order: 15
---

A **family** is what a component is made from. Each family has a size, a category (furniture,
casework, a light fitting and so on), and a way of being placed: freestanding, or fixed to a
wall or ceiling. Its shape is made of **solids**: boxes, cylinders and other simple shapes,
outlines of your own pushed out or swept along a path, or a 3D model loaded from a file.
**Parameters** and **formulas** let one family make many sizes, each a **type**.

![The family editor: a desk built from solids. Boxes make the top, legs and modesty panel, a cylinder set as a void cuts the cable hole, a sweep makes the foot rail and an extrusion the screen. Its parameters are on the right.](../../../assets/screens/architecture/family-editor.png)

## Making a family

### Draw a component of your own

1. Manage tab → **New Family**. The family editor opens.
2. Give it a name and a category, choose how it is placed (freestanding, or fixed to a wall or
   ceiling), and set whether it backs onto a wall.
3. Add solids: **+ Box**, **+ Cylinder**, **+ Disc** (a cylinder lying front to back: a wheel, a
   dial), **+ Sphere**, **+ Cone** and **+ Wedge** (full height at the back, sloping to the
   front).
4. Pick a solid in the list, or click it in the preview, and set:
   - its shape;
   - its finish: the family's own colour or material, or white, black, stainless steel,
     see-through glass, bark or skin;
   - where it is, and how big, in millimetres: **Across** and **Forward** of the family's
     middle, **Bottom** above its base, and its **Width**, **Depth** and **Height**.
5. Click **OK**. The family is added to the Component tool's list, ready to place.

**Duplicate** puts a copy of a solid beside it.

The family's **Size** is its box: it sets what the family takes up in plan, and what backs onto a
wall. Its solids stretch with it, so a longer type of a table keeps its legs at its corners.
**Fit to Solids** makes the box snug round them.

The preview turns with a drag, and has **3D**, **Front**, **Side** and **Top** views.

In plan each solid shows as seen from above. The family is cut in sections, scheduled, and
exported to IFC by its category, like any other.

### Change a family

Select a component, click **Edit Type**, then **Edit Family...**.

- A family of your own opens as it is.
- One the program draws, such as a chair or a wardrobe, opens as the solids it is drawn with,
  to add to or change. On OK it is drawn with those solids instead: they stretch with its size,
  but no longer lay themselves out again as it changes.

The whole edit is one step to undo, and every piece placed from the family follows.

### Change a component type

On a component's type: **Category**, **Form**, **Width** / **Depth** / **Height**,
**Placement** and **Default Elevation**. Every instance of it follows, in plan and in 3D.

## Parameters and formulas

### Add a parameter

In the family editor, click **+ Parameter** to add one of the family's own:

- a **length** (in millimetres, shown in the project's units);
- a **number**;
- **yes or no**.

Give it a value, or a **Formula** worked out from the others and the family's **Width**,
**Depth** and **Height**.

Formulas can use `+ - * / ^`, brackets, comparisons, `if`, `and`, `or`, `not`, `round`,
`roundup`, `rounddown`, `abs`, `min`, `max` and `sqrt`. A name with spaces can be written as it
is, or in [square brackets].

### Drive a solid by formulas

Beside each of a solid's **Across**, **Forward**, **Bottom**, **Width**, **Depth** and
**Height** is a formula box. A formula there drives it, and the number shows what it works out
at. For example:

- **Leg Height** for a leg's height;
- **(Width - Leg Size) / 2** for where the leg stands.

**Shown if** draws a solid only where its formula is not 0, such as a yes-or-no **Modesty
Panel**.

Renaming a parameter renames it in every formula. A formula naming something that isn't there,
or coming back round to itself, is said under the preview, and OK won't take it.

### Types made from the family

Each type made from the family has its own values. **Type Properties** lists them with the
family's other parameters (one worked out by a formula is shown, not typed), so a
**Duplicate** with a taller seat has longer legs. Schedules can list them.

### Each component its own values

Tick a parameter's **Instance** ("Each component has its own"), and each component put down has
its own value of it, changed in its **Properties**: a shelf at its own height in each bookcase.

The parameter's value is what a new component starts with. One worked out by a formula of it,
such as a top shelf at **Shelf Height + 400**, is worked out for each component and shown, not
typed. Each component is drawn with its own values in plan, 3D and sections, checked so for
clashes, listed row by row in schedules, and keeps its values when copied, and under the new
name when the parameter is renamed. Instance parameters are not in **Type Properties**.

### A size worked out from parameters

The **SIZE FROM** row's **Width =**, **Depth =** and **Height =** take a formula of the family's
parameters, such as **Plinth + 1700**. The size then follows them: its box is shown, not typed,
and in Type Properties a change to **Plinth** changes the **Height**.

What a type has cannot follow what each component has, so a size or a type parameter worked out
from an instance parameter is said under the preview, and OK won't take it. A size coming to
nothing or less, or back round to itself, keeps the size it had and says why.

## Sketched solids

### Push out or sweep an outline of your own

- **+ Extrusion** draws an outline of your own out through its box.
- **+ Sweep** takes a section of your own along a path. The path can come back to its start (a
  frame, a ring). The section is in millimetres round the path, and mitred at each turn.

Click **Edit Sketch...** to draw it, on a board seen **from above**, **from the front** or **from
the right side**:

| To | Do this |
|---|---|
| Add a corner | Click. |
| Put a corner in a side | Click the side. |
| Move a corner | Drag it. |
| Take a corner away | Right-click it, or `Backspace` for the last. |
| Start from a shape | **Rectangle** or **Circle**. |
| Be exact | Type the corners in millimetres. |

The solid's box becomes what was drawn.

### Arcs in a sketch

Each side has a small square in its middle. Drag it and the side bows into an arc through where
you let go: a rectangle's top dragged up half its width is an arched door or mirror.
Right-click the square to make the side straight again. **Circle** starts from four quarter
arcs.

When typing the corners in, a third number on a corner's line bows the side to the next corner:
how far its middle stands out from the straight, in millimetres. Plus is out of the outline,
minus into it; on a sweep's path, plus is to the right of the way it runs. A path's last corner
starts no side, so a bow typed on it is refused.

Arcs are drawn true in plan, 3D and sections (32 sides to a full circle), and a sweep along an
arc or with a round section is curved. The box becomes what the arcs reach.

### Holes in an extrusion

Under **DRAWING**, **+ Hole** puts a hole in the middle, to draw or type over. The list there
picks the outline or a hole to work on, and **Remove Hole** takes the one picked away. A hole
must be inside the outline, clear of its edge and of the other holes, or the window says which
and OK won't take it.

The list of solids says how many holes each has. Arcs and holes are saved and copied with the
family.

## Voids

### Cut a void

Tick **Void** on a solid and it is cut out of what it runs into: a cable hole, a notch, or a
recess in the wall the component is fixed to. It shows as glass in the editor.

In plan a sketched or cut solid shows its outline and edges as seen from above. Everything is
saved with the project, undone as one step, cut in sections, and exported to IFC as what is left.

### A void cutting the wall, floor or ceiling

A void in a family fixed to a face also cuts what the component is fixed to, where it reaches
into it: a shower niche's or recessed cabinet's recess into the wall, a downlight's hole up
through the ceiling, a floor box's pocket in a floor. Beside **Void**, choose what it cuts:

| Choice | |
|---|---|
| **Cuts everything it meets** | The family's own solids, and what it is fixed to. |
| **Cuts its own solids only** | Not the host. |
| **Cuts what it is fixed to only** | For a recess with the cabinet's body, or a niche's shelf, sitting in it, drawn whole. |

The list of solids says which. The cut is drawn:

- in plan, where the plan's cut height passes through it: the wall left open where the recess
  is, with its outline where it meets the wall; a hole right through a floor or ceiling open,
  and one part of the way in as its outline;
- in 3D;
- in sections: a wall, floor or ceiling the section line cuts is drawn open where the void is.

Moving or flipping the component takes the cut with it; deleting it, or undoing it, fills the
wall again. The wall's, floor's or ceiling's net volume and net weight are less what is cut
away, and a hole right through a floor or ceiling comes off its net area.

In IFC, each void goes out as an opening in what it cuts: **OPENING** right through, **RECESS**
part of the way in (in IFC 2x3, the wall or floor as the shape it is left). Roofs, curtain
walls, log walls and a wall's parts are not cut.

## 3D models

### Load a 3D model as a component

1. Manage tab → **Load 3D Model**, or **Load Model...** in the family editor.
2. Pick an **OBJ** or **STL** file (STL text or binary).

It is brought to millimetres. **Drawn in** gives the units; **Auto** guesses from the size (10 or
less is metres, up to 400 centimetres, otherwise millimetres). OBJ files are taken as Y up and
STL as Z up.

Its shared corners are welded. A model of more than 60,000 triangles is thinned to that, so a
room full of them stays quick. Its creases (folds sharper than 30°) and open borders are drawn
as edges.

- **Stand Up** turns a model that came in lying on its back.
- **Turn Round** turns one facing the wrong way.

It takes the family's colour or material, and solids can be added to it. It is saved inside the
project, packed, so the file it came from isn't needed again.

## The Component Library

### Find a component in the library

Manage tab → **Component Library**, or **Library** on the option bar while putting a component
down. Every family the project could use is a card with its picture: the project's own, the
program's own that are not in it (purged ones come back from here), and the family files in the
library's folders.

- **Search**: type any words - name, maker, model, description, keynote, type mark, Uniclass code
  or title: *close-coupled*, *wc suites*, *Pr_40_20_93_94*.
- **Categories** and **Makers** narrow the list, each with how many it holds.
- **Show** everything, what is in this project, the program's own, library files, favourites or
  what was placed lately. **Sort by** name, category, maker or placed lately.

Pick one to see it in 3D (**3D**, **Front**, **Side**, **Top**, or drag it round), what it is and
where it comes from, and its facts:

| Facts | What they are |
| --- | --- |
| Size | Its width, depth and height |
| Product | Maker, model, description, web page, cost, warranty, expected life |
| Classification | Uniclass, IFC class, type mark, keynote, assembly code |
| Other parameters | Everything else it has |

**Place** brings it into the project if it is not there, closes the library and puts the
Component tool on it. **☆ Add to Favourites** keeps it to hand. The library opens again where it
was left.

### Keep a family in a file

In the library, **Save to Library** writes the family picked as a **.bfam** file in the first
library folder, in a folder for its category (Documents\BIMDesigner\Component Library to start
with). **Save to File...** saves it anywhere.

The file holds all the family is - its size, solids, voids and sketches, parameters and
formulas, its maker's details and classification - and its material, with its colour, texture
and properties.

- **Add Folder...** adds a folder to look in, such as a shared drive for an office, with the
  folders inside it. **Look Again** reads them again.
- A file that can't be read is said, with why: not a family file, where its text goes wrong, or
  saved by a newer version.
- **Open a Family File...** reads one from anywhere.

### Bring a family from a file into a project

**Place**, or **Load into Project**. Its material comes with it, unless the project has one of
that name, which is used instead. Loading is one step to undo.

If the project has a family of that name already, the library says whether it is the same:

- the same: **Place** places the project's;
- not the same: **Replace the Project's** puts the file's in its place, and every component
  placed from it is rebuilt from it; or **Load as a Copy** brings it in beside the project's, as
  *Library Desk 2*.

## See also

- [Components](/architecture/components/)
- [Make a type of your own](/architecture/components/#make-a-type-of-your-own)
