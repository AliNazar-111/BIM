---
title: "Ventilation"
description: "Heat recovery, natural and extract ventilation, and ducts through fire-separating walls and floors."
sidebar:
  order: 5
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Heat recovery, natural and extract ventilation, and ducts through fire-separating walls and floors. 7 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Ventilate a home with heat recovery

Systems → **Fitting** → Mechanical Equipment: **Heat Recovery Unit – 75 l/s** (its supply, extract, intake and exhaust spigots on top, its condensate and power; its **Most Airflow**, **Available Pressure** and **Heat Recovery Efficiency** from its maker's data) on a wall; → Air Terminals: **Supply Valve – 125** and **Extract Valve – 125** in the ceilings, **Outside Terminal – 125** on the outside wall (click on the wall's outer half).

Select the unit with the valves or terminals and **Make System**: a supply, an extract and an outside air system, each fed by the unit. Each room's air follows Approved Document F (2021): a kitchen, utility room, bathroom or WC – by its sink or cooker, machines, bath or shower, WC, or its name – extracted at Table 1.2's high rate (13, 8, 8, 6 l/s; 1.70); each habitable room supplied, the supply shared by the rooms' volumes (1.67); the whole running continuously at the whole dwelling rate – 0.3 l/s a m² of floor, or Table 1.3's by the bedrooms, 19 for one, 25 for two, 31 for three (1.24, 1.69) – balanced.

Wanting, in the System Browser: a habitable room with no supply valve, a wet room with no extract valve, a unit moving less than the rooms want at the high rate, a supply short of the whole dwelling rate. A wet room's **Services** says "extract 13 l/s by heat recovery" rather than asking for a fan. In the US, the whole-house rate is IRC M1505.4.3's (0.01 cfm a sq ft and 7.5 for each bedroom and one more), a kitchen extracted at 25 cfm and a bathroom at 20 (Table M1505.4.4). The System Browser gives the ventilation's supply against the whole dwelling rate.

## Ventilate naturally, with background ventilators

With no heat recovery unit and no continuous extract, a home is ventilated naturally: intermittent fans in the wet rooms (as the earlier rounds have them) and background ventilators to let the air in – a window type's **Trickle Vent (mm² equivalent area)** in Edit Type, and → Air Terminals: **Background Ventilator – 5000 mm²** (its **Equivalent Area (mm²)**) on a wall.

A fan or ventilator on an outside wall's outer face counts for the room inside. Wanting, by Approved Document F (2021): a room with an outside wall with less than Table 1.7 asks – a habitable room or kitchen 8000 mm² in a home of more than one storey, 10,000 in a home of one, a bathroom 4000 (1.52); fewer than five ventilators in the habitable rooms and kitchen, four in a home of one bedroom (1.57); a ventilator less than 500 mm from a fan in the same room (1.55)

## Ventilate by continuous extract

→ Mechanical Equipment: **Extract Fan – Continuous dMEV** in each wet room – running at its **Continuous Rate** (8 l/s) and boosting to its **Extract Rate** (15) – or **Extract Unit – Central MEV 60 l/s** with **Extract Valve – 125**s in the wet rooms on an extract system it feeds. The extract runs continuously at the whole dwelling rate at least (1.62), each wet room reaching Table 1.2's high rate (1.63), and a wet room's **Services** says "extract 8 l/s continuously, 15 at the high rate".

Background ventilators of 4000 mm² in each habitable room, none in the wet rooms, and one for each bedroom and two more (1.64). A through-wall fan stands on its own; it goes on an extract system only where it is ducted with others.

## Draw and size ducts

Systems → **Duct**: click a spigot – the unit's, a valve's, an outside terminal's – the end of a duct or a point along one, then where the duct goes; it runs level at the **Offset** on the option bar (2.6 m to start), rises or drops to what it ends at, tees into a duct where it meets one, refuses one carrying other air, and puts what it reaches on its system – an outside terminal takes any air out or in.

