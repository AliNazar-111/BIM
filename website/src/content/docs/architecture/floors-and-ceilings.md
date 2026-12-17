---
title: Floors and ceilings
description: "Sketch floors and ceilings, with holes, slab edges and a span direction."
sidebar:
  order: 6
---

Floors and ceilings are drawn as a **sketch**: an outline you pick from the walls or draw
line by line, then finish. A loop inside the outline is a hole. A floor's top is at its
level and its thickness hangs below, into the storey underneath, the way floors are built.
A ceiling is hung a set height above its level.

## Floors

### Lay a floor

1. Press `F2`, or click **Floor** on the Architecture tab. The floor's sketch opens, on the
   green **Modify | Create Floor Boundary** tab.
2. Draw its outline, in any of these ways:
   - **Pick Walls**: hover inside a room near a wall and click. The floor's edge goes on
     that face, off it by the **Offset** on the option bar (tick **Extend to wall core** to
     take it to the core). Press `Tab` first to pick the whole chain of joined walls.
   - Click in the middle of a room, away from its walls, to take its whole outline at once.
   - Draw it with **Line**, **Rectangle**, **Polygon**, **Circle** and **Arc**, or take lines
     off other edges with **Pick Lines**.
3. Change the lines with **Offset**, **Trim/Extend** and **Split** if you need to.
4. Click **Finish** ✓.

`Ctrl+Z` takes back the last line while sketching, and **Cancel** ✗ throws the sketch away.
Finish is refused, with the lines at fault drawn red, if the outline does not close.

Separate outlines, such as a click in each of several rooms, make a floor of each, in one
step you can undo.

:::note
The roof's footprint is drawn in the same sketch, with its lines level. See
[Roofs](/architecture/roofs/).
:::

### Cut a hole in a floor

Draw a loop inside the outline while sketching. It is a hole through the floor: a void, a
light well.

A floor's holes:

- come out of its **Area** and **Volume**;
- are drawn in plan, 3D and section;
- are left open where stairs and joists meet them;
- travel with the floor when it is moved, copied, rotated, mirrored or saved;
- go to IFC as openings voiding the slab.

