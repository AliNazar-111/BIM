---
title: "The ground"
description: "Model and grade the ground, read heights, and put in trees, cars and people."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Model and grade the ground, read heights, and put in trees, cars and people. 14 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Put in cars, people and trees

`Component` tool: **Car – Hatchback** and **Car – Estate** (wheels with hubs, windows, roof, lights; 4100 and 4700 long, inside a 2400 x 4800 parking bay), **Person – Adult** and **Person – Child** for scale, **Tree – Small**, **Tree – Large** (6 m across, 9 m high), **Conifer – 7 m** and **Shrub – 1200**. Trees have bark-coloured trunks and rounded canopies, and are round in plan, the conifer with radiating branches. Cars and people cost nothing in a schedule.

## Model the ground

Site tab → **Toposurface**: click where each spot level goes, at the **Elevation** on the option bar – three make the ground, each after adds to it – the Elevation measured from the level, so a garden 450 below the ground floor is -450 – and set its **Lowest Point** or **Highest Point** in Properties to move the whole of it up or down, its shape kept – or **Import Points...** from a file of x, y and height on each line (millimetres or metres; where two fall on the same place, the higher is kept).

It is drawn between its points as Delaunay triangles; in plan with contours at its **Contour Interval**, every fifth heavier and labelled; in 3D with sides down below its lowest point, and cut away under the floors of its storey as a building pad. An outside stair stands on it where it slopes, laid out from there; a railing on it follows it, as a fence does; a balcony's or deck's drop is measured down to it.

It is checked against the walls: the ground 150 below the floor for the damp-proof course (Approved Document C), and under the IRC 6 in of foundation above it and the ground falling 6 in in the first 10 ft. Exported as an IfcGeographicElement (TERRAIN)

## Reshape by handles

Pick a railing, a beam, the ground, a region or a joist layout and drag its handles, in plan or in 3D: a railing's corners, and a **+** midway along each length to add one; a beam's ends, and in 3D an arrow over each to raise it and slope it; the ground's spot levels, moved in plan and raised in 3D by an arrow 300 over each; a region's or a joist layout's corners and **+**s.

A corner dropped on the next is taken out, as a spot level dropped on another is – that one only: spot levels close together in a survey stay. What is pinned is not reshaped, and a drag snaps to what is round it, not to where it was. Each drag is one step to undo.

## Lay the ground out

Site tab → **Region**: click the corners of a region of the ground – **Lawn**, **Path**, **Paving**, **Gravel**, **Planting** – or tick **Path** and click along a path's middle, so wide. It lies on the ground in its own colour, its **Steepest Gradient** shown; a path or paving that is the **Approach to Entrance** is checked as Approved Document M has it – 1:20 gently sloping, a ramp at 1:15 over 10 m or 1:12 over 5 m at most, no steeper without steps – or the ADA's 1:20 and 1:12.

A **retaining wall** – a wall of that function – standing in the ground steps it: held level with the wall's top on the side it holds back, at its foot on the other, nothing under it; heights, contours and 3D all follow, and it says where one holds back more than 600 (30 in) with nothing along its top. A railing drawn along its top stands on it.

**Record Existing**, with the ground picked, keeps the ground as it is; grade it after, and its **Cut** and **Fill** are measured from that, its old contours dashed – and always the dig under the building, down to the underside of its ground floor. A path drawn along its middle keeps that line and its **Path Width** (change it in Properties and the path is laid again that wide), and shows its **Path Length** and **Steepest Cross-fall**.

As an approach to a door it is checked for its width – 900 (Approved Document M M4(2) 2.9b), 1200 for a wheelchair user (M4(3) 3.9b), 36 in under the ADA (403.5.1) – its fall across it, 1 in 40 at most (1.6; 1:48 under the ADA, 403.3), and for a wheelchair user a level place 1500 square to pass at every 10 m (3.9d), which paving 1500 square laid against it gives.

The door an approach comes to wants a **level landing** outside it, 1200 square (M4(2) 2.20a) or 1500 square (M4(3) 3.22a), no steeper than 1:60, and **covered** 900 wide and 600 deep (1200 by 1200 for a wheelchair user) – a canopy or porch roof over it: the door says so in **Regulations**

## Put the ground round the building

Site tab → **Around Building**: level ground 15 m out on every side of the building on the storey shown, at the **Elevation** on the Toposurface option bar – **-150** to start with, 150 under the floor, so the damp-proof course is clear (Approved Document C). The Toposurface tool warns as you click when a spot level is within 150 of the floor.

Then shape it with spot levels, pads and regions. To move all of it up or down later, pick it and set its **Lowest Point** or **Highest Point**

## Grade a pad

Site tab → **Pad**: click the corners of a patio, a drive, a terrace, level ground for a shed. The ground is cut down or made up to its **Height** (from the level; -150 to start) and **battered** back to the ground round it at **1 in** so many – 2 for earth, 3 for a slope to mow – or held sheer by a wall (**0**), as Revit's building pad and a pad within grade limits do.