Its type: **Round – Galvanised Spiral** (BS EN 1506's 100 to 315), **Round – PVC Rigid** (100, 125, 150), **Flat Channel – PVC** (110 x 54, 204 x 60, 220 x 90) or **Flexible – Insulated**; a run starts at the size as much air passes through as the spigot. In plan each duct is its two sides washed in its system's colour – supply blue, extract violet, outside air green – flexible dashed, one rising or dropping its outline crossed; round or a box in 3D and in sections.

Its Properties say what it carries: "22.0 l/s at 1.79 m/s, losing 0.47 Pa/m; Supply 1's furthest valve 36 Pa – 3 along the ducts, 1 at the bends and tees, 33 through the valve – of 60 allowed" – along the ducts by Darcy-Weisbach with Colebrook's friction for air, galvanised steel 0.15 mm rough, PVC 0.007, flexible 3; at each bend and tee its velocity pressure times ASHRAE's loss coefficient (a smooth round bend 0.15 at 90°, a flexible one 0.22, a rectangular one by its proportions, each by its angle; a supply's tees diverging and an extract's converging, by how the air divides); and through each valve its maker's loss at its rated airflow, as the square of the air – the supply valve 27 Pa at 20 l/s, the extract valve 23, Trox's at their middle setting (each type's **Pressure Loss (Pa)** and **At Airflow (l/s)**).

**Size Ducts** sizes each system's ducts by equal friction to what is left of Approved Document F's limit on a system's designed static pressure (2026 edition, Table 1.8, in force from 24 March 2027 – 60 Pa up to 37 l/s, 110 to 53, 160 above) once the bends, tees and valves have theirs, over its longest run, and no faster than 2.5 m/s, as UK installers keep a home's ducts for quiet (a practice, not a regulation).

In the US a duct says its cfm, fpm and friction in in. w.c. per 100 ft, is sized no faster than ACCA Manual D's recommended velocities (Table 3-1: a rigid supply trunk 700 fpm, a branch 600, a return trunk 600, a return branch 400) to its unit's available pressure, and is wanting above Manual D's maximum; a valve with no maker's loss loses Manual D's 0.03 in. w.c.

Wanting: a system over its limit, or over its unit's available pressure – in the UK the less of the two sizes it; flexible duct anywhere but the last connection to a valve, or that connection longer than 1.5 m, its pieces together (1.77); ducts not joined, valves not reached – and with nothing feeding the system yet, only valves no duct meets.

A converging tee's straight run loses by the air joining it from the branch; a heat recovery unit is asked to move its valves' air, not what fans in the same rooms extract. The **Duct Schedule** lists them by system, with their size, length, fire protection and cost.

## Ducts through fire-separating walls and floors

Where a duct passes through a compartment wall – a **Party Wall**, a type marked Separating – or a compartment floor – a floor type marked **Separates Dwellings (Compartment Floor)** in Edit Type – its **Fire Protection** in Properties keeps it fire-separating, as Approved Document B (9.12) has it: a **Fire damper**, a **Fire and smoke damper**, or **Fire-resisting duct or enclosure**; none, and it is wanting.

A kitchen's extract is never protected by a damper – grease clogs them (9.15) – only by fire-resisting duct. A damper's **Damper Rating (minutes)** is 60 at least, or as long as the wall or floor resists fire (9.20, 9.21). A system serving homes on both sides of the wall or floor has its dampers released by smoke detection as well as heat – fire and smoke dampers (9.14) – and any system with fire and smoke dampers has a → Fire Alarm Devices: **Duct Smoke Detector** in its ductwork to close them (9.8, 9.22).

In a house with a storey more than 4.5 m up, a duct through the protected stair's enclosure is rigid steel (2.9 b), and a system serving the stair serves nothing else (2.9 c). A damper is drawn across the duct in the wall in plan, and goes out to IFC as an `IfcDamper` in the wall or floor – a fire damper or a fire and smoke damper.

## Insulate intake and exhaust ducts

A duct's **Insulation (mm at 0.04 W/mK)** in Properties, drawn as a dashed outline round it in plan. Approved Document F (2026 edition, 1.83) insulates an intake or exhaust duct running in the heated home with 50 mm, vapour sealed, and one in a cold loft – over a ceiling with its insulation on it, under a roof with none – or elsewhere outside the heated home with 25; less, and it is wanting.

In the US every duct outside the conditioned space is insulated, R-8 in an attic and R-6 elsewhere (R-6 and R-4.2 under 3 in), as IECC R403.3.1 is reported.

## Ventilation in the heat loss

With a heat recovery unit feeding the valves, the heat loss takes each room's supply and extract running continuously – the least air change made up by them first – and the air supplied comes in at the outside temperature raised by the unit's efficiency of the way to the extract's: at 90%, -3 °C outside and the extract at 21.4, at 18.9 °C (BS EN 12831-1 6.3.3.7).

With continuous extract the air extracted and not supplied comes in through the envelope from outside, the ordinary leakage less the more the ventilation is unbalanced (6.3.3.3): in the walkthrough's two-room home, 24 l/s extracted takes the air's loss from 870 W to 1,402. The Heat Loss window says which.