A stair cuts its own opening in the floor over it: see [Stair openings and
headroom](/architecture/stairs/#stair-openings-and-headroom).

### Set which way a floor spans

While sketching, click **Span Direction**, then a line: the floor spans along it. Its symbol,
a line with a half arrowhead at each end, is drawn in the middle of the floor.

Afterwards, **Span Direction** is in Properties too: type an angle, or None. It turns with
the floor when the floor is rotated or mirrored.

### Change a floor's or ceiling's outline

Select it and click **Edit Boundary** on its Modify tab, or double-click it. Its sketch opens
again, with its holes. Pick more walls, move, delete or draw lines, add or take out holes, or
set the span, then click **Finish**. The whole edit is one step to undo.

### Run a slab edge along a floor

A slab edge is a thickening, beam or kerb along the edge of a floor.

1. Structure tab → **Slab Edge**.
2. Pick its type on the option bar.
3. Click a floor's edges one after another. One slab edge runs along them all, mitred round
   the corners (inside corners too), and closes into a ring if it goes all the way round.
   Click an edge again to take it off.
4. Press `Esc` to finish it and start another.

| Type | What it is |
|---|---|
| **Thickened 450 x 450** | A ground-bearing slab's thickened edge: flush with the edge, its inner face battered from 450 wide at the slab to 250 at its foot. |
| **Edge Beam 300 x 600** | An edge beam. |
| **Upstand Kerb 150 x 150** | A kerb standing up out of the floor. |

Click **Edit Type** to change the **Shape**, **Width**, **Depth or Height**, **Width at
Foot** and **Material**, or **Duplicate** a type to make your own.

Each slab edge has a **Horizontal** and **Vertical Profile Offset**, and shows its
**Length** and **Volume**. Under the floor it is drawn dashed in plan, as hidden; a kerb is
drawn in full.

A slab edge belongs to its floor. It is moved, turned, mirrored, scaled, copied and deleted
with it, kept on its edges when the floor moves, and let go of any edge the floor's outline
no longer has. It shows in 3D, is cut in section, is saved, and goes out to IFC.

## Ceilings

### Add a ceiling

1. Press `F3`, or click **Ceiling** on the Architecture tab. A ceiling's sketch opens, just
   as a floor's does.
2. Pick its walls, click inside a room for all of it, or draw it. A loop inside is a hole,
   and separate outlines (a click in each room) make a ceiling of each.
3. Click **Finish** ✓. The ceiling goes 2400 above the level.

### A soffit

With the type **Ceiling - Soffit Board, uPVC 10mm**, a sketched ceiling is a soffit of any
shape, such as under a porch or a carport. Set it to its height with **Height Offset**.

## Floors and the walls round them

### Floors and roofs stop at the walls

A floor or roof that runs a little past an outside wall or curtain wall rising above it
(standing on it, or coming up through it) is cut back to the wall's face, up to 600 out,
whichever was drawn first. A balcony or terrace reaching further is left alone, and so is a
slab on the ground running on out as a step.

Where glass or an outside wall rises past a roof's whole depth and divides it, the part of the
roof cut off beyond the wall is taken away and the larger part kept. A dormer's cheeks,
passing through without dividing it, and a canopy that only meets the wall leave it whole.

### Floors divide the walls through them, and make storeys

When a floor and a wall cross, the wall is split at the floor: the part under it stops at its
underside, and the part over it stands on its top. The floor's edge shows between them,
instead of the wall running on through it. This happens however they come to cross: a floor
put in across walls that run up through it, a wall put up through a floor, or either moved
through the other, whichever was drawn first. A flat roof laid as a floor, such as the floor
of a room in the roof, counts as a floor.

A wall is not split where the floor reaches into only part of it, or where the floor would cut
across a door or window in it. A floor stopping short of a wall, such as one hung in front of
it, or a curtain wall, leaves it running on past.

Where the floor has a room over it, 2 m or more high, at a height no level is at, it becomes a
storey. A level is put on its top and named after the storeys under it (the **Second Floor**
over the first). It stands on the floor and moves with it when its offset is changed, and the
walls over it go on that level.

For a model already drawn, pick the floor or flat roof and click **Make Storey**. That also
makes a storey of a floor whose room's walls already stand on it.

Changing a wall's or a floor's height or level splits what it now runs through; any other
edit leaves walls as they are. Doors, windows and curtain panels go with the part they are in,
and onto its storey, and its paint goes with them. Each part keeps its own height should the
floor go. It is one step to undo.

## Floors and curtain walls

### Floors against a curtain wall

A curtain wall is hung in front of the floors it passes, not built on them. Each floor stops
50 mm short of it, and so does each flat roof that is walked on, such as a terrace or the
floor of a room in the roof. That safing gap is packed with fire stop (mineral wool) the depth
of the floor, in 3D, section, plan, and the floor's area. The floor the wall stands on is not
cut.

### Hide the floors behind a curtain wall

Select the curtain walls and click **Spandrels at Floors**. Where a floor (or a flat roof
carrying a storey) runs behind the wall:

- a transom goes at the floor's top, and another at its underside (or at the ceiling's, where
  one hangs just under it);
- the band between becomes opaque spandrel glass, hiding the slab edge, the fire-stopped gap
  and the ceiling void;
- clear glass is left from floor to ceiling.

Doors and other panels you set stay where they were, and one Undo takes it all back. Without
spandrels, a floor's edge shows through the glass, because its depth hangs below its level
into the storey underneath.

## See also

- [Levels and grids](/architecture/levels-and-grids/), and how a storey stands on its floor
- [Roofs](/architecture/roofs/)
- [Curtain walls](/architecture/curtain-walls/)
- [Structural floors](/structure/structural-floors/), for slabs, decks, hollowcore and CLT
