---
title: "Room colours and areas"
description: "Colour schemes, area plans, BOMA and IPMS areas, and the space standard."
sidebar:
  order: 7
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Colour schemes, area plans, BOMA and IPMS areas, and the space standard. 10 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Colour the rooms

On the plan bar, **Rooms: plain** – or **Rooms by name**, **by department**, **by occupancy**, **by dwelling** (Flat 2 before Flat 10) or **by area**: under 5 m², 5 to 10, 10 to 15, 15 to 20, 20 to 30, 30 and over (in a US project 50 to 300 sq ft). Each value has its own colour, the same on every storey; a callout of a plan is coloured on its own. One step to undo.

## Pick the room colours

With the rooms coloured, **Colours...** on the plan bar lists each value with its swatch and colour: type six hex digits over it and press Enter, or **Automatic** to give it back to the scheme. A colour picked is that value's on every view coloured by it and in its legend on a sheet, is kept with the project, and is one step to undo.

## A colour legend on a sheet

A plan whose rooms are coloured puts **Colour Legend – (its title), by (what)** in Place's list. On a sheet it is a table – a swatch, what it stands for, how many rooms on that storey have it and their floor area – drawn afresh from the rooms as they are.

## Area plans

Annotate tab → **Area Plan**, or Project Browser → **Area Plans**: a storey measured as surveyors measure it, from the model as it stands, by the RICS Code of Measuring Practice (6th edition). **Gross External Area** is measured to the outside faces of the walls round it and the middle of a party wall. **Gross Internal Area** is measured to their inside faces, taking in the walls between the rooms, stairwells and the floor under 1.5 m of headroom (stated beside it).

**Net Internal Area** is measured by the rooms: toilets and bathrooms, plant, stairwells, lifts, parking and floor under 1.5 m are left out, and the non-structural partitions between the rooms that count are put in. A void over the storey below – a hole in its floor that no stair comes up through – is left out, measured at its base; so is a courtyard the outside walls close round, open to the sky, and a home's garden store, greenhouse or fuel store, found by its room's name.

The outline is traced round whatever walls close the building, whatever they are typed as. In a US project the **Gross Area** and the **Finished Area** by ANSI Z765-2021: to the outside faces, with garages, porches and unfinished space left out (by their rooms' names, their walls left in), openings to the floor below, a room with less than half of it 7 ft high, and floor under 5 ft; each storey above grade or below it – any of it below the ground round it – to the whole square foot.

The plan shows the outline filled and edged in the scheme's colour, what is left out hatched with why, and the storey's area; Properties, the status bar and the browser say it too.

## An area schedule on a sheet

Place lists each storey's area plan (**GIA Area Plan: Ground Floor**) and each scheme's **Area Schedule**: each storey, its area, what is left out and stated, and the total – a US home's finished area above grade and below it apart, with subtotals – and under it the code it is measured by, as the RICS asks of any area given; a storey split by hand lists its areas under it.

## Split an area plan by hand

On an area plan, Annotate tab → **Area Boundary**: click where a boundary starts and where it ends – or tick **Pick Walls** and click walls to put one along the middle of each, as a wall between two occupants is measured – a curved wall's along its arc; it follows the wall it was picked from – moved, lengthened, made thicker or bowed – until its end is dragged by hand.

An elliptical or spline wall cannot be picked. Then **Area**: click in each space the boundaries and the storey's outline close round to place an area there, named and numbered on from the last, and measured as the plan measures the storey – to the outside faces on a GEA plan, the inside faces on a GIA or rentable one – with what the scheme leaves out there (a void, a courtyard, a stairwell) taken out.

An area nothing closes round, or one sharing its space with another, says so on the plan, in its Properties and in Warnings. Boundaries and areas belong to the area plan they are drawn on and are drawn there only; they are dragged, copied and kept with the project, and in a DWG on `A-AREA` and `A-AREA-IDEN`

## Rentable area (BOMA 2017)

Annotate tab → **Area Plan** → **Rentable Area (BOMA 2017, IPMS)**: each storey's boundary area measured to the inside faces of its outside walls. Split it by hand and give each area its **Use** on the option bar or in Properties – Office, Retail, Tenant storage, Amenity, Lobby, Plant, Toilets, Corridor, Stair, Lift, Shaft or Parking – and Place offers **Rentable Areas – BOMA 2017 Office**: each storey's boundary area, what is left out (major vertical penetrations – not at the lowest storey they are on, where they stand on a floor – occupant storage and parking), its floor rentable area, what is usable (occupant and building amenity), the building's service (lobby, plant) and the floor's (the rest), and its floor allocation ratio; and under it each occupant – each Office or Retail area – with its rentable area and load factor by Method A (the floor's service shared by what is usable on it, the building's amenity and service across the building) and by Method B (one load factor for the building).

A building is let by one method; both are shown. Worked by ANSI/BOMA Z65.1-2017 (Office) as BOMA's published summaries set its arithmetic out – the standard itself is sold by BOMA and was not seen.

## IPMS component areas

Place offers **Component Areas – IPMS** for a rentable plan: storey by storey IPMS 1 (taken as the gross external area: both are measured to the outside of the outside walls and the middle of one shared with the next building), IPMS 2 (the boundary area), the exclusive areas (IPMS 3.2: each occupant's and tenant storage, listed under its storey), and the component areas of IPMS: All Buildings (IPMSC, 2023) Table 1 – A walls and columns (what IPMS 1 has over IPMS 2), B vertical penetrations (stairs and lifts B1, shafts B2), C technical (plant), D sanitary (toilets), E circulation (lobbies, corridors), F primary (offices, shops), G secondary (tenant storage), H other (amenities, parking, and what no area covers) – which add up to IPMS 1. An area's BOMA category and IPMS component are in its Properties.

## The space standard by GIA

A home's size against the Nationally Described Space Standard (Properties, with nothing selected) is its gross internal area as the area plans measure it, less floor under 1.5 m of headroom unless that is storage (the standard's note 10), not its rooms added up.

## Flats and houses

A room's **Dwelling** in Properties names the flat or house it is in – "Flat 3". The rooms given the same name, whatever its case or spaces, are that dwelling: its floor area their areas together (**Dwelling Area**), its size against the space standard its own (**Dwelling Size (NDSS)**). Rooms given none are a house's, or a block's common parts.

A foul drain counts the dwellings the WCs and other fittings it takes stand in, and carries the flow **Approved Document H** Table 5 gives them – 2.5 l/s from one, 3.5 from five, 4.1 from ten, 4.6 from fifteen, 5.1 from twenty, 5.4 from twenty-five, 5.8 from thirty, on the straight line between – and serving more than one it is a sewer: 100 at least, 150 for more than ten (2.30).

A drain's **Long Section** gives each length's flow and the dwellings it serves. Each dwelling goes out to IFC as an IfcZone of its rooms' spaces, called a dwelling, and comes back from a zone called a dwelling, an apartment or a flat; COBie lists a Zone of each.
