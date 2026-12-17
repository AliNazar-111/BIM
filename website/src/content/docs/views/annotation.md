---
title: "Annotation"
description: "Dimensions, tags, notes, detail lines, filled regions, keynotes and revisions."
sidebar:
  order: 6
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Dimensions, tags, notes, detail lines, filled regions, keynotes and revisions. 21 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Dimension

`Dimension` tool (`M`), click what to measure from, then to, then where the dimension line goes – it follows the cursor until that third click; `Esc` before it makes nothing. Clicking on a wall measures to the line **Prefer** on the options bar says: **Wall centrelines**, **Wall faces** (the face nearer the click), **Centre of core** or **Faces of core** (the nearer core face) – the line it will take lights up as you hover.

To a face or gridline it measures square across – between two parallel walls straight across wherever you clicked on them, from a point to the foot of the square – and it follows the wall when it moves or changes type.

## Dimension styles

Pick the **Style** on the options bar while dimensioning: **Linear – 2.5 mm ticks** (the default), **Linear – 2.5 mm arrows**, **Linear – metres** or **Linear – automatic (m above 1 m)**. A style sets the mark closing the line (tick, arrow or dot), the text's size, its gap off the line and whether it runs along it (read from below or from the right) or stays level, the witness lines' gap and run past the line, how far the line runs past its ends, and the units – millimetres, metres or automatic – with their decimals.

**Edit Type** on a dimension changes its style for every dimension of it; **Duplicate** makes another. Every size is on the paper, so a dimension reads the same at any scale.

## Dimension a run of walls

Tick **String** on the options bar, click each wall, face or gridline in turn and double-click where the dimension line goes: one dimension measures each stretch between them, and follows them as they move.

## Measure an angle

Annotate tab → **Angular**: click a wall or gridline, then another, then where the arc goes – in the angle to measure, as far out as it is drawn. Parallel lines have no angle and are refused.

## Measure a curved wall

Annotate tab → **Radial** (its radius), **Diameter** or **Arc Length** (its length along it): click the curved wall – its centreline, or the face or core face **Prefer** says – then where the dimension goes. It follows the wall as it changes.

## Tag an element

`Tag` tool (`A`), click it.

## Write a note

`Text` tool (`E`), click where it goes and type it there: `Enter` puts it down, `Shift+Enter` starts a new line, `Esc` or nothing typed leaves nothing. Double-click a note – or click it with the Text tool – to type into it again; each is one step to undo. Its text is also in Properties.

## Draw detail lines

Annotate tab → **Detail Line**: click where a line starts, then where it ends – or type its length – and the next starts where it ended; `Esc` to stop. Pick its **Line style** on the options bar: **Thin**, **Medium**, **Wide**, **Hidden (dashed)**, **Centre (chain)** or **Overhead (long dash)**. A detail line belongs to the view it is drawn in – a storey's plan or a drafting view – and is drawn nowhere else: not in 3D, a section, a schedule or IFC.

Its style is changed in Properties and its ends dragged, and it is moved, copied, mirrored, rotated and deleted as anything drawn is; in a DWG or DXF it goes on `A-DETL`

## Fill a region

Annotate tab → **Filled Region**: click its corners, then its first again or double-click. Pick its **Fill pattern** on the options bar: **Solid black**, **Solid grey**, **Diagonal**, **Diagonal, close**, **Crosshatch**, **Horizontal** or **Vertical**. The hatching is spaced on the paper – 2 mm apart, 1 mm close – so it reads the same at 1:5 as at 1:100, and is cut to the outline whatever its shape.

Its pattern, whether its **Outline** is drawn, and its **Area** are in Properties; in a DWG or DXF it goes on `A-DETL-PATT`

## Fill patterns of your own

Annotate tab → **Fill Patterns**: make a simple pattern – lines at an angle and a spacing, crossed or not – or **Import .pat** to read the patterns in a `.pat` file, the hatch files drawing programs share (`*NAME, description` and a line family a line: angle, origin, step along and across, dashes; `;%UNITS=INCH` or `MM`, `;%TYPE=MODEL` or `DRAFTING`). A **drafting** pattern is sized on the paper and reads alike at every scale; a **model** pattern is sized in the building – brick courses – and scales with the drawing.

Dashes and dots are drawn as the file gives them. The project's patterns join the region's pattern list on the option bar and in Properties; **Export .pat** writes them out in millimetres. Deleting one leaves the regions filled with it in their own pattern. Each change is one step to undo.

## Repeating details

Annotate tab → **Repeating Detail**: click where it starts and where it ends – or type its length – and the detail on the option bar is drawn along the line, to its left, at its true size: **Brick courses** (102.5 mm leaf in 65 mm courses at 75; in a US project a modular brick, three courses to 8 in), **Block courses** (100 mm in 215 mm courses at 225; US 8 in block), **Batt insulation** (the looped line, 100 mm thick), **Rigid insulation** (its faces and a cross in each board), **Timbers at centres** (47 x 97 at 400; US 2x4 at 16 in), each crossed as cut timber is.

Its width, piece length, spacing and which side it is on (**Flipped**) are in Properties; it is drawn in the view it belongs to – a plan or a drafting view – mirrored to the other side, its ends dragged, and on `A-DETL` in a DWG.

## Drafting views

Annotate tab → **Drafting View**: a view of 2D detail of its own – a standard detail, a junction drawn larger than the model shows it – at 1:5 to start, opened where the plan is and listed under **Drafting Views** in the Project Browser. It is drawn with Detail Line, Filled Region, Text and Dimension, and moved, copied, mirrored and rotated as a plan is; a tool that builds the model is turned away there, and the building's gridlines are not drawn.

