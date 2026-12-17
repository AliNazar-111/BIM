---
title: Levels and grids
description: "The storeys, levels and gridlines everything stands on."
sidebar:
  order: 1
---

**Levels** are the heights the building is drawn at: the ground floor, the first floor, the
roof. Each storey is drawn on its level, and walls, floors and furniture are tied to it, so
moving a level moves everything on it. **Gridlines** are the setting-out lines a building is
dimensioned from and its columns stand on. A grid belongs to the whole building, not to one
level, so it shows on every plan.

## Levels

### Manage levels

Architecture tab → **Level**, or Manage tab → **Levels**. The window lists every level with
its **Name**, **Elevation**, whether it is a **Building Storey**, and what is **On this
level**.

- Type a new name or elevation straight into the list. Moving a level moves everything
  standing on it, and every wall that reaches up to it follows.
- **Add Level** adds a level above the highest, named Level 3, Level 4 and so on. It goes as
  far above the highest as the highest is above the one under it.
- **Delete Level** asks first when anything stands on it: those elements are deleted with
  it, and walls that reach up to it keep the height they have now. It is one step to undo.
  The last level cannot be deleted.

### Levels that are not storeys

Untick **Building Storey** for a level that is there only to refer to, such as the top of a
parapet or a ridge. In IFC and COBie it is then not a storey, and what stands on it goes out
as part of the storey below it, still at its own height.

### Storeys stand on their floor

A floor between two storeys carries the level above it. That floor can be a floor or a flat
roof, laid on the walls of the storey below with its underside at the level above. The level
is its top, so:

- the storey above starts on top of the slab and keeps its own height;
- the slab keeps its own thickness;
- everything on that storey (walls, the roof over them, furniture) rises with it.

The level follows the slab however thick it is made, or whatever type it is changed to.
Delete the slab and the storey stays where it is.

Drawing such a slab does this by itself. A small roof at that height, such as over a porch,
does not. For a slab already there, select a wall on the storey above and click **Attach
Base**.

A floor built up on its own level, rather than under one, has what stands on it tied to it
instead:

- walls, attached at their base, keeping their height;
- columns;
- furniture, its **Elevation** measured from the slab's top (**Elevation From** says so).

For furniture raised by hand, select it and click **Attach Base**. A floor whose top is at
its level, the usual way, changes nothing.

### Floors that make storeys

A floor put in across walls that run up through it splits those walls: the part under it
stops at its underside, and the part over it stands on its top. Where it has a room of 2 m
or more over it, at a height no level is at, it becomes a storey of its own, with a level on
its top. See [Floors divide the walls through them, and make
storeys](/architecture/floors-and-ceilings/#floors-divide-the-walls-through-them-and-make-storeys).

### See the storey below

View tab → **Storey Below** draws the storey under this one beneath the plan, to line
things up with it. It is on to start with; click it to turn it off.

## Gridlines

### Draw a gridline

1. Press `G`, or click **Grid** on the Architecture tab.
2. Click where it starts, then where it ends.

Gridlines are named for you: those running across the page are lettered (A, B, C) and those
running up it are numbered (1, 2, 3). Select one to change its **Name**, or to turn off the
bubble at either end with **Bubble at Start** and **Bubble at End**.

### Gridlines and columns

Columns can be stood at every crossing of the gridlines selected, and a column standing on a
gridline moves with it. See [Columns](/architecture/columns/).

## See also

- [Floors and ceilings](/architecture/floors-and-ceilings/)
- [Columns](/architecture/columns/)
- [A stair up every storey](/architecture/stairs/#a-stair-up-every-storey)
