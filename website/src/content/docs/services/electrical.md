---
title: "Electrical"
description: "Circuits, the board, lighting and switching, smoke alarms and cable trays."
sidebar:
  order: 6
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Circuits, the board, lighting and switching, smoke alarms and cable trays. 9 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Cable trays

**Cable Tray** (Systems &gt; Electrical) draws cable trays, ladders, wire baskets and trunking as ducts are drawn: a click where a run starts, then each point it goes to, its underside at the offset on the option bar, ending on another tray's end at its height. Eight types to start: perforated tray, ladder, basket, trunking and PVC tray, and US ventilated trough, aluminum ladder and wireway, each in its makers' sizes (UK 50 to 900 wide; US NEMA VE 1's 6 to 36 in), classified by Uniclass 2015 (Pr_65_70_11_12 to _41), weighed by its sheet.

In Properties the **Circuits Carried** – power and lighting circuits and fire alarm systems by name – and a **Divider**: a fire alarm run from its panel in a tray with power circuits and no divider is flagged (BS 5839-1 segregation, BS 7671 528.1 Band I from Band II; NEC 760.136(A) and (B) in the US); a home's alarms on its lighting are not.

Drawn in plan in amber, in 3D as rails and rungs or a channel, in clash tests with the services, in the Cable Tray Schedule, the cost plan (5.8, D5010) and the programme's first fix; written to IFC4 as IfcCableCarrierSegment – tray, ladder or trunking – with Qto_CableCarrierSegmentBaseQuantities and Pset_CableCarrierSegmentTypeCommon, in each of its circuits' groups.

## Design a home's circuits

Select fittings with the **Consumer Unit – 12 Way** and **Make System**: a circuit, its use found from what is on it – a ring of sockets, the lights, a cooker. Each circuit runs from the board up into the void over the ceiling, along it square to the walls and down to each fitting in turn, the nearest next – a ring back to the board – and its Properties give its **Breaker (A)**, **Breaker Curve**, **RCD (30 mA)**, **AFDD**, **Cable**, **Installation Method** (BS 7671 Table 4D5's: clipped direct, in conduit in an insulated wall, under up to or more than 100 mm of loft insulation, in an insulated stud wall – and Table 4D4A's for armoured cable: in free air or on a perforated tray, in ducts in the ground, direct in the ground), **Grouped With** and **Cable Length**, as set or as **Size Circuits** chooses them; its **Circuit Design**, **Design Current**, what its **Cable Carries** and its **Voltage Drop**.

Each fitting's **Rated Load (W)** in Edit Type – typical figures where none is set. Checked by BS 7671 (18th edition, A4:2026) and the IET's On-Site Guide: the design current (a cooker's 10 A and 30% of the rest) no more than the breaker, the breaker no more than the cable carries as installed and grouped (433.1.1, Table 4C1 to 20 circuits) – a ring's cable 20 A and 2.5 mm² at least (433.1.204); voltage drop worked fitting by fitting, 3% for lighting and 5% for anything else (Appendix 4); the earth fault loop impedance – Ze and the conductors (BS EN 60228) at 70 °C – within Table 41.3's for its breaker where no RCD protects it, a standard socket circuit's too, whose lengths take the usual Ze; its protective conductor no smaller than the adiabatic equation asks, √(I² t) / 115, at the fault current at its far end and the time it is cleared in – an RCD's 0.04 s, its breaker's 0.1 s in its magnetic region, 0.4 s under it (BS 7671 543.1.3); the On-Site Guide's standard socket circuits – a 32 A ring of 2.5 mm² to 100 m² and 106 m, a 20 A radial of 2.5 mm² to 50 m² and 42 m, a 32 A radial of 4 mm² to 75 m² and 43 m; a 30 mA RCD on sockets (411.3.3), a home's lighting (411.3.4) and anything in a bathroom (701.411.3.3).

An electric shower – **Shower – Electric 9.5 kW**, or any shower given a rating – is fed cold water and a circuit of its own.

## The board and Size Circuits

The consumer unit's **Ways**, **Supply (A)** and **External Earth Loop Impedance Ze (Ω)** in Edit Type (12, 100 A, 0.35 Ω TN-C-S). Its maximum demand after the On-Site Guide's diversity (Table A2): lighting at 66%, cooking 10 A and 30% of the rest, showers the largest two and a quarter of the rest, immersion heaters whole, heating and power 10 A and half the rest, socket circuits the largest and 40% of the others – more than its supply, or more circuits than ways, is wanting.

**Phases (1 or 3)**: on three, its circuits are shared across them, the largest first onto the least loaded – or put on a phase of their own with a circuit's **Phase** in Properties, L1, L2 or L3, or across all three, **L1, L2 and L3 (400 V)**, for three-phase equipment – each phase's demand after the same diversity against its supply a phase, and how far out of balance they are said.

**Surge Protection (SPD)**: a board without one is wanting – BS 7671 443.4 and a Type 2 at the origin (534.4.1), or in the US NEC 230.67's Type 1 or 2 at the service. Systems → **Electrical**: each board's supply, ways and demand, its circuits with their design and what is wanting, the fittings along each and how far; **Size Circuits** gives the circuits selected, or all of them, the breaker their use usually has and the smallest cable that carries it, keeps the voltage drop and earth loop and meets the On-Site Guide's sizes, as one step to undo. The **Board Schedule** lists the circuits board by board.

## Three-phase circuits and armoured cable

A circuit on a three-phase board set to **L1, L2 and L3 (400 V)** in Properties runs across all three phases: each line carries its load over √3 × 400 V – 11 kW is 15.9 A a line, where on one phase it would be 47.8 A – its breaker chosen for that, its line current put on every phase of the board's demand. It is wired in **five-core armoured cable** (three lines, neutral and a protective core the lines' size), BS 7671 Table 4D4A's three- or four-core ratings clipped direct, in free air, in ducts in the ground or direct in it, its voltage drop by Table 4D4B's three-phase column and kept to 5% of 400 V (Appendix 4); its earth loop and its protective core as any circuit's, at 230 V to earth.

Sockets and lights take one phase: a three-phase circuit with them on it is wanting, and so is one set to three phases on a board of one. A circuit of one phase run in free air or in the ground – to a garden office, a car port – is wired in **three-core armoured cable**, rated as Table 4D4A's two-core cable, its protective core carrying nothing; twin and earth there, or armoured cable in loft insulation, which the tables do not rate, is wanting. Not in the US, whose homes are on one split phase.

## Circuits in the US

With the project's standard the IRC: 120 V circuits, 240 V for a range, water heater or heat pump; NM-B at its 60 °C ampacity – bunched, its 90 °C ampacity taken down by Table 310.15(C)(1) and kept to its 60 °C (334.80) – carrying no less than the circuit's load (210.19(A)(1)); 14 AWG on 15 A, 12 on 20, 10 on 30 at most (240.4(D)), and a breaker the next standard size over what the cable carries only where it serves one receptacle or none (240.4(B)); receptacle circuits designed for 80% of their rating (210.23(B)(1)); 3% voltage drop (210.19); **GFCI** and **AFCI** on each circuit, a new one given them where 210.8 and 210.12(B) ask.

Wanting: the kitchen's receptacles on fewer than two 20 A small-appliance circuits, or sharing them (210.11(C)(1), 210.52(B)); the laundry's, bathrooms' and garage's receptacles off their 20 A circuits (210.11(C)(2)-(4)); receptacles in kitchens, bathrooms, laundries, garages, basements, outdoors or within 6 ft of a sink, tub or shower with no GFCI (210.8(A)), a range or oven's outlet with none (210.8(D)); the circuits of kitchens, living rooms, bedrooms, hallways, closets and laundries with no AFCI (210.12(B)); fixed equipment over half a circuit with lights or receptacles on it (210.23(B)(2)).

The dwelling's load by Article 220 – 3 VA a sq ft, garages and all (220.41, 220.5(C)), 1500 VA for each small-appliance and laundry circuit, Table 220.45's demand, fastened appliances, dryers at 5000 W, a range at Table 220.55's 8 kW and 5% more for each kW or major fraction of one over 12, heating – by the standard and the optional method (220.82), against the service: **Load Center – 200 A 40 Space**; 100 A at least (230.79(C)).

Systems → **Fitting** offers a US project its own fittings – **Receptacle – Duplex 15 A** 15 in up (the ADA's lowest reach), **Receptacle – Duplex 20 A Countertop** 42 in up, **Switch – Single Pole** 42 in up, **Water Heater – Electric 50 gal** (4500 W on its own 240 V circuit) and the load center – and not England's consumer unit, BS 1363 sockets, shaver socket or unvented cylinder; an English project not the US's.

A circuit upsized from the least cable that carries its breaker – for its voltage drop – has its equipment grounding conductor grown in proportion to the conductors' circular mils, from Table 250.122's for the breaker (NEC 250.122(B)); NM-B's bare ground does not grow past 10 AWG, so an 8 AWG run on a 20 A breaker is wanting a full-size ground.

## Light each room

Each room's light on its working plane by the lumen method – E = Σ Φ × UF × MF / A, its room index K = 2A / (Hm × P) – from each light's **Light Output (lm)** and **Light Distribution**: a downlight's utilisation factor from Signify's Philips DN027B tables, a diffuse fitting's from Cooper's batten in CIBSE TM5, a maintenance factor of 0.8.

Against BRE's light for SAP 10 (S10TP-06) – 150 lux in a living room and on a dining table, 200 on a kitchen's worktop and a desk, 150 in a bathroom, 100 in a bedroom, hall, utility room and on stairs; in the US the IES's (Lighting Handbook, 10th edition, as the DOE gives it) – 3 fc in a living room and hall, 10 in a family room and bathroom, 5 in a bedroom, kitchen, dining room, on stairs and in a garage, 20 on a desk or laundry's work surface; short of it, wanting – a recommendation, not a regulation.

A room's **Services** says its light. The standard lights carry their makers' figures: **Downlight – Recessed** as JCC's V50 (650 lm, 7.5 W), **Batten – LED 1200** as Philips' CoreLine (2500 lm, 18 W). In the US, lamps of 65 lm/W or fittings of 45 (IECC R404.1)

## Load a light's photometric data

Select a light, then Systems → **Light Data**: its maker's IES LM-63 or EULUMDAT file goes into its type – its lumens and watts, and its light in each direction, spread by its symmetry – an IES file's planes from 90° to 270° and a EULUMDAT file's symmetry 3, its planes from C270 round to C90, either side of the 90-270 plane.

The room's light then also gives the direct light, I cos γ / d², at its darkest and brightest point on the working plane.

## Switch the lights

A light and a switch each have a **Switch Wire**: select a switch with the lights it turns on and **Make System** → Switching – two switches on one for two-way. A light no switch controls, or a switch that switches nothing, is wanting; in the US a stair of six risers or more switched at each floor (NEC 210.70(A)(2)(c)) and a light over every stair (210.70(A)(2)).

On the **Electrical Plan** each circuit's run is drawn from fitting to fitting with a home run toward its board and its name, and each switch wire dashed to its lights.

## Smoke alarms where they go

In the UK at least Grade D2 Category LD3 (Approved Document B 1.1): a smoke alarm in the hall and on each landing, on every storey; in the US (IRC R314.3) one in each bedroom, outside each sleeping area and on each storey, and a carbon monoxide alarm outside the bedrooms of a home with a fuel-burning appliance or an attached garage (R315.3)
