---
title: "Heating and energy"
description: "Heat loss and US loads, radiators, SAP 10.3, overheating, heating and gas pipes, and sprinklers."
sidebar:
  order: 4
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Heat loss and US loads, radiators, SAP 10.3, overheating, heating and gas pipes, and sprinklers. 14 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Work out the heat loss

Systems → **Heat Loss**: every room's heat loss at the design conditions, as BS EN 12831-1 works it and MCS MIS 3005-D asks. Each room is kept at its **Design Temperature** – by its use, a new home's 21 °C and a bathroom, shower room or en-suite 22 (the CIBSE Domestic Heating Design Guide 2026, Table 2-2, age band K on, as MCS's heat load calculator has it); a garage, loft or porch not heated; in the US 68 °F (IRC R303.10) – or as typed in its Properties ("18", "Unheated", "By its use").

Through each side of it, the wall along it, less its windows and doors, each at its own U-value; the floor under it and the roof or the storey over it – each U with 0.08 W/m²K for thermal bridges where it faces outside or the ground and 0.05 where it faces another space – times the difference to what is beyond: outside, the design temperature; under a solid ground floor the annual mean, under a suspended one (timber, beam and block) outside (MIS 3005-D 5.5.1 c, d); a floor over open air – nothing under it, no floor and no room – and a ceiling under a floor with no roof over it, a terrace, outside; a neighbour's, a garage or a space with no room in it at the annual mean; another room at its own temperature.

A ceiling is under the roof only where no floor comes between them. The air by the standard's method: 0.05 of the **Air Permeability** at 50 Pa over the room's share of the envelope, doubled for the side facing the wind but no more than the whole home's, and at least half an air change an hour in a room with an outside wall; 0.34 W a kelvin each m³/h.

The plan's Properties, nothing selected, set what it is worked to: the **Heating Design Location** – the nearest of CIBSE Guide A's 14 UK stations at its 99.6% temperature (London -3.0 °C, Glasgow -5.6), 0.6 °C colder for each whole 100 m the **Site Altitude** is above it, the ground at the nearest station's annual mean (Heathrow 11.3) – the US **Winter Design Temperature** from the jurisdiction's Table R301.2, and the **Air Permeability**, 8 m³/h·m² to start, the most Approved Document L lets a new home have (Table 4.1); the building's **Heat Load** is shown with them.

The window lists each storey's rooms with their surfaces, U-values, areas and watts, the air, and anything not known (a U-value whose materials have no conductivity, a window or door type with no U-value – taken as the wall it is in – a room with no floor or roof found). A room's name says it is not heated as a whole word: a shed, not a furnished room.

## Work out a US house's heating and cooling loads

In a US project Systems → **Heat Loss** opens **Heating and Cooling Loads**, worked by ASHRAE's residential load factor method (Handbook – Fundamentals 2021, chapter 17), which IRC M1401.3 takes as another approved method beside ACCA Manual J. The plan's Properties, nothing selected, take what it is worked to: the **Winter Design Temperature**, the **Summer Design Temperature** (the 1% dry bulb) and its coincident **Summer Wet Bulb**, the **Summer Daily Range**, the site's **Latitude** and **Site Altitude**, **True North** on the plan, the envelope's **Air Leakage** at 50 Pa, and where the heating and cooling **Ducts Run** – in what is conditioned, an attic, a basement or a crawlspace – their **Insulation** and whether **Sealed to 5%**.

In winter each room at 68 °F loses through its surfaces as before but a window's or door's rated U-factor taken whole, a slab at its exposed edge (F_p 0.68 Btu/h·ft·°F, 0.50 insulated, chapter 18 Table 24); the air as the leakage area its air leakage gives (0.055 sq in a cfm at 50 Pa) driven by the stack and the wind (Table 5's IDF), with the ventilation's balanced and unbalanced flows and a heat recovery unit's efficiency, shared among the rooms by their volume; and the ducts' losses outside what is heated (Table 6).

In summer, at 75 °F and 50% inside, each surface's gain is its area times its cooling factor – a wall's or door's, a roof's or a ceiling's under an attic by its roof's solar absorptance, a floor's over the air or a crawlspace (Table 7), a slab taking heat away; a window's by the peak sun on its exposure at the latitude (Table 10), an insect screen on one that opens, the share of it the eave over it shades (Table 12's shade line factors), its SHGC, light drapes half closed and its exposure's solar load factor (Table 13); the air's sensible and latent gain by the moisture the wet bulb gives; the people and appliances, 464 + 0.7 A + 75 per occupant sensible, in the kitchen and living rooms, and their latent; and the ducts' gain.

The window gives the heating load, the cooling load in Btu/h and tons, sensible and latent, each room's summer gain beside its winter loss, and what cools it; a room's Properties give its **Cooling Load**. A heat pump's type has a **Cooling Output**, the template's **Heat Pump – Air Source 3 ton** 36,000 Btu/h, checked as ACCA Manual S sizes it: no less than the cooling load and no more than 115% of it – 125% where the heating is the larger – a furnace or boiler 100 to 140% of the heating.

## Heat a room

A radiator's or towel rail's type has its **Heat Output at ΔT50** and **Output Exponent n** from its BS EN 442 test – the template's double panel radiators 1,732 W at 1000 long and 2,771 at 1600 (n 1.33), the chrome towel rail 379 W (n 1.28), as Stelrad's are tested – and it gives that times (the mean water temperature over the room / 50)^n: a 600 x 1000 gives 839 W at 55/45 °C in a 21 °C room.

**Underfloor Heating – 16 mm at 150 in Screed** and **at 200** heat the whole floor of the room they are put in: so many W/m² for each kelvin the mean water is over the room (3.35 and 3.05, Grant's Uflex tables for a 45 mm screed under a 1 tog covering), up to BS EN 1264's limit – the floor no more than 9 K warmer than the room where people are, about 100 W/m² – its surface temperature by the standard's curve.

Each radiator's and loop's **Output at Design** is in its Properties, each room's **Heated By** in its own, and **Size Radiators** makes each room's radiators the shortest single or double panel, as high as they are, that give its heat loss between them at their zone's temperatures – from Stelrad's Compact range, 450 and 600 high, 400 to 1800 long – as one step to undo, the pipes to their tappings carried with them; a room even the longest will not heat is said. An underfloor loop's type with no limit of its own is kept to BS EN 1264's.

## Heat sources and what the rules ask of the heating

A heating zone's **Flow** and **Return Temperature** are in its Properties – a boiler's 55/45 °C to start and a heat pump's 45/40, Approved Document L's notional dwelling's flows (Table 1.1). Systems → **Fitting** has **Heat Pump – Air Source 7 kW** to feed zones from beside **Boiler – Gas Combi** (24 kW) and **Gas System** (18 kW); each has its **Heat Output**, a cylinder its **Coil Output**.

Wanting, in the System Browser: a room whose radiators, towel rails and floors give less than it loses at its zone's temperatures (BS EN 12831-1, MCS MIS 3005-D; in the US R303.10's 68 °F), and a heated room nothing heats; a zone designed to flow over 55 °C (Approved Document L 5.10); a heat pump giving less than the heat load of the rooms it heats – the whole building's where it heats them all (MIS 3005-D 5.5.1 e, Approved Document L 5.12), a boiler too (5.8); a floor at its limit with heat still wanted, a loop over 100 m of pipe, a flow over 55 °C onto a cement screed (the Danfoss underfloor handbook).

The Heat Loss window gives each source's output against its load, each zone's pump duty along its index circuit, and the home's hot water – 45 litres a day for each of the bedrooms and one more (MIS 3005-D 5.6.2)

## Rate the home's energy: SAP 10.3 and the Future Homes Standard

Systems → **Energy Rating**: the home's SAP 10.3 rating (12 June 2026 issue) and whether it meets the Future Homes Standard – S.I. 2026/335 and Approved Document L Volume 1, 2026 edition, in force for new homes in England from 24 March 2027, SAP 10.3 its only approved method so far. The worksheet is worked month by month in the UK average climate (Appendix U): the air through the envelope, its openings and the ventilation system (section 2, a home ventilated naturally taken no tighter than 3 m³/h·m² for the regulations); each surface's area by its U-value, glazing with its curtains allowed for, an integral garage's or other unheated space's resistance (Table 3.1), a party wall by Table 3.10, and the thermal bridges by their junctions; the hot water by Appendix J – showers at their flow, 8 l/min at least, baths, the 125-litre target, electric showers at 9 kW at least – with its distribution, cylinder, primary circuit and combi losses and any waste water heat recovery; the people, lights (Appendix L), appliances, cooking, pumps and the water's gains; the sun through each window at its orientation and tilt (U3, Tables 6b to 6d); the mean internal temperature of the living area and the rest by Tables 9 to 9c, a heat pump heating for longer by its plant size ratio (Appendix N, Table N5); the space heating October to May, the cooling June to August; the fuel each takes, the fans, pump and flue fan (Table 4f), the lighting and the solar electricity used in the home and sold (Appendix M, the battery's share by β); and their cost, emissions and primary energy by Table 12's 10.3 factors – electricity 0.086 kgCO2e and 1.969 kWh primary a kWh, gas 0.214 and 1.12 – giving the SAP rating and environmental impact rating on their A to G bands (sections 13 and 14), the dwelling emission and primary energy rates with reduced gains (Table 5 note 3), and the fabric energy efficiency under section 11's conditions.

The targets are the notional home's (Appendix R): the same size and shape, walls 0.18, floors 0.13, roofs 0.11, windows 1.2, roof windows 1.2 upright, rooflights 1.7, doors 1.0, glazing at most a quarter of the floor area, its junctions at Table R2's ψ, 4 m³/h·m² with decentralised extract at 0.15 W/(l/s), an air source heat pump at 250% for heating and hot water, the home's cylinder or one sized to its demand, waste water heat recovery on two or more storeys, lighting at 120 lm/W, and the home's solar arrays up to 40% of the ground floor over 4.5 kWp.

Beside the three rates the window checks Table 3.1's limiting U-values (area-weighted: roofs 0.16, walls 0.26, floors 0.18, party walls 0.20, windows and curtain walling 1.6, rooflights 2.2, doors 1.6) and air permeability (8.0), heating and hot water only from fuels at or below 0.086 kgCO2e and 1.969 a kWh (4.4 – gas fails), Table 5.6's fan powers and 73% heat recovery (5.55), fixed lights at 105 lm/W (5.57), and requirement L3: the arrays' output against 0.22 kWp a m² over 40% of a house's ground floor at 45° facing south-east (5.73), a flat's left to the block (5.74).

It is all read off the model: the heated rooms' floor area and volume, with the floor under the partitions between them (measured to the inside of the outside walls, box 4); each surface from the heat loss; each junction measured round the rooms – lintels, sills and jambs from the windows and doors, the ground, exposed and intermediate floors, eaves and gables by whether the roof keeps level or rises along the wall, at ceiling or rafter level, flat roofs, corners outward and turned in, party walls meeting the envelope, a roof window's head, sill and jambs, a rooflight's kerb; the heat the walls and floors hold from their layers (κ to half their thickness, their insulation or 100 mm); the living room by its name; the heat pump or boiler, its zones, thermostats and emitters (Tables 4d and 4e); the cylinder; the ventilation – heat recovery, central or decentralised extract, or natural with its intermittent fans and hoods, and any chimneys; the showers, baths and lights; and the solar array on each roof.

What the model does not say is set in the window – overshading, sheltered sides, how the junctions' ψ are taken (the notional home's Table R2 to start, as details designed and calculated to them, SAP's Table K1 defaults, or a y-value), each junction's own ψ typed beside it from its calculated detail, shower heat recovery, a battery, and whether it is a flat – as one step to undo; what had to be taken – a heat pump's efficiencies not given, no thermostat, no cylinder, a U-value missing – is listed.

A heat pump's or boiler's type has its **Seasonal Efficiency, Heating** and **Hot Water** (the template heat pump 320% and 240%; none given, SAP's Table 4a or 4b default), a cylinder its **Volume** and **Declared Heat Loss** (the template's 210 litres, 1.45 kWh a day), a fan or unit its **Specific Fan Power** (the template's dMEV 0.15, central extract 0.4, MVHR 0.75 W/(l/s)); a roof its **Solar PV (kWp)** and **Solar PV Overshading** – laid on its face turned most to the south, on a flat roof on frames facing south at 30° – and a roof window type its **U-value** as fitted and its **Solar Heat Gain**.

Roof windows now count in the heat loss: each in the roof over a room, in its slope at its pitch and facing, the roof that much less; in the US as skylights. The window gives the worksheets of the home and of its notional twin box by box, its surfaces and its arrays; anything picked is selected in the model. Taken in place of the Product Characteristics Database: a heat pump's or boiler's efficiencies as given, a heat pump's with SAP's in-use factors (N3.6, Table N8), and a fan's power and heat recovery as in use; a heat pump's plant size ratio 1 where its output is not given.

**True North** is now in an English project's Properties too, and a US cooling load turns windows by it the right way.

## Check a new home for overheating: Approved Document O

Systems → **Energy Rating**, below the SAP rating: requirement O1 for a new home by Approved Document O's simplified method (2021 edition, unchanged by the Future Homes Standard). The location is the high risk one when the postcode – typed in the window, or the one in the project's **Address** – is among the 207 London districts of Appendix C's Table C1, or central Manchester's (C3); it can be set to moderate or high risk instead.

The home is cross-ventilated when it opens on opposite façades (1.4). Its glazing – the glass inside each window's and glazed door's frames, roof windows included – is checked as a share of its floor area, measured to the inside of its outside walls, against Table 1.1 or 1.2 by the façade with the most of it, and the most glazed room's against the room limit, an open-plan room counted no deeper than 4.5 m from its glazing; of two façades with as much glass, the one allowed less.

In the high risk location the glazing between north-east and north-west via the south must be shaded (1.9): external shutters with means of ventilation, glass of g-value 0.4 or less and light transmittance 0.7 or more, or on a due south face an overhang cutting off the sun above 50°, read off the roof's eaves. The free area to remove heat is each opening's equivalent area by Appendix D's Tables D1 to D9 – each light by its height, width and how far it opens: side-hung and tilt-and-turn 90°, top-hung 30°, bottom-hung 15°, a sash or slider half of it, a centre-pivot roof window 20°, a glazed door's leaves 90°, between the tables' sizes and angles in proportion – against the greater of Table 1.3's or 1.4's share of the floor and of the glazing, and each bedroom's at night against its share of the bedroom's floor.

A window whose opening part is lower than 1.1 m above the floor on an upper storey opens only 100 mm (3.9) unless a guarding railing of 1.1 m stands in front of it, and a ground floor bedroom's only 100 mm at night on a lockable restrictor (3.6) unless it has external shutters (3.7); the entrance door is taken shut. Ticking **Noisy at night** says the simplified method cannot show compliance and dynamic thermal modelling to TM59 is wanted (3.1 to 3.3).

The window gives each check, each room's glazing and night free area, and each opening's glass and equivalent area by day and at night; anything picked is selected in the model. The location, postcode, shutters and noise are kept with the energy settings as one step to undo.

## An energy and overheating report

**Report...** in the Energy Rating window writes a PDF of A4 pages to hand on – to the client, to the energy assessor, to building control as the design stands: the home's SAP and environmental impact ratings on their bands, its running costs, space heating and hot water; its emission, primary energy and fabric energy efficiency rates against the notional home's targets and each thing Approved Document L 2026 asks, met or not; the home as SAP takes it, its fabric surface by surface, its junctions with their ψ, its solar arrays; what was taken that the model does not say; its overheating by Approved Document O's simplified method, room by room and opening by opening; and the five worksheets box by box as appendices.

Its tables carry on over the page under their heading rows, and every page is numbered of the whole. It says plainly that it is a design-stage calculation, not an accredited assessor's: the as-designed and as-built SAP calculations and their BREL reports are theirs. PDFs – this report and the sheets – are now written deflated, a fifth the size or less.

## Size the heating pipes

Draw the flow and the return with **Pipe** from the boiler's or heat pump's connectors to each radiator's, as water pipes are drawn. A run started on a return connector – the boiler's way in, a radiator's way out – or on a return pipe is the return: dashed in plan, its **Flow or Return** in Properties, it runs over the flow without teeing into it and will not end on a flow connector ("That is the flow: this pipe is the return"), and the flow likewise.

Each heating pipe carries the output of what is beyond it at its zone's temperatures – the water that heat over its specific heat and the zone's drop – and its Properties say so: "1,640 W beyond it: 141 l/h at 0.25 m/s, losing 81 Pa/m". **Size Pipes** sizes the heating as well as the water: each pipe the smallest of its material, 15 mm or more, that keeps the water to 1.0 m/s (1.5 over 50 mm) and its loss to 300 Pa a metre – Darcy-Weisbach with Colebrook's friction (Swamee and Jain's fit), the water's density and viscosity at the zone's mean temperature, copper 0.0015 mm rough, PE-X 0.007, galvanised steel 0.15; a pipe too small for what it carries is wanting.

The index circuit – the radiator whose water loses the most along the pipes out and back – gives the pump its duty.

## Size the gas

Place the gas meter and the appliances – a boiler, **Cooker – Gas 600**, **Gas Fire – Inset 600**, and in a US project **Range – Gas 30 in**, **Water Heater – Gas 50 gal**, **Dryer – Gas 27 in** or **Fireplace – Gas Direct Vent 36 in** – select them and **Make System** → Gas, then draw the gas pipes from the meter with **Pipe**.

Each appliance type has its **Gas Input** (kW gross, Btu/h in the US): its maker's maximum heat input, a combi boiler's on hot water; a boiler or a fire with none is taken at the IRC's estimate for its kind (Table G2413.2), and a cooker, water heater or dryer with one burns gas rather than electricity – its gas connector takes the place of its element, and it is left out of the NEC's dwelling load.

Every appliance runs at its full rate together. **Size Pipes** sizes each gas pipe: in England so that no appliance's gas comes to it more than **1 mbar** below the meter's outlet, as BS 6891 asks – the pressure each pipe loses worked out for natural gas in its bore, its elbows and tees counted as so much more pipe – and in the US by the IRC's **branch length method** (G2413.4.2), each section on the row of **Table G2413.4(1)** for the longest run through it, in Schedule 40 steel pipe or copper tubing.

A gas pipe's **Carries** says its kW, m³/h, speed and what it loses, and the system's **Gas Load** its appliances, their gas and the furthest one; an appliance short of pressure, a meter asked for more than a home's U6 passes (6 m³/h), gas in plastic pipe above the ground and pipe over BS 6891's 35 mm are listed with the services' problems.

A boiler, gas fire, gas water heater or dryer wants a carbon monoxide alarm in its room, 1 to 3 m from it (Approved Document J 3.43, 3.45); a cooker does not. An appliance's **Flue (gas)** says how it takes its air – as usual a boiler and a water heater room-sealed, a gas fire open-flued, a cooker flueless: an open-flued one wants 500 mm² of permanent vent to outside a kW of its net input over 7 kW (Approved Document J, BS 5440-2), its room's background ventilators counted as air bricks that do not close and a window's trickle vent not; in a kitchen, the kitchen's extract fan or cooker hood drawing no more than 20 l/s, or it draws the flue's gases back into the room (Approved Document J 1.20 a), and a spillage test with the fans running (1.21); a flueless one a window in its room that opens, and a flueless water heater a room of 5 m³ at least (3.9)

## Fire sprinklers

Tick **Sprinklers Throughout** in the project's Properties, then place **Sprinkler – Residential Pendent** on the ceilings – hung from the ceiling over where it is put, as a light is – and the **Sprinkler Valve Set – 1 in** where the supply comes in; select them and **Make System** → Fire Sprinkler, and pipe them with **Pipe** in the ceiling void.

A sprinkler's type has its listing: the square it covers (16 x 16 ft), the flow it asks there (13 gpm, 49 l/min), its K-factor and the temperature it opens at – ordinary 68 °C, or **Intermediate** 79 °C; a valve set's type its supply's pressure, or in the US the project's water pressure is taken. Every room is to have sprinklers but a small bathroom or cupboard – in the US as **IRC P2904.1.1** leaves out bathrooms of 55 sq ft, closets of 24, garages and porches – and every point of its floor within the square of one; in the US none covers more than 400 sq ft, each is kept **Table P2904.2.2**'s distance from a range, oven, boiler, water heater, fireplace or light and is an intermediate temperature one closer in, and a pendent within 3 ft of a ceiling light is obstructed.

The room asking most of the supply – its one sprinkler, or two each at its highest flow, as **P2904.4.2** has it – is worked back to the valve set by Hazen-Williams, with its fittings and its height, against the supply; **Size Pipes** takes the pipes up until the supply meets it. The system's **Sprinkler Design** gives the flow, the 10 minutes it runs for (7 for a US home of one storey under 2,000 sq ft) and the water that takes.

Sprinklers are scheduled, costed under NRM1 5.11 and in IFC4 as fire suppression terminals on a fire protection system.

## Heating in files and IFC

Everything above is saved with the project; a project from before keeps its radiators', towel rails' and boilers' outputs from the library's of the same name and size. In IFC4 each space has `Pset_SpaceThermalDesign` with its **TotalHeatLoss** and **HeatingDryBulb**; radiators and towel rails go out as `IfcSpaceHeater`s (radiator) with their **OutputCapacity**, underfloor heating as a user-defined space heater, the heat pump as an `IfcUnitaryEquipment` ("Air source heat pump"); the project's units have watts and degrees Celsius.

A space's **GrossPlannedArea** now goes out in square metres, as its unit says – it went out in square millimetres before.

## Cool a building with chilled water

Systems → **Fitting** → Mechanical Equipment: **Chiller – Air-Cooled 100 kW** (its **Cooling Output**, **Chiller Kind** – air-cooled, water-cooled or absorption – and **SEER**, its chilled water flow and return sized for its water at a 6 K rise, 76.1 mm steel for 100 kW, and its power), **Fan Coil Unit – Ceiling Void 3.0 kW** in the ceiling void (its cooling, airflow and **Specific Fan Power**; its flow and return, condensate and power) and the four-pipe one heating too (its **Heat Output**, and a heating flow and return that put it on a heating zone as a radiator is), and **Chilled Beam – Passive 1200, 400 W** and **Active 2400, 1200 W** in the ceiling (an active one's **Primary Air** and its supply air spigot); in a US project **Chiller – Air-Cooled 30 ton** and **Fan Coil Unit – 400 cfm**, rated in tons and Btu/h.

Select the chiller and what it cools and **Make System** → **Chilled Water**: its **Flow** and **Return Temperature** are 6/12 °C to start, 14/17 °C for a system of chilled beams alone – warm enough not to wet the ceiling – and 44/56 °F in the US; set either and the other keeps the rise. Its **Cooling Load** says what its fan coil units and beams cool, and what share of the chiller's output all the chiller's systems take.

In England a chiller is held to Approved Document L Volume 2's Table 6.6 (6.33): its SEER at least 4.0 air-cooled under 400 kW and 4.5 above, 5.0, 6.0 and 6.5 water-to-water by size, an absorption chiller's full-load EER 0.7 – warned where it is lower or not given; a fan coil unit's specific fan power at most 0.4 W/(l/s) by Table 6.9 (6.52), outside a home.

Chillers, fan coil units and chilled beams are in the asset register with their upkeep, classified by Uniclass (Pr_60_60_13 chillers by kind, Pr_70_65_03_29 fan coil units, Pr_70_60_14 passive and active climatic beams), costed under 5.6 and UniFormat D3030.

## Size and insulate the chilled water

Draw the flow and the return with **Pipe** from the chiller's connectors as the heating's are – side by side, never joining, the return dashed – and **Size Pipes** sizes each for the cooling of the fan coil units and beams beyond it over the system's rise, as heating pipes are: Darcy-Weisbach at the water's mean temperature, within 1.0 m/s (1.5 over 50 mm) and 300 Pa a metre.

Approved Document L Volume 2 asks cooling pipework to be insulated along its whole length (4.22), gaining no more than BS 5422's Table 10 (4.23), with its condensation controlled (4.24): each chilled water pipe is worked out by BS EN ISO 12241 as BS 5422 works its tables – a horizontal pipe in still air at 25 °C, insulation of 0.035 W/m·K with a low-emissivity facing – and its face kept above the 21.3 °C dew point of air at 25 °C and 80%.

Its Properties' **Heat Gain (BS 5422)** says what it gains a metre, how warm its face is and the thickness BS 5422 asks, in 5 mm steps; a pipe bare or too thin is warned, saying the thickness it needs; and one drawn with **Pipe** in England is insulated to it as it is drawn. A 21.3 mm pipe at 6 °C wants 25 mm – 20 keeps it within Table 10 but its face at 20.9 °C would sweat – and a 60.3 mm one 35.

## Chilled water in files and IFC

Everything above is saved with the project, a chiller's kind and SEER too. In IFC4 a chiller goes out as `IfcChiller` – AIRCOOLED or WATERCOOLED, an absorption one USERDEFINED – with `Pset_ChillerTypeCommon` **NominalCapacity**; a chilled beam as `IfcCooledBeam`, ACTIVE or PASSIVE, with **NominalCoolingCapacity**; a fan coil unit, which IFC4 has no class of its own for, as `IfcUnitaryEquipment` named "Fan coil unit"; and the system as an `IfcDistributionSystem` of CHILLEDWATER, read back as chilled water – as is one named "chilled" or "CHW". In COBie its connections are flows; on a DWG its pipes are on **M-CWTR-PIPE**
