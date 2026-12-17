---
title: "People and daylight"
description: "Walk as someone, what a person sees, the view out, daylight and sunlight."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Walk as someone, what a person sees, the view out, daylight and sunlight. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Walk as someone

3D view → the **Walk as** picker beside **Walk**: **an adult** (eyes at 1750), **a child** (1100) or **a wheelchair user** – eyes at 1200, as BS EN 17037 has a seated eye (BS 8300 gives 960 to 1250), 700 wide, stopped by any step up or down over 15 mm (1/2 in under US codes, ADA 303), by anything steeper than 1:12 and by any doorway narrower than they are.

Where they are stopped, the status line says why – "A step up of 150 mm: a wheelchair user cannot get up it – Approved Document M allows a threshold of 15 mm at most. A ramp, or a level threshold, is needed."

## Walk as a person in the model

Select a person (Architecture → Component → Person – Adult, Child or Wheelchair User) → **Walk As Them** on the Person panel: the 3D view from their own eyes – 0.93 of their height up, a wheelchair user's at 1200 – walked as they can walk. They go where you go: when you stop (Esc), they are left standing there, facing the way you faced, on whichever storey you got to – one step to undo.

## What a person sees

Select a person: the plan shades the area they can see from their eyes, out to 30 m – stopped by walls, columns, closed doors and anything as tall as their eyes, not by glass or an open door. Properties: **Eye Height**; **What They See** – the area in sight, the rooms whose middles they can see, and the doors and windows; **View Out (BS EN 17037)** from where they stand.

## A room's view out

Every room's Properties: **View Out (BS EN 17037)**, seated (eye at 1.2 m) in its middle: the horizontal angle of the windows seen – its own, in the walls round it – how far the view goes before something outside is in the way, and whether it takes in sky, landscape and ground – lines from the eye over each window's head and sill carried on outside.

Minimum: 14°, 6 m and the landscape; medium: 28°, 20 m and two layers; high: 54°, 50 m and all three; the view's level the lowest the three reach. A living room – a sofa in it, or named living, lounge or sitting room – is checked for its principal window's glass starting no higher than 850 above the floor, to be seen out of sitting down (Approved Document M, M4(2) 2.24), or as low as guarding allows.

## Daylight and sunlight

Systems → **Daylight**: every habitable room's daylight by BS EN 17037, worked out as the model stands. Its **daylight factors** are traced under the overcast sky through the model from a grid 0.85 m over the floor and 0.3 m in from the walls – through the glass, off the walls, floor and ceiling at their colours, off the ground and what stands round the house – and the factor half the room reaches and the one 95% of it does are set against the standard's minimum, medium and high levels and, in England, the UK annex's target for the room: **100 lux in a bedroom, 150 in a living room, 200 in a kitchen** over half of it (0.7%, 1.1% and 1.4% with London's 14,100 lux outside).

Its **hours of sun** are counted on 21 March – or another day to 1 February – every five minutes at the middle of each window – a window in a wall, a roof window or rooflight over the room, and each face of sloped glazing over it, the point just under its glass: 1.5 hours is the minimum, 3 medium, 4 high, and a home is asked one habitable room, the main living room preferably, with 1.5.

The plan is coloured over each room by its daylight factor, dark blue to orange; pick a room in the list to select it. **Quality** trades speed for less noise; **Light outside** sets the site's own median diffuse illuminance – a US project, which Table A.3 has no city for, is worked with London's until it is set.

## Sun in gardens

The **Daylight** window works out the gardens and amenity areas too: every lawn and planting bed on the ground – and any region ticked **Amenity Space (BRE 209)** in its Properties, a patio say – gridded every 500 mm, the sun counted every five minutes on the day sunlight is counted (21 March) from sunrise, through the model as it will stand.

Each is to have half its area at least in two hours of sun or more (BRE 209, 3.3); one that is there already – its phase Existing – while new work goes up beside it is not to be left with less than 0.8 times the sunny area it had, worked out again with only what exists. **On plan** shows each point yellow with two hours or more, grey with less.
