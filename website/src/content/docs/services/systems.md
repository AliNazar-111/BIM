---
title: "Systems and fittings"
description: "Place fittings, make and change systems, and draw the services plans."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Place fittings, make and change systems, and draw the services plans. 11 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Pipe and duct fittings

Where pipes or ducts meet, their fittings are worked out from how they meet, and kept to them as they move: two at an angle a bend, straight on at different sizes a reducer (a round duct to a rectangular one a transition), three a tee, four a cross; the runs stop where the fittings take them. A duct's bend at the radius its pressure loss is worked out for (round r/D 1.5, flexible 1.0, rectangular r/W 1.0 in the plane it turns in); a pipe's at one diameter, its sockets over the pipes; the bend at the foot of a discharge stack at 200 at its centre line (Approved Document H 1.26), a branch into a foul pipe swept at 25 – 50 for a branch of 75 or more into a stack as big (1.17) – unless it joins at 45°.

None between two flexible ducts, at a fitting's connector, or where drains meet under an access point. Said in each run's Properties (**Fittings**), drawn in 3D and in sections, duct fittings in plan; counted in the **Pipe Fitting Schedule** and **Duct Fitting Schedule** (a row picks its run); written to IFC4 as IfcPipeFitting and IfcDuctFitting – bend, junction or transition – with their bodies, a port at each end joined to the run's, Pset_PipeFittingTypeBend, Pset_PipeFittingTypeJunction, Pset_DuctFittingOccurrence, Qto_PipeFittingBaseQuantities and Qto_DuctFittingBaseQuantities, in their system's group and classified (copper, stainless and steel pipeline fittings by their own Uniclass codes)

## Put in the services

`Component` tool. **Radiator – 600 x 1000** and **Radiator – 600 x 1600**: click on a wall and the radiator hangs there, its panel 150 off the floor on its valves. **Socket – Double** (at 450) and **Switch – One Gang** (its top under 1200): click on a wall. Both heights are inside the 450-1200 Approved Document M sets for sockets and switches.

**Ceiling Light – Flush** and **Ceiling Light – Pendant** (a rose, flex and shade): click anywhere and the light hangs from the ceiling over that point. Where there is no ceiling, its top is at 2400. It never sticks to a wall, even right beside one. In plan a ceiling light is a crossed circle, a socket a half circle with a stroke for each outlet, and a switch a small circle with a stroke.

