---
title: "Foundations"
description: "Footings, pads, rafts, piles and ground beams, stepped up a slope and checked."
sidebar:
  order: 3
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Footings, pads, rafts, piles and ground beams, stepped up a slope and checked. 5 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Put in footings

Structure tab → **Wall** (foundation): click a wall and a strip footing goes under it, the blockwork on it up to the wall; **Isolated**: click a structural column and a pad goes under it, a concrete pier on it up to the column – or click anywhere for a pad on its own. Or select walls and columns → **Footings** for all of them at once.

Each is sized for the load the model brings down onto it – the walls' weight from their layers, the floors bearing on them half their span either side, the roof's slopes on the walls their eaves run along – and taken as deep as the rules ask, from the narrowest type in the project's own units that meets them (pick a type on the options bar to choose your own).

Drawn dashed in plan, being under the floor, in 3D and cut in section; scheduled in the **Structural Foundation Schedule**; exported to IFC as `IfcFooting` – a strip or pad footing – with the wall or pier on it. The ground is in the plan's Properties: **Ground** (rock, gravel, sand, stiff or firm clay, loose sand, soft or very soft clay, with Approved Document A's type and the IRC's bearing value), **Clay Shrinkage**, and for a US house the **Frost Line** and **Ground Snow Load**

## Check footings against the rules

A footing's **Regulations**, and red in plan with the clearances where it falls short. **Approved Document A** (Section 2E): a strip as wide as Table 10 asks for the ground and the load – on firm clay 300 for 20 kN/m up to 850 for 70, on soft clay 450 or 650 and nothing past 30 kN/m, very soft ground to specialist advice, rock the wall's own width – and wider than its wall; 150 thick at the least and no thinner than it projects (2E2c); central under its wall (2E2a); its underside 0.45 m below the ground out of the frost, 0.75, 0.9 or 1.0 m in a clay of low, medium or high shrinkage (2E4).

A pad, which Approved Document A has no table for, is checked at the pressure Table 10 bears strips at on that ground. **IRC**: the width and thickness Tables R403.1(1), (2) and (3) ask for a light frame, a brick-veneered one or concrete and masonry walls, by the ground snow load (20 psf roof live load or 25 psf snow, 30, 50, 70), the storeys on it (1 to 3), slab-on-grade, crawl space or basement, and the soil (1,500 to 4,000 psf, interpolated between) – 2 in wider and 1 in thicker each 4 ft the house is over 32 ft wide, narrower under – 12 by 6 in at the least, projecting 2 in to its thickness (R403.1.1); 12 in below the undisturbed ground (R403.1.4) and below the frost line (R403.1.4.1); a column's pad sized by its load over the soil's presumptive bearing value (R403.1.1, Table R401.4.1); soil softer than 1,500 psf to a soils investigation.

## Step footings up a slope

A strip footing on ground that rises along it is **Stepped** (its Properties; on to start): in runs as shallow as the ground over each lets it be, set out in 75 mm steps – a block course, 3 in in the US – none higher than the footing is thick, the lower run lapping on under the higher by twice the step, the footing's thickness or 300, whichever is greater (Approved Document A 2E2(d), (e)).

**Steps** says where each step is and its lap; untick Stepped for one depth all along. Where the ground outside stands above the floor, the footing is taken down from the floor, the inside being dug to it. Drawn stepped in section and 3D, the blockwork on each run up to the wall, and measured run by run.

## Put in a raft

Structure tab → **Raft**: click inside the building and a raft goes under it, to the outside faces of its walls and 150 beyond – a 200 slab on A393 fabric top and bottom, thickened 450 wide round its edge and under the load-bearing walls inside it, with 4 H12 and H8 links at 300 in the thickening, its edge taken 0.45 m below the lowest ground round it, out of the frost.

In a US project a 4 in slab with a turned-down edge 12 in wide, down below the frost line, with 2 #4 bars in it. Its Properties: **Slab Thickness**, **Thickening Width** and **Depth**, **Top below Level**, **Thickened under Walls**, the **Top** and **Bottom Reinforcement** (a fabric, A142 to B1131, or bars at centres), **Thickening Bars** and **Links**.

Its **Regulations**: in England steel in its slab at the least BS EN 1992-1-1 asks (0.26 fctm/fyk of its effective depth, 9.3.1.1, 9.2.1.1), links in a thickening deeper than it is wide, its edge out of the frost; in a shrinkable clay a raft is said to be its engineer's to design. Under the IRC a 3.5 in slab at the least (R506.1), a turned-down edge 12 in wide (R403.1.1), 12 in down and below the frost line (R403.1.4), and where it holds steel, 0.0018 of its section each way (ACI 318-19 8.6.1.1, 13.3.4). Exported to IFC as an `IfcSlab` BASESLAB.

## Put in piles and ground beams

Structure tab → **Piles**: click a wall and a reinforced ground beam goes under it, 450 by 600 (16 by 24 in in the US), its top 150 below the floor, on 300 bored piles (12 in) at its ends and no more than 3 m apart – a corner's pile shared with the wall it meets – each as long as its share of the wall and beam asks in the clay, 3 m at the least; click anywhere else for a pile on its own.

A pile's **Capacity** is worked by the alpha method – 0.5 cu down its shaft and 9 cu under its toe, over a factor of safety of 2.5 – for the clay the project stands on (cu 100, 55, 30 or 15 kPa for stiff, firm, soft and very soft clay, the middles of BS 5930's bands); on sand, gravel or rock it is left to the piling engineer.

The piles go with their wall when it moves, and are deleted with it. The beam's **Regulations**: a pile under each end, its bottom and top bars at the least BS EN 1992-1-1 9.2.1.1 asks (ACI 318-19 9.6.1.2 in the US), links within 0.75d (d/2 and 24 in, ACI 9.7.6.2.2), a rough check of its bars over the longest span at 1.4 times its load and wL²/10, and in a shrinkable clay the void under it NHBC Standards 4.2.10 ask – 150, 100 or 50 for a clay of high, medium or low shrinkage – its void former drawn under it in 3D and cut in section.

Exported to IFC as an `IfcFooting` FOOTING_BEAM and `IfcPile`s, bored and cast in place, the void as its HeaveVoid. Its bars are worked out from the analysis's moments on the **Foundations** tab of **Analyse**
