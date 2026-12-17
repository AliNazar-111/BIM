---
title: "Massing and planning"
description: "Block out a building as a mass, the property line, planning drawings and where the site is on the earth."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Block out a building as a mass, the property line, planning drawings and where the site is on the earth. 7 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Where it is on the earth

With nothing picked, Properties gives the project's **Project Name**, **Project Number**, **Client Name** and **Project Address** to change after it is made – the address in lines between commas, the postcode or ZIP last – and where it is: **Site Latitude** and **Site Longitude** (degrees, or with N, S, E or W after; south and west negative), the **Map Coordinate System** it is set out on by its EPSG code – an English project starts on British National Grid, EPSG:27700 – the **Survey Point Easting** and **Northing**, metres, where the model's origin is on that grid (shown from a model brought from the grid, or a world file's map, where none is typed), **True North**, **Grid North** where the grid's north is not taken as true north's, and the **Site Altitude**.

A **Georeference** line says what is missing, or the grid, the origin on it, how high its 0 is above datum and grid north – and, on British National Grid or a UTM zone, how far grid north is from true north at the site (1.5° east in London). The IFC4 it writes carries all of it: true north as it lies on the plan, the site's reference latitude, longitude and elevation, the address as a postal address on the site and the building, and an **IfcMapConversion** to an **IfcProjectedCRS** – British National Grid named with OSGB36 and Ordnance Datum Newlyn – the model still placed at its survey offset as before; IFC2x3, which has no map conversion, the same as the ePSet_MapConversion and ePSet_ProjectedCRS property sets on the site.

Opening an IFC reads them back, from either. A linked model put by survey point, and a map put by its world file, are set out on the grid turned by grid north, where they were laid square to the plan.

## Block out a building as a mass

Site tab → **Mass**. On the option bar choose how its footprint is drawn – **Box** (two corners), **Circle** (its centre, then a point on it) or **Outline** (click its corners round, the first again to close) – its **Top** (**Flat**; **Tapered**, to a **Top Scale** of its footprint, 0 to a point; or **Gable**, **Hip** or **Shed** at a **Pitch**) and its **Height**, to its top or to its eaves under a sloping top.

It is drawn see-through, purple, in plan and 3D, and cut in section. Select it to change any of that in Properties, with its **Base Offset** – or by its handles in plan: drag a corner, or a "+" midway along a side to add one, or a round one's radius; in 3D the arrow on top raises it or brings it down, each drag one step to undo; it shows its **Gross Volume**, **Gross Surface Area** and – with **Mass Floors** on (Properties, or **Mass Floors** on the ribbon) – its mass floors at every level it rises through, drawn in plan, and its **Gross Floor Area** over them. Moved, turned, mirrored, copied and deleted like anything else; saved.

## Make a building from a mass's faces

Site tab → **Model by Face**. **Wall by Face**: pick the wall type, click a side of a mass in plan or a face of it in 3D – a wall stands on it, its outside face on the face of the mass, as high as the mass: leaning in at the mass's angle on a tapered mass, its top shaped to the gable at a gable end, a pair of half-round walls round a cylinder (a mass tapered to a point carries no walls).

**Curtain System by Face**: a curtain wall of the chosen type on an upright side, stopping at the eaves. **Floor by Face**: pick the floor type, click the mass – a floor at each of its mass floors, the mass's footprint at that height (cut under a sloping top); with no mass floors it is given one at every level first. **Roof by Face**: pick the roof type, click the mass – its top made a roof at its height: flat on a flat or tapered mass, pitched up every side to its top or point on a tapered one, a cone on a round one, and as its top slopes on a gable, hip or shed. Each click is one step to undo.

## Bring the building back to a changed mass

Change the mass – its height, top, pitch, outline, or move it – then select it and **Update to Face** (ribbon, when a mass is selected): every wall, curtain wall, floor and roof made from its faces is brought back to them, in one step to undo; what has been deleted since is left out. **Elements Made by Face** in its Properties counts them.

## Draw the property line

Site tab → **Property Line**: click the plot's corners. Each side's length and bearing – "25.00 m  N 45°00' E" – is written along it, chained; its **Area**, **Perimeter** and how much of the plot the building covers – to the outside of its walls on its lowest storey, with or without a floor drawn – are in Properties. Give it a **Setback** (on the option bar, or in Properties) and it is drawn dashed inside, and the building is checked to be behind it – and not over the line at all.

## Planning drawings

Site tab → **Planning Drawings**: pick the property line round the application site – edged in red – and any other land the applicant owns, edged in blue (or set **Planning Edge** in a property line's Properties); the scales; and the map's copyright line. **Make Drawings** puts a location plan at 1:1250 (or 1:2500) on an A4 sheet and a block plan at 1:500 (or 1:200) on an A3, each a view of the ground floor cropped round the site drawing only what such a plan shows – the map under it, the buildings, the boundaries, the ground – with a north point turned to true north, a scale bar and the credit line; **Update Drawings** brings them back up to date.

What they are asked for (the Development Management Procedure Order 2015 art. 7 and the Planning Portal's guidance) is ticked or crossed: one red line, blue kept off it, the scales, the whole site taken in, a map under the location plan – Ordnance Survey mapping, bought as DWG or DXF from a reseller and imported – and its credit; that the red line runs out to the road is left to check by eye. In a US project: a vicinity map and a site plan.

## Keep fire from spreading over the boundary

With a property line drawn, each side of the building – its outside walls, grouped by the way they face – is measured to its **relevant boundary**: the one in front of it, parallel or at 80° at most, not one it runs square to (Approved Document B Diagram 11.2, Volume 2 Diagram 13.2). Its **unprotected area** is its windows and doors that stand less than the building's fire period (Table B2), all of a curtain wall, and **half of a wall faced in anything worse than class B-s3, d2** more than 1 mm thick – cedar siding, a log wall (11.7, 13.7, Diagram 13.4); a protected stairway's windows are left out (11.10, 13.10), and small areas Diagram 11.5 and 13.5 let go – 1 m² at most within a metre square, 4 m from the next, or 0.1 m², 1.5 m from the next.

A wall less than 1 m from the boundary has only such small areas and stands the building's period from both sides (11.8, 13.8, Table B1 item 5a). Further off, **Method 1** for a house or block of flats – or a hotel or hostel – of three storeys at most and 24 m long: 5.6 m² a side 1 m from the boundary, 12 at 2 m, 18 at 3, 24 at 4, 30 at 5, any amount at 6 m or more (Diagram 11.7, 13.7).

**Method 2** for anything else 10 m high at most: the unprotected area as a share of the rectangle enclosing it, interpolated in Table 11.1 or 13.1 – 8% at 1 m to 100% at 12.5 m for homes, offices and places of assembly, 4% at 1 m to 100% at 25 m for shops, factories and storage, an open-sided car park the first column.

Taller, neither applies and the property line says BR 187. A wall that falls short says so in **Regulations** and is drawn red with the clearances; the property line's **Space Separation** says the method and every side – "South 7.5 m: 7.2 m² open, 65% of its rectangle, 60.3% allowed". With **Sprinklers Throughout** ticked in the plan's Properties, a side may have twice as much, or what it would have twice as far from the boundary, whichever is more (11.21, 13.22).

Not done: notional boundaries between buildings on one site, canopies, roofs steeper than 70°, portal frames, compartments taken one at a time, atria. Under the **IRC** (R302.1) a wall is measured square out to the lot line it faces – not one it runs square to (exception 1): less than 5 ft from it, the wall is rated 1 hour from both sides; less than 3 ft, it has no windows or doors; between 3 and 5 ft, they are 25% of its area at most (Table R302.1(1)).

Sprinklered throughout, a wall less than 3 ft from the line is rated 1 hour from the outside, has no openings, and beyond 3 ft any number (Table R302.1(2)). The property line then shows each side in feet: "East 4.9 ft: 1-hour walls, openings up to 25%"