Also: **Wall Light** (its middle at 1700, where wall lights go – 1.6 to 1.8 m – not 2 m), **Downlight – Recessed**, **Shaver Socket** (the one socket BS 7671 lets into a bathroom's zone 2), **Consumer Unit – 12 Way** (its switches at 1400, in Approved Document M's 1350 to 1450), **Room Thermostat** (at 1100, in M4(2)'s 900 to 1200 for heating controls), **Towel Rail – 500 x 1200**, **Extract Fan – 100 (15 l/s)** and **- 150 (60 l/s)** (high on the wall, within 400 of a 2400 ceiling), and **Smoke Alarm**, **Heat Alarm** and **Carbon Monoxide Alarm** (they hang from the ceiling as a light does).

A light type has its **Efficacy (lm/W)**, a fan or cooker hood its **Extract Rate (l/s)**. In plan: S, H, CO, EF, SH, CU and T. In IFC: `IfcFan`, `IfcSensor` (smoke, heat, CO sensor), `IfcElectricDistributionBoard` (consumer unit), `IfcUnitaryControlElement` (thermostat); a towel rail as a radiator. The **Lighting Fixture**, **Electrical Fixture**, **Lighting Device**, **Electrical Equipment**, **Mechanical Equipment** and **Fire Alarm Device Schedules** count them room by room.

## Alarm checks

A room shows **Alarms** in Properties where it lacks one, and an alarm placed where the rules don't want it is drawn red with the clearances. In England, Approved Document B asks for at least a Grade D2, Category LD3 system to BS 5839-6 (1.1), and BS 5839-6 sites it: a **smoke alarm** on every storey, within 3 m of every bedroom's door and 7.5 m of every other room's door, on the ceiling 300 from the walls and the lights, and not in a kitchen or bathroom; a **heat alarm** in the kitchen of a house of three storeys or more (LD2, 1.7).

Approved Document J: a **carbon monoxide alarm** in the room with a boiler, a stove or an open fire (a chimney's fireplace), 1 to 3 m from it, 300 from the walls (2.34-2.36, 3.43-3.45). In the US (IRC R314.3): a smoke alarm in every bedroom, one outside it by its door and one on every storey, 3 ft (914) from a bathroom's door and 6 ft (1828) from a cooker (R314.3.1, a photoelectric alarm); a carbon monoxide alarm in a bedroom with a fuel-fired appliance in it (R315.3). **Boiler – Gas Combi** hangs on a wall and goes to IFC as an `IfcBoiler`

## Services checks

With **Clearances** on, a service fitting where the rules don't want it is drawn red and counted with the clearances. Sockets, switches and controls, by their middles: Approved Document M (M4(2)) 450 to 1200 above the floor and 300 from an inside corner (2.30b), heating controls 900 to 1200 (2.30e), the consumer unit's switches 1350 to 1450 (1.18b); for a wheelchair user (M4(3) 3.44b) 700 to 1000 and 700 from a corner; under the ADA, within reach – 15 to 48 in (381 to 1219; 308).

A radiator or towel rail with its top less than 50 under the sill of the window over it (its makers ask 50); an extract fan more than 400 under the ceiling (Approved Document F 1.20b); a light whose lamps give under 75 lumens a watt (Approved Document L 6.58). A room shows **Services** in Properties where it asks something of them: the extract it has against Approved Document F's Table 1.1 – a kitchen 30 l/s with a cooker hood or 60 without, a bathroom 15, a WC 6 (or a window to open), a utility room 30 – or, in the US, the IRC's 100 cfm from a kitchen and 50 from a bathroom (or a window of 3 sq ft, R303.3) (M1505.4.4); and in the US a light in every habitable room, kitchen and bathroom (NEC 210.70(A)(1)) and every hallway, stairway and attached garage ((A)(2)) – not a closet, pantry, laundry or porch – and in its living spaces – kitchen, living, dining and family rooms, dens, bedrooms – a receptacle within 6 ft (1829) of every point along its walls, measured round the room between its doorways (NEC 210.52(A)) – "1 wall space with a point more than 6 ft from a receptacle"; a hallway 10 ft long or more one receptacle at least (210.52(H)), an attached garage one where its cars park (210.52(G)(1)), the laundry one within 6 ft of the washer (210.52(F), 210.50(C))

## Place a fitting of the services

Systems tab → **Fitting**: a menu of every fitting with services by category – plumbing fixtures, mechanical and electrical equipment, sockets, switches, lights, alarms – picking one starts placing it. Each has its **connectors**, where a pipe, duct or cable joins it, sized as a home's are in the UK: a basin's 15 mm hot and cold and 32 mm waste, a bath's 22 mm taps and 40 mm waste, a WC's 15 mm supply and 100 mm soil, a radiator's 15 mm flow and return, a combi boiler's heating flow and return, hot water, cold main, gas, condensate and fused spur, a socket's or light's power, an extract fan's duct.

New equipment for systems to run from: **Hot Water Cylinder – Unvented 210 l** (cold in, hot out, the boiler's coil, its immersion heater), **Stop Valve – Incoming Main**, **Gas Meter Box – Surface**, and **Boiler – Gas System** – a boiler type's **Hot Water** is Combi (it heats its own as it is drawn) or Cylinder. And for the heating: **Heat Pump – Air Source 7 kW** (its 28 mm flow and return out of the back, its power) and **Underfloor Heating** loops (16 mm flow and return) – see Heat a room.

Select a fitting and its connectors show as dots in their system's colour, ringed red where not connected; Properties lists the **Systems** it is on and what it is **Not Connected** to.

## Make a system

Select fittings – basins, radiators, sockets, and what feeds them if you like – then Systems → **Make System**. Where they could make more than one kind, pick it: **Cold Water**, **Hot Water**, **Heating** (a zone), **Foul Water**, **Gas**, **Extract Air**, **Power** (a circuit) or **Fire Alarm** (the smoke alarms' interlink).

Fittings with a free connection of the kind go on it; equipment able to feed it – a boiler, a cylinder, the stop valve, the gas meter, a consumer unit – is its source, picked with them or found where the model has only one. Pipes and ducts already drawn to its fittings, on no system yet, go on it with them – as they do when Edit System puts a fitting on a system or Pick Source picks what feeds it.

A fitting is on one system of a kind at most, as IFC4 has it; a consumer unit feeds any number of circuits and a boiler any number of heating zones, a stop valve or a combi's hot water one system. A circuit's **Circuit Use** – ring final, radial, lighting, cooker, shower, immersion heater, heating, alarms – is worked out from what is on it: lights with smoke alarms on them the lighting, an electric shower's own circuit a shower's; one whose use nothing settled is worked out again as fittings are clicked on it.

A system copied with its fittings is named the next of its kind. The system is selected: Properties gives its name, source, fittings, the rooms it serves and what is **Wanting**

## Change a system

Select a system (in the System Browser) or a fitting on one, then **Edit System** and click fittings on and off it – Esc when done – or **Pick Source** and click what feeds it. Each change is a step to undo; Delete takes a system away and leaves its fittings. A system copied with its fittings is a system of the copies.

## See every system

Systems → **System Browser**: each system by discipline – mechanical, electrical, plumbing – with its colour, fittings and source; the fittings **Not connected**; and what is **Wanting**, with the rule asking for it. Pick anything to select it.

## What the services are checked against

A washbasin, bath, shower or kitchen sink not on a cold or hot water system: Approved Document G asks for wholesome water (G1) and heated wholesome water (G3) there. Its waste on no foul water system: Approved Document H (H1) carries appliances' foul water to an outfall. A smoke or heat alarm not on a circuit, or not linked to the others: BS 5839-6, which Approved Document B (1.1) follows, has them mains powered with a standby supply and linked so that one sounding sets off the rest – in the US, IRC R314.6 and R314.4.

A heating zone with no room thermostat on it, and a single zone where the rooms come to 150 m² or more: Approved Document L (2021) gives each zone its own time and temperature control, and two zones at least to a new dwelling of 150 m² or more. A system nothing feeds, and equipment feeding nothing, are wanting too.

## Draw the services plans

Systems → **Mechanical Plan**, **Electrical Plan** or **Plumbing Plan**, or Project Browser → **Services Plans**: each storey's plan of a discipline, a view of its own with its own scale and settings, that goes on sheets like any plan ("Ground Floor Electrical Plan"). The building is drawn faint and the discipline's fittings in its colour – plumbing blue, mechanical orange, electrical magenta – with any not connected yet in red.

## Services to IFC

Each fitting's connectors go out as `IfcDistributionPort`s nested in it, placed where they are and pointing the way the flow goes, typed pipe, duct or cable and by what they carry; each system as an `IfcDistributionSystem` – domestic cold and hot water, heating, drainage, gas, exhaust, a signal line for the alarms – serving the building, its fittings assigned to it and hosted at its source's port; each circuit as an `IfcDistributionCircuit` (lighting or electrical), aggregated into its consumer unit's power system. The cylinder as an `IfcTank`, the stop valve an `IfcValve` (stopcock), the gas meter an `IfcFlowMeter`
