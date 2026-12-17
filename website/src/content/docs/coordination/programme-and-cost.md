---
title: "Programme and cost"
description: "A construction programme played in 3D, progress, cost plans and bills of quantities."
sidebar:
  order: 5
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

A construction programme played in 3D, progress, cost plans and bills of quantities. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Make a construction programme

Coordinate tab → **Programme** → **Make from Model**: tasks storey by storey as a building goes up – demolition first, footings and the ground slab, each storey's columns, beams and external walls, the floor over them, the roof and its edges, windows and external doors as each storey's walls are up, curtain walls once the structure is, then inside once the roof is on: partitions, stairs, internal doors, ceilings, railings, fittings and services; external works last.

Each task links to everything of its categories on its storey, and is timed by its trade's output – brickwork from BCIS's 600 bricks a day for a bricklayer, two to a gang, blockwork 20 m² a day, the rest assumed – in working days, Monday to Friday less holidays. **New Task** for your own; **Attach Selection** links what is selected; **Waits for** takes task numbers and lags ("2, 5+3").

Timed by the critical path – each task's earliest and latest start and its float; the critical tasks are red in the **Bar Chart**. **Import...** and **Export...** Microsoft Project XML, which Primavera P6 and Asta Powerproject read and write too: a task of the same name keeps what it builds.

## Play the programme in 3D

The **Simulate** bar in the Programme window: drag to a day, or **Play**. The 3D view shows the building as it stands that day – what is built as it is, what is going up green and faint, what is coming down red, temporary works yellow, what has not started (or is gone) not there, a window not yet fitted leaving its hole in the wall.

**Look-ahead** shows what starts within the next one, two or four weeks faint orange; **As it happened** goes by the actual dates, what is late orange. **Video...** saves it played through, a frame a day; **Show All** puts the whole model back.

## Track progress against the plan

**Save Baseline**, then put in each task's **actual start**, **actual finish**, how much is **done** and its **actual cost**; set the **status date**. **Earned Value** shows the planned spend as an S-curve with, at the status date, the planned value, earned value and actual cost, the schedule and cost variances and performance indices (SPI, CPI), and the estimate at completion. The bar chart draws the baseline under each bar and the status date across them.

## Cost the model

Coordinate tab → **Cost Plan**: every element built or demolished measured and costed at its type's **Cost** (the template's rates are rough ones to start from – a steel beam at about 3 a kilogram – to be put right from the office's own) – walls, floors, roofs and ceilings by the square metre (a wall net of its doors and windows, costed themselves), beams, railings and what runs along an edge by the metre, the rest each – and set out by element: in England by the RICS's NRM1 (1 substructure, 2.1 frame, 2.2 upper floors, 2.3 roof, 2.5 external walls, 2.6 windows and external doors ...), in the US by UniFormat II (A1030 slab on grade, B2010 exterior walls, B2020 exterior windows ...).

Then the additions, each a percentage to set: preliminaries (general conditions), overheads and profit, fees, other costs, risk (contingency), inflation (escalation) and VAT or sales tax; the total, the floor area and the cost a square metre. **Elements** lists each one costed (double-click to select it); **Cash Flow** the spend over the programme.

**Excel...** writes the plan, the elements with their IFC GUIDs and the cash flow. A schedule's Total Cost is the same quantity at its rate.

## 4D in IFC

An IFC4 export of a project with a programme carries it: an IfcWorkSchedule, an IfcTask for each task with its planned and actual dates, duration, float, completion and whether it is critical, IfcRelSequence for each link and its lag, and IfcRelAssignsToProcess for what each task builds or takes down.

## Bill of quantities

**Bill of Quantities** (Coordinate &gt; Cost) measures the model by RICS's NRM 2 (2nd edition, 2021), work section by work section: each item described by its tabulated rule's item and level one, two and three information, with its rule's reference (14.1.2.1) beside it; measured net as fixed, each quantity to the whole unit – one at least – and tonnes to two places (3.2.1), voids deducted as each section has it: masonry's over 0.50 m², linings', finishes', insulation's and coverings' over 1 m², formwork's over 5 m², concrete's over 0.05 m³.

In-situ concrete by horizontal, sloping and vertical work, plain or reinforced, poured on earth or not, with its formwork – edges, soffits banded by thickness and propping height, faces of walls, sides of columns and beams – bars by size, straight, bent or links, and mesh; masonry skin by skin, the cavity and its insulation; structural steel by length and weight a metre, erection, its joints' fittings, holding down and special bolts; timber members, flooring and sheathing; roof coverings by pitch; framed partitions and dry linings; cladding and curtain walling; windows, door sets with their background and fire stops, stairs and balustrades; screeds and finishes; suspended ceilings by depth of suspension; insulation; fixtures and fittings; drainage above ground over its fittings, with the fittings extra over by size and ends, and below ground by average trench depth; the services' equipment by system, pipework, ductwork, their fittings, valves, dampers and insulation; cable containment and final circuits; bored piles.

What cannot be measured from the model – rafters drawn as a layer, studs not framed – is listed and why. Picking an item goes to what it was measured from; Export writes the bill as an unpriced workbook for tender.
