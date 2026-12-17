---
title: "Water"
description: "Draw and size pipes, put in valves, and work out how much water a house uses."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Draw and size pipes, put in valves, and work out how much water a house uses. 8 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Draw pipes

Systems → **Pipe**. Click a fitting's connector – a tap's supply, a stop valve, a boiler's hot water – the end of a pipe, a point along one, or anywhere; then each point it goes through. A run goes level at the **Offset** on the option bar (250 to start: along the walls; 2300 or so in a ceiling's void), rising upright from the fitting it starts at and dropping – or rising – to the fitting or pipe it ends at; clicked straight over where it is, it only rises.

Ending on a point along a pipe tees into it, cutting it there. A run carries what the connector or pipe it starts from carries – or, started anywhere, what **Carries** on the option bar says – and refuses to join one carrying something else. It is on the system of the fitting or pipe it starts or ends at – from a boiler feeding several zones, the zone of what it ends at – and puts a fitting it reaches on that system.

Its type is **Copper – BS EN 1057**, **PE-X**, **Stainless Steel** or **Galvanised Steel** – in a US project **Copper – Type L (ASTM B88)** to start, or **PEX – CTS SDR 9 (ASTM F876)**, in the US's copper tube sizes, 3/8" to 2-1/2", and its drains in **PVC DWV – Schedule 40 (ASTM D2665)**, 1-1/4" to 6"; its **Size** the size of the connector or pipe it starts at, or one picked – and a size its type does not come in, a copper pipe's 22 mm left on one changed to PE-X, is said.

In plan each pipe is a line as wide as it is in its system's colour – cold blue, hot red, heating orange, foul brown, gas yellow – and an upright one its circle, crossed where it drops; faint on the building's own plan and the other disciplines' plans. In 3D a round pipe; cut in sections. Each click is a step to undo; pipes move, turn, mirror and copy – a pipe copied without its system is on none until it is joined to one; a pipe cut where another tees into it keeps its insulation and fire-stopping.

## Pipes and ducts follow what they meet

Move a fitting – drag it, nudge it with the arrow keys, rotate, mirror or scale it – and the pipes and ducts at its connectors go with it: the end at each connector goes where the connector goes, the pipe stretching to it, its other end staying. An upright drop from it – a basin's waste down to a run along the wall – goes whole and stays upright, and the run from its foot stretches after it.

Moved and then set against a wall, the pipes end on its outlets where it is set. Move a pipe or a duct and the ends of those joined to its ends follow it the same way. Change a fitting's **Elevation** or a pipe's offsets in Properties and the same: the ends meeting it follow. A fitting fixed to a wall – a wall-hung basin or WC, a wall cupboard – goes with the wall when it is moved, nudged or mirrored, and its pipes after it. Undo puts every end back where it was.

## Valves on pipes

Systems → **Valve**, then click a pipe: a servicing valve goes on it where you click – in Properties (**Valve**) a stopvalve, a double check valve, a drain-off tap or, on a drain, an anti-flooding valve, and **Distance Along Pipe**. Drag it in plan and it slides along its pipe, one step to undo. It stays on its pipe: moved with it, carried onto the right part when the pipe is cut for a tee, deleted with it; drawn in plan as two triangles point to point across the pipe – open for a servicing valve, filled for a stopvalve, one filled for a double check valve, a spout for a drain-off tap – and in 3D as a barrel on the pipe.

Its **Shuts Off** says which fittings, and which flats, it isolates. Checked by the Water Supply (Water Fittings) Regulations 1999, Schedule 2: a servicing valve on the inlet pipe adjacent to every WC's cistern (16(2)) – within 1 m of pipework of it, as adjacent is taken here; and where the rooms are named into flats, each flat able to be shut off on its own, by a stopvalve on a pipe feeding all its fittings and no other flat's (10(1)).

Saved, and sent out to IFC as IfcValve – isolating, stopcock, double check or draw-off cock – in its pipe's system.

## Size the pipes in the US