With nothing selected, Properties has its **View Name** to change, the **Detail / Sheet Number** it is placed as, and its **View Scale** – 1:1 and 1:2 as well as the plan's scales. **Place** puts it on a sheet as any view, framed round what is drawn in it, and it prints and goes into the PDF with the sheet. Right-click it in the Project Browser to **Duplicate** it with its detail – to change into another – or **Delete** it with everything drawn in it; Undo brings either back.

## Lock a dimension

Select a dimension between two walls or gridlines and tick **Locked** in Properties: what it measures stays that far apart. Move one – dragged, nudged, moved, anything – and what the other end is on moves after it, in the same step to undo, and on along any other locked dimension that moves; a closed padlock shows on its line, on screen and not on a sheet.

Where it cannot be kept – what has to follow is pinned, both ends moved apart, locks pulling against each other – the edit is refused, the model is left as it was, and the status bar says why. A string, or a dimension with an end on nothing, cannot be locked.

## Type a dimension's value

Select a single dimension between two things and type its **Value** in Properties: what its far end is on moves square to it until they are that far apart – or its near end, where the far one is pinned – with the walls at its locked corners and those teed into it stretching to stay on it. One step to undo.

## Equal (EQ) strings

Select a dimension string – one through walls or gridlines between its ends – and tick **Equal (EQ)** in Properties: what it measures to between its ends is moved along it so its stretches are even, as one step to undo, and kept so – move an end and the rest are spaced again in the same step; move one of the middle on its own and the edit is refused, and the status bar says to turn EQ off first.

**Equality Display** says what it reads: **EQ** on each stretch, each stretch's **Value**, or one **Formula** over all of it – "3 @ 1350 = 4050". A string with two of its references on one wall, or one pinned, cannot be made equal, and says why.

## Keynote

A new project's types start keyed from the starter table where its words fit them – brick-faced walls 2.5.01, stud partitions 2.7.01, windows 2.6.01, flush internal doors 2.8.01, fire doors 2.8.02, outside doors 2.6.02, the slab floor 1.1.03, slate and concrete tile roofs, ceilings, steel beams and columns, gutters, fascias, sanitaryware, radiators, fans, sockets, lights, smoke alarms and kitchen units – and brick, aircrete, plasterboard, slate and concrete tiles as materials; the rest are left for the office's own.

Annotate tab → **Keynote**, and on the options bar what it is the **Keynote of**: an **Element** (its type's **Keynote**, set in Type Properties), a **Material** (the material where it is clicked – a wall's layer under the click, a floor's, roof's or ceiling's top layer) or **User** (a key picked from the list). Click what it notes, then where its box goes: the key in a box with a leader to it.

A key not yet given shows **?**. Its Properties show its key and text, and **Shows** the key, the text, or both. The key is read when it is drawn, so a type given another keynote changes every tag of it.

## The keynote table

Annotate tab → **Keynotes**. A project starts with a starter set headed by the RICS NRM1 group elements and elements (1 Substructure, 2 Superstructure – 2.5 External walls and so on), with notes under them for what a house is drawn with. **Load File...** reads an office's own keynote file: a keynote a line – its key, a tab, its text, and a tab and the key it comes under for one that comes under a heading – lines left out said so; **Reload** reads it again for what has changed in it; **Save As...** writes the table out the same way; **Starter Set** starts again.

Keys can be added and edited in the table. **Materials** gives each material its key, which material keynotes read. One step to undo; saved with the project.

## Keynote legend

Place **Keynote Legend (by sheet)** on a sheet for the keys tagged in the views on that sheet, or **Keynote Legend (whole project)** for every key tagged – each key and what it says, in the table's order; a key tagged that the table does not have is listed saying so.

## Revisions

Annotate tab → **Revisions**: the project's revisions in order, each numbered by its place among those numbered the same way – **Preliminary** P01, P02 and **Contractual** C01, C02, as the UK annex to BS EN ISO 19650-2 has it, or **Numeric** 1, 2, 3, or **Alphabetic** A, B, C without I and O – with its date, description, who it was issued to and by, **Issued**, and what of it **Shows**: clouds and tags, tags only, or nothing.

Moving one up or down renumbers it. Ticked **Issued**, it is locked – its details, its place in the list and its clouds – until unticked; it cannot be deleted, nor can a revision with clouds. One step to undo.

## Cloud a change

Annotate tab → **Cloud**, pick the **Revision** on the options bar (the latest not yet issued to start with; with none yet, the first cloud makes the first, P01, dated today, in the same step – describe it in **Revisions**): click round what changed, corner by corner, and double-click the last or click the first again; two corners and a double-click make a rectangle.

The cloud's scallops are 8 mm long on the paper at the plan's scale, bowed outwards, with a triangle carrying the revision's number beside it (untick **Tag** for none). It moves, copies, mirrors and rotates; one of an issued revision is refused, as a pinned element is.

## Revisions on a sheet

A sheet carries every revision clouded in a view on it – its plan, or a callout of the plan round the cloud – and any put on it by hand: Annotate tab → Revisions → **On Sheet**, with the sheet open, for a change with nothing to cloud. Its title block lists them in a revision schedule – Rev, Date, Description, By – over the drawn and checked box, and its **Revision** is the latest of them (the one typed on the sheet where it has none).

The sheet's Properties show **Current Revision**, **Current Revision Date**, **Current Revision Description**, **Revisions on Sheet** and **Sheet Issue Date**
