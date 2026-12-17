---
title: Railings and guarding
description: "Railings, balustrades and fences, guarding balconies and terraces, and glass, windows and doors as guarding."
sidebar:
  order: 11
---

A **railing** is drawn along a line and stands on whatever is under it: a balcony, deck,
terrace, floor or ramp. Its type sets its height, posts, infill and handrail. Each railing
is checked for its height over the floor it guards, for gaps a child's head could go
through, and for the loads it is made for. Edges that drop with no guarding are found for
you, and can be guarded in one click.

![A deck on four posts in 3D: Guard Edges has put a railing round its open edges, and the stair comes up through it inside its own timber balustrade.](../../../assets/screens/architecture/railing.png)

## Drawing railings

### Put up a railing

1. Click the **Railing** tool and pick its type.
2. Click along where it runs, at each corner.
3. Double-click where it ends, or click its first point to take it all the way round. `Esc`
   ends it at the last corner clicked.

It stands on the balcony, deck, terrace or floor under it, following a roof terrace's falls,
with posts at its ends and corners and as often between as its type says. Put up outside the
walls, it is marked **Outside**.

### Rail the edges of a floor, balcony or terrace

With the Railing tool's **Pick edges**, click the edges of a floor, balcony or terrace one by
one: on the edge, or anywhere on the floor for its nearest edge. A railing goes along each,
set in 50, joined to the one along the next edge at a mitred corner. All four sides make one
railing all the way round. Each pick is one step to undo.

A double-click rails it all the way round at once. So does **All Round**, beside **Guard
Edges**, with the floor picked: every side, the side against the house too.

A terrace that is the roof of the storey below is picked, and snapped to, from the storey it
is the floor of.

### Curved railings

On the Railing tool's option bar, choose **Arcs**. Click each length's end, then a point it
bows through: round a curved balcony or terrace. An arc ended on the first point closes it
round, so a circle takes two clicks and a bow.

It is built in straight facets with a post at each, as a curved balustrade of panes or
straight rails is. A round handle midway along an arc bows it more or less; dragged straight,
it is straight. Mirrored, an arc turns the other way and the railing runs the other way round,
so a handrail on its inside stays on its inside.

### Railings and stairs

A railing stops either side of a stair coming up through its line, leaving a gap as wide as
the stair, with its posts at the stair's sides.

## Guarding

### Guard a balcony or terrace

Pick a floor, balcony or flat roof that is walked on, and click **Guard Edges**. A railing goes
along every edge that drops too far to the floor or ground below, as high as its rules ask
there, set 50 in from the edge:

| Rules | Guarded where it drops more than |
|---|---|
| A dwelling | 600 |
| Another building | 380 |
| IRC | 30 in, anywhere within 36 in out from the edge (R312.1.1) |

The edges against walls, those a floor carries on from, and where a stair comes up onto it are
left open, and it says so.

Its Properties show its **Edge Guarding**: how much of its edge drops with nothing there. A
flat roof is asked for it only where it is walked on: a stair or a door onto it, a storey
standing on it, or a railing on it. One reached for its upkeep only is not asked to be guarded
(Approved Document K, 3.4).

### Guarding measured from the floor

A railing's height is checked over the floor it guards (**Height Above the Floor Guarded**), not
over what it stands on. Drawn along a parapet or a dwarf wall, it stands on the wall's top and
the wall's height counts: 600 of railing on a 500 parapet is 1100. On a retaining wall, the
ground it holds back is level with its top, so only the railing counts.

The gap at each open end, to the wall or the railing it stops short of, is checked for the
100 mm sphere too. **Guard Edges** brings its ends tight to the walls they meet.

### Glass, windows and doors as guarding

Doors, windows and curtain walls say their **Guarding** in Properties where they stand over a
drop: the greater drop either side of the wall, so it does not matter which way round it was
drawn.

- **A door onto nothing** wants guarding across it, 1100 high from the floor. Pick it and click
  **Juliet Balcony**: a railing goes across it, in front of the wall, from its sill, measured
  from the floor inside.
- **A window whose sill is under 800** wants guarding across it to 800 where it opens, or a
  restrictor. A fixed one's glass is the guarding, and is to be laminated (Approved Document K,
  BS 6180).
- **A curtain wall over a drop** has its glass below 800 laminated, or a rail across it. An
  empty bay in one, or a door, is guarded like a door.
- Under the IRC, a window that opens less than 24 in above the floor and 72 in over the ground
  outside wants an opening control device (R312.2).

A roof just outside a window is what it drops to.

## Railing types

### The template's railings

- **Guard 1100 - Steel Balusters**, **Guard 900 - Timber Balusters**
- **Guard 1100 - Glass Panel**, **Guard 1100 - Frameless Glass**, **Guard 1100 - Glass with
  Handrail**
- **Guard 1100 - Steel Rails**, **Guard 1100 - Steel Mesh**, **Guard 1100 - Stainless Cables**
- **Juliet 1100 - Glass**, across a door onto nothing
- **Guard 36 in** (the IRC's height) and **Guard 42 in** (the IBC's)
- three fences, guarding no drop

Each type sets its height, its top rail (round, a capping, or none), its post size and
spacing, its balusters, the gap under it, its glass, panels and materials.

### Railing details

On the type:

| Setting | |
|---|---|
| **Infill** | Balusters; glass between posts; **frameless glass** (panes in a base channel, with no posts, the **Gap Between Panes**, with or without a **Top Rail**); solid **panels**; **mesh**; rails or **cables** along. |
| **Laminated Glass** | Toughened glass on its own falls out when it breaks, so frameless glass with nothing along its top must be laminated (BS 6180, 8.5.2). The IBC asks for laminated glass in any guard. |
| **Intermediate Rails** | Rails across it. |
| **Handrail** | Along its left, right or both sides, at its **Handrail Height**, on brackets clear of the posts or the glass. Its ends are stopped on the post, cut, run on, **returned to the wall** ahead, or taken **down to the floor**. |
| **Use** | A **Fence** guards no drop, and is held to none of these rules: close-boarded, picket or mesh, following the ground. |

### Loads

Each type carries the **Line Load** and **Point Load** it is made for, checked against what its
place asks:

| Where | Load |
|---|---|
| Inside a home | 0.36 kN/m (BS EN 1991-1-1, UK National Annex) |
| Round a home's balconies and roofs | 0.74 kN/m |
| Where people gather | 1.5 kN/m |
| IRC | 200 lb at a point |
| IBC | 50 lb/ft |

## Checks

### Check a railing

A railing is checked for:

- its **height** where it is, by Approved Document K's Diagram 3.1: in a dwelling, 900 at a
  floor's edge inside and 1100 round a balcony or a roof; 1100 in any other building; 36 in
  under the IRC and 42 in under the IBC;
- **gaps** a child's head goes through: 100, or 4 in;
- in a home, **rails along it** that a child could climb. Rails, cables and intermediate rails in
  a home are said to be climbable (Approved Document K).

### Railings in schedules and IFC

Railings show in plan, 3D and section, are listed in the **Railing Schedule**, and are exported
as an IfcRailing (BALUSTRADE) with Pset_RailingCommon.

## See also

- [Stairs](/architecture/stairs/), and their own handrails and balustrades
- [Ramps](/architecture/ramps/)
- [Doors and windows](/architecture/doors-and-windows/)
