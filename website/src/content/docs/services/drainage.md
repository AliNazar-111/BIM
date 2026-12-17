---
title: "Drainage"
description: "Drains and stacks, ventilating pipes, pumped drainage and long sections."
sidebar:
  order: 3
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Drains and stacks, ventilating pipes, pumped drainage and long sections. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Branch ventilating pipes

Draw a foul pipe from a branch up to the stack, out through the roof or up to an air admittance valve, and tick **Ventilating Pipe** in its Properties: it carries air, not waste – drawn dotted, left out of the drainage's flows, falls and access – and a branch it joins within 750 mm of the trap is ventilated, so Diagram 3's lengths no longer hold it (Approved Document H 1.20).

The vent itself is checked: joined within 750 mm of the trap and rising all the way from the discharge pipe (1.22); ending at the stack above the spillover level of the appliances it serves – taken as their tops – or at an air admittance valve, or open to the air 900 mm above any window or door within 3 m (1.23), never open inside the building; 25 mm at least, 32 where the branch is longer than 15 m or has more than five bends (1.24). Sent out to IFC as a pipe segment called a ventilating pipe.

## Pumped drainage and basements

Systems → **Fitting** → **Pumping Station – Package 600 l**, where the drains cannot fall to the sewer: select the appliances with it and **Make System** – it takes their drains as an outfall would – and select it with the sewer's outfall to make the system its **rising main** runs on. The rising main is pumped: it may climb to the sewer, and is not held to a gravity drain's size, falls or access, only to its cover in the ground.

Its **Receiving Chamber (l)** in Edit Type holds 24 hours' inflow at 150 litres a head a day – a home's heads its bedspaces, by its beds; pro rata where only some of its appliances drain to it (Approved Document H 2.39). Appliances in a basement – a storey a metre or more below the ground floor, or a room called a basement or cellar – draining by gravity want an **anti-flooding valve** on their drain, or pumping (2.9). Sent out to IFC as an IfcPump.

## Lay the drainage

Systems → **Fitting** → Drainage: **Outfall – Foul Sewer**, **Outfall – Surface Water Sewer**, **Soakaway – 1 m Crate**, and the access points – **Rodding Eye – 100**, **Access Fitting – 150 x 100**, **Inspection Chamber – 450 Plastic**, **Manhole – 1200 x 675 Precast** – placed over where the drain runs; **Gully – Back Inlet, Trapped 100** where a ground floor waste or a rainwater pipe meets the drain; and **Air Admittance Valve – 110** (Plumbing Fixtures) on top of a stack.

A foul water system's source is its outfall, a rainwater system's its soakaway or outfall: the drains are traced back from it. Draw the pipes with **Pipe**: a foul or rainwater run **falls** at the **Fall (mm/m)** on the option bar (20 to start) – drawn from a fitting it falls toward where it drains, drawn back from an outfall or a drain it rises – and refuses to join anything it would have to run uphill to; it is drawn in **PVC-U** (soil and waste above the ground, drain below it) whatever type is picked.

Click a stack at the height a branch comes in and it tees in there. Each chamber's Properties give its **Cover Level**, the **Invert Level** of the drain under it and the **Depth to Invert**; the **Manhole Schedule** lists them. In plan the drains are brown and rainwater teal; the chambers carry RE, AF, IC or MH, outfalls FS or SW, a soakaway SA.

## See a drain's long section

Select a drain below the ground, then Systems → **Long Section**: its run from its head to its outfall laid out along its length, heights drawn ten times larger – the ground over it, the pipe's invert and soffit, each length's size and gradient ("100 at 1:50"), and each access point with its cover and invert level – and under it a table of every length's chainage, size, gradient and inverts, and each access point's cover, invert and depth.

## What the drainage is checked against

Approved Document H. **Branches**: at least the trap's size (1.15, Table 1: a basin 32, a bath, shower, sink or machine 40, a WC 100); unventilated, no longer than Diagram 3 allows – a sink's or bath's 3 m at 40 mm or 4 m at 50, a basin's 1.7 m at 32 mm falling 22 mm/m at most (1.1 m to 44, 0.7 m to 87) or 3 m at 40, a WC's 6 m – and falling 18 to 90 mm a metre (Table 2); a ground floor WC straight to a drain only where it is 1.3 m below the floor at most (1.9).