In a US project Systems → **Size Pipes** sizes the water as the IRC's **Appendix AP** does (AP201.1, which P2903.7 points to): each pipe's **water-supply fixture units** (Table P2903.6) – a lavatory 0.5 hot, 0.5 cold, 0.7 the two together; a bathtub, shower, kitchen sink or clothes washer 1.0, 1.0 and 1.4; a dishwasher 1.4 hot; a tank WC 2.2 cold – a fixture's cold or hot value where a pipe carries only that, both together where it carries both, a water heater's cold feed the hot of what it serves; the water's static pressure where it comes in – the plan's **Water Pressure (US, psi)**, nothing selected, 40 to start, the least P2903.3 lets a supply have – less half a psi for each foot the highest outlet stands above it, picking the pressure range; the pipe to the furthest fixture, through the water heater to a hot one, and a fifth more for its fittings, picking the developed length column of **Table AP201.1**.

Down that column the first row taking every fixture's combined units gives the meter and the main from where the water comes in – 3/4" at least – and each pipe after it the smallest distribution size of that meter's rows or the next smaller's carrying what goes through it, never larger than the main: a two-bathroom house with 50 psi at its highest outlet and 80 ft developed takes a 1" main, its branches 3/4" and 1/2".

A pipe's Properties say it – "2.1 water-supply fixture units (IRC Table P2903.6), 18 ft to the last fixture – Appendix AP asks 3/4" (Table AP201.1, 40 to 49 psi, 60 ft)" – and what is wanting: a pipe smaller than that, water over 80 psi with no pressure-reducing valve (P2903.3.2), and a house the table goes no further for – under 30 psi at its highest outlet, more than 500 ft developed – said rather than sized.

## Size the pipes

Systems → **Size Pipes**: each cold and hot water system's pipes traced out from what feeds it, each section's **loading units** – the draw-offs beyond it, BS EN 806-3 Table 2: a basin or WC 1, a sink, shower, washing machine or dishwasher 2, a bath 4, a water heater's cold feed all the hot it serves – and its pipe read off **Table 3** for its material (3.1 galvanised steel, 3.2 copper, 3.3 stainless steel, 3.4 PE-X), which also limits how far the smallest sizes may run and how big a single draw-off on them may be.

Only the systems selected, or all. One step to undo. A pipe's Properties say what it **Carries** – "5 loading units, the most on one draw-off 4, 8.2 m to the last – BS EN 806-3 Table 3.2 asks 18 x 1.0"; in the US its water-supply fixture units (IRC Table P2903.6)

## What the pipes are checked against

A pipe smaller than BS EN 806-3 asks for what it carries; pipes of a system nothing reaches from what feeds it; a fitting on a system no pipe reaches yet; and in the US, a hot water run more than 100 ft from its source (IRC P2905.3). Each hot tap's Properties give its **Hot Water Run** – "12.5 m of pipe from Boiler – Gas Combi" – what is drawn off cold before it runs hot.

## How much water the house uses

System Browser, top: Approved Document G's **water efficiency calculator** (Appendix A, Table A1) worked out from the fittings' own figures – each WC's **Flush Volume** and **Part Flush Volume**, the basins', sinks' and showers' **Flow Rate**, a bath's **Capacity to Overflow**, a washing machine's or dishwasher's **Water Use** – with its use factors (a WC 1.46 full and 2.96 part flush; basin taps 1.58 and 1.58; a bath 0.11 and a shower 4.37 where there are both, 0.50 or 5.60 where there is one; kitchen taps 0.44 and 10.36; 2.1 a kilo of washing, 3.6 a place setting), several of a kind averaged – but no less than 70 % of the highest – normalised by 0.91 and 5 litres added for outside: "114.7 litres a person a day – Approved Document G (G2) asks 125 at most".

Over it is wanting. The plan's Properties → **Water Use 110 l (Optional Requirement)** where planning makes it a condition. Within every limit of Table 2.1 (or 2.2) with a shower, it says the fittings approach is met too.

## Pipes in schedules, costs and IFC

The **Pipe Schedule**, system by system: type, size, length and cost. The cost plan measures pipes by the metre at their type's rate – water under NRM1 5.4, foul water 5.3, heating 5.6, gas 5.9 (UniFormat D2020, D2030, D3040, D2090). In IFC4 each pipe is an `IfcPipeSegment` (rigid, or flexible for PE-X) with its diameters and length, a port at each end, joined to the fittings' ports and each other's by `IfcRelConnectsPorts`, each port to one other – where three or more pipes meet, a junction `IfcPipeFitting` with a port for each – and assigned to its system; ducts likewise, with `IfcDuctFitting` junctions, and in their system's group.