Give it a **Fall** (1 in so many) and the way it **Falls Toward** in Properties. What is dug out and made up is counted in the ground's **Cut** and **Fill**; it is drawn in plan in its surface with **PAD -0.150** and a fall arrow, in 3D in its own surface, scheduled (**Pad Schedule**) and exported to IFC. Against the house it is checked: kept 150 under the damp-proof course (6 in under the IRC), falling away from the walls and never toward them – under the US codes 2% at least within 10 ft (IRC R401.3, IBC 1804.4) – and a batter steeper than 1 in 1 is said to want a retaining wall.

## Raise or sink a region

A region's **Raised By** in Properties lifts it over the ground – a planting bed – or, minus, sinks it – a sunken patio – with its sides in 3D; what stands on it stands on it. The **Landscape Schedule** lists the regions by what they are laid as, with their areas, for the landscape's quantities. A lawn steeper than 1 in 3 is said to be too steep to mow.

## Trees, cars and people on the ground

A component standing outside – not on a floor – stands on the ground where it is, following it, as planting does; in a raised bed, on the bed.

## Trees and shrubs near the building

The template's trees stand at their mature heights with their **Water Demand** and **Stem Diameter** (type settings): **Oak, English** (20 m, high), **Willow, Weeping** (16 m, high), **Poplar, Lombardy** (25 m, high), **Ash** (23 m, moderate), **Beech** (20 m, moderate), **Cherry, Japanese** (9 m, moderate), **Apple** (10 m, moderate), **Birch, Silver** (14 m, low), **Holly** (12 m, low) and **Conifer – Leyland Cypress** (20 m, high), as NHBC Standards' Table 3 sorts them; one of no named species is taken as high.

With **Clearances** on, a tree inside its zone of influence of the building – 1.25 times its mature height for a high water demand tree, 0.75 for moderate, 0.5 for low (NHBC 4.2), where foundations on a shrinkable clay must go deeper – is drawn red with the zone round it, as is a shrub over 1.8 m within 0.75 times its height (Table 6).

A tree whose **Phase Created** is **Existing** – kept on the site – also has its root protection area kept clear of the building: 12 times its stem's diameter, 15 m at most (BS 5837; in the US, its critical root zone, 1 ft for each inch of trunk)

## Parking bays, cars and a wheelchair user

**Parking Bay – 2400 x 4800** (Approved Document M's standard bay, its lines painted on the ground) and **Parking Bay – Accessible 3600 x 6000** (a 2.4 x 4.8 bay with 1.2 m zones beside it and behind it, hatched – M4(3) 3.12); **Parking Space – 9 x 18 ft** and **- Accessible 96 + 60 in** (with its 60 in aisle, ADA 502).

Each is checked: its size; the ground under it – level or gently sloping, 1 in 20 at most (M4(2) 2.12d), an accessible one level, 1 in 60 (M4(3)) or 1 in 48 (ADA 502.4); and an ordinary UK bay capable of widening to 3.3 m – not walled in on both sides (M4(2) 2.12a). **Car – SUV** and **Van – Panel** join the hatchback and estate.

**Person – Wheelchair User** is the UK's reference wheelchair, 700 x 1200 x 1350, sitting in it; **Turning Circle – 1500** and **- 60 in** are discs to try a room with – anything standing in one turns it red (Approved Document M's 1500, the ADA's 60 in, 304.3). People put in for scale are never counted as in a clear space's way. Zoom to Fit takes in a component's whole footprint – a tree's spread, not just its trunk.

## Read heights

Site tab → **Spot Elevation**: click where to read a height. It reads the floor, ramp, pad or ground there and writes it beside a mark – **FFL +0.000**, **GL -0.450**, **PL -0.200** – reading afresh when what is under it changes.

## Colour the ground

On the plan bar, **Ground**: **by slope** – level (1:60), gently sloping (1:20), as steep as a ramp (1:12), steep (to 1:3, mown with care), very steep (to 1:1), steeper than earth stands – **by height** in bands, or **cut and fill** against the ground as it was recorded (red dug out, blue made up). A legend shows in the corner.

## Edit the ground's points

Pick the ground: drag its spot levels in plan, raise them in 3D; right-click one for **Delete Spot Level** (three are kept). A dense survey read in from a points file can be thinned with **Simplify Surface** in Properties, which takes out every spot level the ones round it put within 25 of its height.

## What the ground is checked for

Beside the walls: 150 below the floor (Approved Document C's damp-proof course; 6 in of foundation under the IRC); under the IRC, falling 6 in in the first 10 ft – a hard surface 2% (R401.3, IBC 1804.4); timber framing in a wall clear of it – 8 in under the IRC (R317.1), on the damp-proof course here; and, under the IRC, the building set back from a slope steeper than 1 in 3 – a third of its height from the top of one falling away (40 ft at most), half its height from the foot of one rising (15 ft at most) (R403.1.7).

A basement's floor under the storey the ground is on is dug out to its underside in the **Cut**