**Stacks**: 100 at least serving a WC (1.28); no branch into one within 450 mm of the bend at its foot (1.11); ventilated – open above the roof, finishing 900 mm over any window or door within 3 m (1.31), or closed inside with an air admittance valve (1.29, 1.33). **Drains** (more than 150 mm below the ground floor): 75 at least, 100 carrying a WC (2.33), and a sewer – one serving more than one dwelling – 100 at least, 150 serving more than ten (2.30); no flatter than Table 6 – 1:40 with no WC on it, 1:80 with one, 1:150 for a 150 with five; never uphill; access at the head of each run and at every bend, change of gradient and change of size (2.49, 2.19), and no further apart than Table 13 – 45 m from a rodding eye to a manhole, for one.

**Rainwater** (H3): every downpipe to the ground taken by a drain to an outfall; drains 75 at least (3.14), no flatter than 1:100 at 75 and 100 or 1:150 at 150 (3.15); a soakaway 5 m from the building at least (3.25). **In the US**: drawn in Schedule 40 PVC DWV, a fixture's waste starting at its trap's size; drainage fixture units (IRC Table P3004.1: a lavatory 1, a bathtub, shower, sink or washer 2, a WC 3); a trap as Table P3201.7 sizes it – a lavatory 1¼ in, a bathtub, sink or dishwasher 1½, a clothes washer's standpipe 2, a shower by its flow – and the pipe from it no smaller; a trap's arm within Table P3105.1 – 5 ft for 1¼ in, 6 for 1½, 8 for 2, 12 for 3, 16 for 4 – and falls of ¼ in a foot for 2½ in and less, ⅛ in for 3 to 6 in (P3005.3); each pipe carrying no more than Table P3005.4.1 lets a horizontal branch or a stack of its size – a 1¼ in pipe one fixture – and a building drain no more than Table P3005.4.2 at its fall, a water closet's drain 3 in at the least, one below the ground 1½ in and at 1½ in two fixtures at most, and never smaller in the way it flows but for a WC's 4 by 3 in closet bend (P3005.4); and cleanouts on the building drain no more than 100 ft apart, at each change of direction over 45° – each covering the next 40 ft – and where it leaves the building or within 10 ft upstream of there (P3005.2).

In England each drain below the ground carries no more than its bore takes at its fall by Colebrook-White – a foul drain three quarters full at a roughness of 1.5 mm, carrying with a WC the flow Table 5 gives the dwellings it serves – 2.5 l/s from one, 3.5 from five, 4.1 from ten, on to 5.8 from thirty – and 1 l/s without; a rainwater drain full at 0.6 mm, carrying the effective area of roof its downpipes bring at 0.014 l/s a m², the 50 mm an hour H3 3.8 designs surface water drains for.

And each lies as section 2 asks: outside the building under at least Table 10's cover over a plastic drain – 0.6 m in a garden, 0.9 m under a drive (a ground region or pad laid as **Driveway**) or a parking bay, 7 m at most – or a concrete slab over it (2.44); under the building its crown 300 mm or more below the floor slab, or protected (2.23); its trench, dug 100 mm of bedding below it, no lower than a footing near it unless filled with concrete – up to the footing's underside within 1 m of it, or to the distance less 150 mm below it further off (2.25, Diagram 8).

A drain's **Protection** in Properties – **Concrete slab over it (2.44)** or **Trench filled with concrete (2.25)** – answers them. A gully takes wastewater only, never a WC (H1 1.8); and where the surface water outfall's type is a **Combined Sewer**, every rainwater pipe discharges through a gully at its foot (H3 1.8, 3.7)

## Drainage in costs and IFC

Drains below the ground cost under NRM1 8.6 external drainage, the chambers, outfalls and soakaways too (UniFormat G3020); foul and rainwater pipes above the ground under 5.3 disposal installations. In IFC4 the chambers are `IfcDistributionChamberElement`s – an inspection chamber, a manhole, an inspection pit for a rodding eye or access fitting, a sump for a soakaway – the air admittance valve an `IfcValve` (air release), and the systems drainage and rainwater.
