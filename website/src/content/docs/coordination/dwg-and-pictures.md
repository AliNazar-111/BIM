---
title: "DWG, DXF and pictures"
description: "Export and import DWG and DXF, and work over maps and aerial photographs."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Export and import DWG and DXF, and work over maps and aerial photographs. 7 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Export a plan as DWG or DXF

File → **Export Plan to DWG or DXF...**, or **Plan DWG** on the Manage tab: the plan shown, at full size in millimetres, as it is drawn – lines as polylines with their lineweights and dashes, walls' cut layers as solid hatches, text as text at the size it prints at the plan's scale – as a DWG (AutoCAD 2018, AC1032) or a DXF, by the extension picked.

Each element goes on the layer the US National CAD Standard's guidelines (AIA) name for its kind: walls `A-WALL`, doors `A-DOOR`, windows `A-GLAZ`, curtain walls `A-GLAZ-CWMG`, floors `A-FLOR`, stairs `A-FLOR-STRS`, roofs `A-ROOF`, columns `A-COLS`/`S-COLS`, beams `S-BEAM`, grids `S-GRID`, furniture `A-FURN`, rooms `A-AREA` and their names `A-AREA-IDEN`, dimensions `A-ANNO-DIMS`, notes and tags `A-ANNO-TEXT`, revision clouds `A-ANNO-REVS`, fittings `P-FIXT`, cold and hot water `P-DOMW-CWTR`/`P-DOMW-HWTR`, drains `P-SANR-PIPE`, heating pipes `M-HYDR-PIPE`, ducts `M-HVAC-DUCT`, lights `E-LITE`, sockets `E-POWR`, the ground `C-TOPO`; each in its own colour, by its layer where they agree; its fills on the `-PATT` layer beside it, so the poché can be turned off in CAD without losing its outlines.

Lines drawn open – a door's swing, a revision cloud's arcs, a section's edges – are written as well as closed ones (they had been left out of DXF and PDF exports)

## Export a sheet as DWG or DXF

**Export DWG** on the sheet bar, or File → **Export This Sheet to DWG or DXF...**: the sheet at paper size in millimetres – border, title block (`G-ANNO-TTLB`), schedules and every view on it, each cut to its frame as on the sheet, its plans on their layers. A pale fill behind a label is left out, so nothing is hidden on a dark CAD screen.

## Work over a DWG or DXF

Manage → **Import CAD**, or File → **Import DWG or DXF...**: a drawing from AutoCAD R14 (AC1014) to 2018 and on – a surveyor's site plan, a consultant's layout, an existing building's plans – brought onto the storey shown. Its model space comes in as drawn: lines, polylines with their bulges as the arcs they are, arcs, circles, ellipses and splines, solids by their outlines, leaders, text and multiline text; blocks put in where they are inserted – turned, scaled, mirrored and arrayed, blocks within blocks, layer 0 and by-block colours taking their insert's – and dimensions as their blocks draw them; hatches, images and 3D solids are left out and counted.

Its units are taken from the file (unitless as millimetres) and can be changed in its Properties (**Drawing Units**: millimetres, centimetres, metres, inches, feet), with its **Rotation**; its layers switched off or frozen in the file start hidden. It is set origin to origin, or – set out more than a kilometre from the origin, a site on the national grid – with its middle at the middle of the view, its coordinates kept to the millimetre.

It is drawn over the floors and rooms and under the walls, faded to grey, or in its own colours with **Halftone** off (AutoCAD's white and black as the plan's own ink); its text where it is big enough to read. Picked by its lines, moved, turned, scaled, copied, pinned and deleted as anything else; double-click it for its layers, ticked to show, as one step to undo.

The drawing tools snap to its ends and corners, and along its lines where nothing else is near, so walls can be traced over it; a plan exported over it carries it on its own layers prefixed `X-`. Imported, it is kept in the project as it was read; linked (below), it is read again from its file. It is not built, scheduled or exported to IFC.

## Work over a picture: a map or an aerial photograph

Manage → **Import Image**, or File → **Import Image...**: a PNG or JPEG brought under the storey shown, its middle at the middle of the view, 10 mm a pixel to start with, drawn under everything – the ground included – faded so the model stands out (untick **Halftone** to see it as it is). **Scale Image**: click two points on it a known distance apart – the ends of its scale bar, a building's front – and give the distance; it is scaled about the first, one step to undo.

Or type its **Width**. It moves, turns and scales with the Modify tools, is picked by clicking in it where nothing else is – **Pin** it so a click there does not move it – and is kept in the project as the file came. Under a location plan, it is the map the plan is drawn over.

## Put a map where the grid says, crop it, link it

A picture with a **world file** beside it – site.pgw for site.png, photo.jgw for photo.jpg, or site.wld – is put where that says as it is imported: in metres on the grid the project is set out on by its survey point. A project with no survey point, whose map would land more than 10 km off, has its survey point set from the map's middle, to the metre, with the import (one step to undo).

A world file in degrees of latitude and longitude, or one that stretches, skews or mirrors the picture, is not taken, and said. On a picked picture's tab: **Place by World File...** for one imported without it, **Save World File...** to write where it lies here for a GIS to place it the same, **Crop Image** – click two opposite corners of the part to keep – and **Uncrop**.

**Link Image...** (File menu, or Manage Links) links a picture instead of keeping it: its pixels are read from its file as the project opens and are not saved in the project; Manage Links lists it, says when its file has changed, and **Reload** or **Reload From...** reads it again, its crop kept inside it. A linked picture whose file is not found is drawn as its dashed outline, crossed.

## A map round the building in 3D

A picture under a plan lies on its storey in the 3D view – a site map, an aerial photograph round the building – its part shown, a little under the storey so a floor covers it where it stands, in its own colours, a little faded where it is drawn faded on the plan. **Pictures** among the 3D view's Show ticks takes them away and back.

It is drawn by the view: a picture is not built, so it is not clashed, lit for daylight or written to IFC.

## Link a DWG or DXF

Manage → **Link DWG**, or **Link DWG...** in Manage Links: the drawing brought onto the storey shown and worked over as an imported one is, but linked to its file – read again from it each time the project opens, a copy kept in the project drawn where the file is not found (where it was, or beside the project). While the project is open its file is looked at every few seconds; written since it was read, it is said in the status bar and shown red in Manage Links, to be reloaded there – **Reload** from the same file or **Reload From...** another, its next issue, as one step to undo – keeping its place, turn, units and the layers switched off. Its Properties say whether it is **Linked** or imported.
