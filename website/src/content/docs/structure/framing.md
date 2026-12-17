---
title: "Framing"
description: "Beams, structural columns, braces, trusses, joists and steel joints."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Beams, structural columns, braces, trusses, joists and steel joints. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Steel joints as objects

A steel beam has a **Start Joint** and an **End Joint** in its Properties, a steel column a **Base Plate** – each written as it is made, "End plate 150 x 244 x 10 S275, 4 M20 8.8 in 2 rows at 70, 90 gauge, 6 fillets", in inches in the US ("End plate 6\" x 9\" x 3/8\" A36, 6 3/4\" A325-N ..."), typed loosely and tidied.

**Give Steel Joints** in the Structural Analysis window gives every end and foot without one the joint its analysis asks for, as one step to undo: a partial depth end plate or a fin plate as SCI P358 sets them out (the Manual's shear end plate or single plate in the US), a nominally pinned base plate with four M20 grade 4.6 bolts inside an I column's profile (four 3/4 in F1554 rods in the US), a fixed base as P398 or Design Guide 1 lays it out.

A joint given is checked as it is – its bolts, plate, welds and block tearing by BS EN 1993-1-8 or AISC 360-16 with its own sizes and grades, a fin plate's bolt group by the elastic method in one line or two, its bolts' pitch and gauge (Table 3.3, J3.3) and its rows within its plate – and wants nothing. Laid in the model at the face its beam is cut back to – an end plate's bolts through the column's flange or web, a base plate under the column's foot, its bolts cast into the pad – drawn in 3D as its member's own and left out of clash tests; written to IFC4 as an IfcElementAssembly of an IfcPlate (with Qto_PlateBaseQuantities) and its IfcMechanicalFastener bolts and anchor bolts, each in its grade, realising the connection to the column, beam or pad it joins (IfcRelConnectsWithRealizingElements)

## Put in a beam

Structure tab → **Beam** – a UB 203x133x25 to start with, a W8x10 in a US project: click where it starts and where it ends; the next starts where it ended, until Esc. It hangs from the level it is drawn on – its top there, under the floor it carries, as Revit's beams do – its **Start** and **End Level Offsets** sloping it, its **z-Justification** top, middle or bottom on its line.

Types: UK universal beams **UB 152x89x16** to **UB 457x191x67**, US **W8x10** to **W16x31**, **C24** timber joists and beams, **GL24h** glulam and reinforced **concrete**, each with its section, material and weight a metre. Its **Structural Usage**: beam, joist, lintel or purlin. In 3D it shows below the floor or flat roof it is set into, the slab hiding what is within it; in plan it is dashed, on its level and overhead from the one below.

A stair's headroom is measured to its underside – "under a beam" – and it says when it crosses a doorway below the door's head. Scheduled in the **Structural Framing Schedule**, exported as an IfcBeam (BEAM, JOIST, LINTEL) with Pset_BeamCommon.

## Brace a steel frame

Structure tab → **Brace** – a **CHS 114.3x6.3** to start with, an **HSS4.500x0.237** in a US project: click where its foot is and where its top is. It runs up from the level you are on to the one over it (or another, on the option bar, with **Foot** and **Top** offsets), its ends pinned to the columns and beams they meet – to a column's foot or top within 600 mm, or partway along a beam, so two braces up to the middle of one make a chevron.

Tick **Crossed** and one pair of clicks puts in an X, a brace up each way across the bay. Hollow sections come with it: **CHS 88.9x5.0**, **114.3x6.3** and **139.7x8.0**, **SHS 100x100x6.3** and **150x150x8.0**, **HSS4.500x0.237** and **HSS4x4x1/4**, each with its **Wall Thickness** and its weight a metre; any beam type can be a brace.

In plan a brace is a line with an arrow at its upper end; in 3D, sections and elevations a tube or box square to its length, cut back to the columns it meets. Its Properties give its **End Level**, its true **Length** up its slope and its **Slenderness** – its length over its least radius of gyration, against the 180 BS 5950-1 4.7.3.2 keeps a brace to (200 in a US project, AISC 360-16 E2) – and it says when its end meets nothing, when it is too slender, or when it crosses a doorway.

In the analysis it is a member of its own (X1, X2 ...), pinned at both ends, taking the frame's sideways load as a push or pull along it, and checked in tension, compression and flexural buckling as a hot-finished tube (curve a). Exported as an **IfcMember** (BRACE) with **Pset_MemberCommon** and **Qto_MemberBaseQuantities**, to SAF as wall bracing, and billed by NRM2 as bracings (15.1.x.x.4).

A pinned pad or pile now holds what stands on it from twisting, as its holding-down bolts do.

## Put in a truss

Structure tab → **Truss** – a **Pratt Truss – Steel 1500** to start with: click where it bears at one end – on a column, a beam or a bearing wall – and where it bears at the other. It stands on the level you are on, its bottom chord's underside at the option bar's **Offset**, or – with **Bearing Chord** set to Top – hangs from its top chord's top there.

The types it comes with: **Pratt**, **Howe** and **Warren** trusses with parallel chords, of square hollow chords and round hollow webs; **Pitched Pratt** and **Pitched Howe** at 15°, which always bear on their heels; and a timber **Fink Trussed Rafter** at 35°. A type's **Truss Layout**, **Panels**, **Truss Height** (or **Pitch**, pitched) and its **Top Chord Type**, **Bottom Chord Type** and **Web Type** – any beam type – lay out its members.

In plan a truss is the band of its chords, dashed, with its centre line and a tick at each panel point, and the hint gives its span, panels, height and weight; in 3D, sections and elevations it is its chords and webs as their sections. Its Properties give its **Span**, **Overall Height**, **Panel Width**, how many **Members** and its **Mass**, and where each chord is held sideways: the top chord at its panel points, by the purlins on it, the bottom at its ends, until ties are set at its panel points.

In the analytical model each chord is a member running on through its panel points and each web one pinned at its ends (T1, T2 ...), the truss's ends on the column, beam or wall under them, held sideways where it says. A roof over trusses puts its weight, imposed load and snow on their top chords, each truss taking the stretch of eave from half way to the next on one side to half way to the next on the other.

A chord buckles out of the truss's plane over a panel where it is held at its panel points, over its whole length where it is held only at its ends; a truss on nothing is said to be. Exported as an **IfcElementAssembly** (TRUSS) of **IfcMember**s – CHORD and MEMBER – and to SAF as truss chords and diagonals; a steel truss is billed by NRM2 as framed members, trusses (15.1.x.x.7), by weight, a timber one as roof trusses or trusses (16.2.1.1, 16.2.1.3), by number.

Listed in the **Structural Truss Schedule**; they move, rotate, mirror, copy, undo and save.

## Put in a structural column

Structure tab → **Column** – a UC 152 x 152 x 23 to start with, a 3 in steel pipe in a US project: click where it stands – or select gridlines and **At Grids** – from the structural column types: steel universal columns (UC 152 x 152 x 23 and 30, UC 203 x 203 x 46, one with 30 minutes' intumescent paint), a W8x31, a square hollow section and 3 in Schedule 40 pipe, timber posts (C24 100 and 150 square, US 4x4 and 6x6 treated), glulam and concrete.

Drawn in plan, 3D and section as their sections are – an I with its flanges and web, a tube with its hole – a category of their own with their own **Structural Column Schedule**, exported to IFC as load-bearing `IfcColumn`s. Edit Type: the shape (I-section, hollow rectangular or round), flange, web or wall thickness, **Structural Material**, its mass a metre and least radius of gyration, **Fire Rating**, **Preservative Treated or Durable** for timber and **Rust-Inhibitive Paint** for steel.

Its Properties give the **Load Carried** – the floors and roof bearing on it, half way to the next support every way round, and what the columns on top bring down – and its **Regulations**: in England 30 minutes' fire resistance where it holds up a floor (Approved Document B 5.1, Table B2 – one holding up only a roof is excluded, 5.3a); under the IRC a 4 by 4 at the least in wood and 3 in Schedule 40 pipe or its equal in steel (R407.3), steel given rust-inhibitive paint (R407.2), and wood on a basement slab or out in the weather treated (R407.1, R317.1); and either way a footing under one standing on the ground floor.

## Frame with beams and joists

A beam landing on a column stops at the column's face, and one framing into the side of another – a joist into a beam – at that beam's side; two meeting at a corner are left as they are. It says where an end rests on nothing: no column, wall or beam under it. It also says where it is shallow for its span – from one thing carrying it to the next, so a beam over posts is judged post to post – as a floor's beams are first sized: more than about 19 times its depth for solid timber (as TRADA's span tables come out for joists at 400 centres – a 47 x 200 joist about 3.8 m), 18 for glulam, 20 for steel and concrete – a rule of thumb that asks for an engineer, not a calculation.

Structure tab → **Joists**: click the outline a joist layout fills – the faces of what carries the joists' ends – and its joists are laid across it at the **Spacing** on the option bar (400 usual, 600 for a roof, 16 in in the US), across the short way unless **Joist Direction** says otherwise – **Across the Short Way** puts it back.

Where the floor they carry is opened – a stairwell, a shaft – they stop short of the opening, and trimmers across its ends carry them. A stair's headroom is measured to them, "under a joist". Drawn as a framing plan draws it, its type and spacing written in it; exported as an IfcElementAssembly (BEAM_GRID) of IfcBeams.
