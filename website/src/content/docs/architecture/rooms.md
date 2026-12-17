---
title: Rooms
description: "Rooms, where they are parted without a wall, and whether they are big enough."
sidebar:
  order: 5
---

A **room** is not drawn. You click inside a space, and the room is whatever the walls round
that point enclose. Its area, perimeter and volume come from those walls, and follow them
when they move. Rooms carry the name, number, department and occupancy that schedules,
colour fills and the regulation checks read.

## Placing rooms

### Place a room

1. Press `R`, or click **Room** on the Architecture tab.
2. Click inside a space closed by walls.
3. Click the next space, and so on. Press `Esc` to stop.

Each new room is called **Room** and numbered in order: 001, 002, 003. The status bar says
its area as it is placed. Clicking a space that is not closed says so ("That point is not
enclosed by walls"), and clicking one that already has a room selects that room instead.

### Name and number a room

Select the room and type its **Name** and **Number** in Properties. Set its **Department**,
**Dwelling** (Flat 3, say) and **Occupancy** there too; schedules, colour fills and the
regulation checks all read them.

### Part rooms where there is no wall

A kitchen open to the living room, an alcove, or an open office along a corridor can be a
room of its own, with its own area:

1. Architecture tab → **Separator**.
2. Click where the room separator starts, then where it ends. The next one starts where the
   last ended.
3. Press `Esc` to stop.

Rooms are bounded by a separator as by a wall, with no thickness to take off. It is drawn
thin on the plan and nowhere else. Select it to drag its ends, or to move, rotate, mirror,
copy or delete it.

## What a room knows

### Its sizes

Select a room to read, in Properties:

| Property | What it is |
|---|---|
| **Area** | The floor inside its walls. |
| **Perimeter** | Round its walls. |
| **Volume** | Its floor times its height, following a sloping roof over it. |
| **Upper Limit** | The height it goes up to where nothing is over it. |
| **Enclosed** | Whether the walls close round it. A room that is not enclosed has no area. |

A column standing in a room is **Room Bounding** to start with: its area comes out of the
room's.

### Rooms under roofs

A room is as tall, at each point, as the lowest thing over it: a ceiling, the underside of
the floor above, or a sloping roof. Its **Upper Limit** counts only where nothing is over
it. A flat roof the room stands on is under it, not over it.

Its **Volume** follows the slope, and Properties (and room schedules) give:

| Property | What it is |
|---|---|
| **Headroom (lowest)** and **(highest)** | The lowest and highest headroom in the room. |
| **Area over 1.5 m Headroom** | The area that counts, as surveyors measure it (RICS): floor under 1.5 m of headroom is left out. |
| **Area over 2.3 m Headroom** | The area with full headroom. |
| **Space Standard** | Whether 2.3 m covers the three quarters of the room the Nationally Described Space Standard wants. |

In plan, a dashed **1.5 m headroom** line shows where the floor stops counting under a
sloping roof.

## Is the bedroom big enough

A room with a bed in it shows **Bedroom Size** in Properties, for example "Double bedroom:
10.9 m², 3.20 m wide - 0.6 m² too small".

The beds in it say what kind of bedroom it is:

- a double bed, or two singles, make it a double or twin (a bunk bed counts as two);
- one single bed makes it a single;
- the room with the principal bed is the principal bedroom.

Its width is measured across it at its narrowest. It is checked against:

| Rules | Single | Double or twin | Principal bedroom |
|---|---|---|---|
| **Nationally Described Space Standard**, under Approved Document M4(2) | 7.5 m², 2.15 m wide | 11.5 m², 2.55 m wide | 11.5 m², 2.75 m wide |
| **Approved Document M4(3)** (3.35) | 8.5 m², 2.4 m wide | 12.5 m², 3 m wide | 13.5 m², 3 m wide |
| **IRC** or **ADA** (R304) | 70 sq ft (6.5 m²), 7 ft (2134 mm) across | the same | the same |

In a hotel, motel or hall of residence, every room with a bed also shows **Bedroom
(Approved Document M Volume 2)**: see [Hotel
bedrooms](/regulations/other-buildings/#hotel-bedrooms).

## See also

- [Colour the rooms](/views/rooms-and-areas/#colour-the-rooms), by name, department,
  occupancy, dwelling or area
- [Walls](/architecture/walls/), including **Place by Room** to line every face of a room
- [A room's view out](/visualise/people-and-daylight/#a-rooms-view-out), by BS EN 17037
- [Regulations and checks](/regulations/), for escape, daylight, and the rules for rooms in
  buildings other than homes
