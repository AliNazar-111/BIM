---
title: "Reinforcement"
description: "Bars in foundations and a concrete frame, bent to BS 8666's shapes and scheduled."
sidebar:
  order: 4
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Bars in foundations and a concrete frame, bent to BS 8666's shapes and scheduled. 3 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Bars in a concrete frame

A concrete beam has **Top Bars**, **Bottom Bars** and **Links** in its Properties, a concrete column **Bars** and **Links**, a concrete slab **Bottom Bars** and **Top Bars** – bars at centres each way or a fabric. **Give Concrete Bars** in the Structural Analysis window gives every face without bars the bars its analysis asks for, as one step to undo: a beam's top for its greatest hogging and its bottom for its greatest sagging – none at all for a structure nothing holds up – the fewest bars of the least size that fit in one layer (BS EN 1992-1-1 8.2(2), ACI 318-19 25.2.1), two hangers where its top carries nothing; its links two-legged H8 at what the shear asks, no further apart than 0.75 d (9.2.2(6)) or d/2 (ACI 9.7.6.2.2); a column's four bars and more round its section, 0.2% of it at the least (9.5.2(2)) or 1% (ACI 10.6.1.1), its links a quarter of the bar and at twenty bars, its least side or 400 mm (9.5.3(3) as recommended) – sixteen bars, forty-eight ties or the least side (ACI 25.7.2.1); a slab's face the lightest bars and spacing that give its need, no further apart than 3h and 400 mm (9.3.1.1(3)) or 2h and 18 in (ACI 8.7.2.2).

The bars are laid in the model at 30 mm cover – a slab's cut round its openings – scheduled by BS 8666 with the foundations' (shape 00 straight, 51 a closed link out to out, 99 a round one), checked against – each beam face against what its moment needs, its links' spacing, a column's bars and links – and written to the IFC as IfcReinforcingBar, each a part of its member.

## Reinforce foundations and schedule the bars

A strip or pad's **Reinforced** and **Reinforcement** (its Properties) – "3 H12" along a strip, "H12 @ 200" each way under a pad, "#4 @ 12 in" in a US project; a raft, ground beam or pile carries its steel from the start. Bars are BS 4449 B500 (H6 to H40), ASTM A615 Grade 60 (#3 to #11) or BS 4483 fabric; what is typed is read as a drawing writes it and refused where it is no bar made.

Cut in sections – a bar across the cut a dot, one along it a line – at 75 cover against the ground, 50 on blinding, 40 to a raft's top. Structure tab → **Bar Schedule**: each member's bars by mark – type and size, how many, the length of each, rounded up to 25, its BS 8666 shape code (00 straight, 51 a closed link) and dimensions, bars longer than 12 m lapped 40 diameters – each size's mass, and the fabric in 4.8 by 2.4 m sheets lapped 200; **Copy** for a spreadsheet; put on a sheet from **Place** under its title (a bar list in feet and inches in the US).

The cost plan weighs the steel by the kilogram, costs the rafts' and beams' concrete by the cubic metre and the piles by the metre, at rough rates to price properly. In IFC each bar is an `IfcReinforcingBar` – a disc of its diameter swept along its centreline, a link round its four corners and closed, its size, grade (B500B; ASTM A615 Grade 60 in the US), length and kind, main or ligature – a part of the footing, beam, pile or raft it lies in.

## Bend bars to BS 8666's shapes

A concrete beam's **Top Bar Ends** (its Properties) **Bent Down** bends its top bars down at each end to the inside of the links under them, and **Bottom Bar Ends** **Bent Up** its bottom bars up to under the top bars, inside their legs – each a U, shape code 21. A concrete slab's **Top Bar Ends** **Bent Down at Edges** bends its top bars down at its edges, not at its openings, to over the bottom bars: an L (shape 11) where a bar meets one edge, a U where it meets two.

A reinforced pad's **Bar Ends** **Bent Up** bends its bars up at their ends to the cover under its top, both layers. A leg shorter than its bar may be bent to – BS 8666's end projection P, 125 mm for an H12 – is left straight, and **Bar Shapes** says so; otherwise it says how many bars of each size and shape the member holds.

Each bar is bent round BS 8666's least radius, 2d to 16 mm and 3.5d above. On the **Bar Schedule** each bent bar has its shape code and its dimensions A to E/r out to out, each to the nearest 5 mm, and its length by its code's formula – 21 A + B + C – r – 2d, 11 A + B – 0.5r – d, a link's 51 2(A + B + C) – 2.5r – 5d with its hooks C at BS 8666's least, its longer side A – rounded up to the next 25; the schedule's note says the formulas and radii are those BS 8666:2000 and :2005 share, to be checked against BS 8666:2020 before ordering.

Bar marks go member kind by kind – footings, rafts, ground beams and piles, then columns, beams and slabs – and stay as they were when the project is saved and opened again. A section cuts a beam's, column's or slab's bars as it does a footing's, so a cut along a bent bar shows its legs. The bill measures them as bent bars (11.34.1.2).

In IFC each bent bar and link is of an `IfcReinforcingBarType` with its **BendingShapeCode** and **BendingParameters**, a bent bar swept round its bends. In a US project the bars bend round ACI 318-19 Table 25.3.1's diameters, a hook's extension 12db beyond, and the bar list says each shape in words.
