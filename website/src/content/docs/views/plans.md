---
title: "Plans"
description: "Scale and detail, reflected ceiling plans, where a plan is cut, crop regions and scope boxes."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Scale and detail, reflected ceiling plans, where a plan is cut, crop regions and scope boxes. 5 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Set a plan's scale or detail

The bar under the plan: scale, detail level, storey below. With nothing selected, Properties shows the same.

## Reflected ceiling plans

Project Browser → **Ceiling Plans**: each storey's ceiling plan, how many ceilings it has beside it, titled **Ground Floor Ceiling Plan**. It is the storey seen looking up from 2300 over its floor – over the doors' heads, under the ceilings – the same way round as its floor plan: every ceiling drawn solid with its tile grid set out over it, square to its longest side and from its middle each way so the tiles cut at the edges are at least half a tile and alike, stopped at its holes, and labelled with its type mark and the height of its underside (**C4 2700 AFFL**); the walls reaching up past the cut, whole over the doors; the lights, detectors, sprinklers and grilles hung from the ceilings, and whatever is fixed over the cut or reaches up through it – an exit sign, a tall cupboard.

Floors, stairs, furniture, the site and the pipes and ducts run over the ceiling are left out. It has its own scale, filters and template, and **Place** offers it on a sheet (**Ceiling Plan: Ground Floor**) for each storey with ceilings. The library's mineral fibre and acoustic tiles are 600 square on their grid; a project saved before is set out so once as it opens.

## Where a plan is cut

Properties, with nothing selected, on any plan → **Cut Plane**: how high over its floor the plan cuts – 1200 for a floor plan, 2300 for a ceiling plan, unless set. It is the view's own: raising the ground floor plan's to 2000 to cut through a row of high windows leaves the other plans as they were; a callout is cut where its plan is.

Walls, curtain walls, stairs, ramps, flues, studs and linked models are cut there, and a door or window only where the cut goes through it – one the cut is under is drawn dashed across the wall, as a high window is in a floor plan, and one the cut is over is not drawn, as a door is in a ceiling plan; the wall is cut whole across either.

A plan is cut at least 100 over its floor and under the storey above: anything else is refused and says why. Undo takes it back; it is saved with the project.

## Crop a plan

Properties, with nothing selected, on any plan → **Crop View** on: the plan is cropped round all it shows, its crop box dashed round it. Click the box's edge to pick it, then drag a corner or the middle of a side to crop the plan larger or smaller – never under a metre each way; each drag is one step to undo. Only what is inside is drawn, picked or taken by a band, and on a sheet the plan's viewport is the box at the plan's scale, so the west wing of a long building fits where the whole would not.

**Crop Region Visible** off hides the box on screen (it is never printed); **Crop View** off shows the whole storey again and keeps the box for when it is turned back on. Floor, ceiling, services and area plans each have a crop of their own. A plan exported to DWG or DXF is cut to its crop too. Saved with the project.

## Scope boxes

View tab → **Scope Box**, click two corners of a box over part of the building: it stands on the storey it is drawn on and reaches up through every storey over it, drawn dashed with its name on each of their plans (on screen only). Then, on any plan of a storey it reaches, Properties → **Scope Box**: pick it, and the plan is cropped to the box.

Set every storey's plan of a wing to the same box and they are all cropped alike: move the box, or pick it and drag its corners, and every plan set to it is cropped again with it. Its **Height** in Properties says how far up it reaches, **Levels** which storeys that is, and **Views Cropped to It** how many plans use it.

Set a plan's Scope Box back to **None**, or delete the box, and the plan keeps its crop where the box was. Undo takes back each step; saved with the project.
