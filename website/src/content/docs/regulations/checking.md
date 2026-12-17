---
title: "Checking the model"
description: "Everything wrong with the model in one place, and walls, floors, roofs and fire ratings checked against the rules."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Everything wrong with the model in one place, and walls, floors, roofs and fire ratings checked against the rules. 8 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## See everything wrong with the model

Manage → **Warnings**: one list of what is wrong. The model's own warnings – walls drawn over one another, an inside wall drawn its storey's height up through the roof over it (attach its top), the same thing twice in one place (a door copied with its wall among them), a room nothing encloses or two rooms in one space, marks or room numbers used twice, a door or window left with no wall, an element whose type has gone – then every building regulation the building falls short of, storey by storey and room by room, each as that element's Properties say it (the clear space round fittings; doors, windows, walls, floors, roofs, chimneys, footings and columns; stairs, ramps, railings, beams and guarding; each room as a bedroom, a kitchen, a bathroom, for its windows, extract and alarms; the site), and what each system of services falls short of.

Tick a sort off or search; pick one and its storey is shown, it is selected and the plan turns to it. It checks again as the model changes where that is quick, and says it is out of date on a model that takes longer.

## Check a floor or roof against the rules

Every floor and roof has **Regulations** in Properties, and one that falls short is outlined red with the clearances and counted with them. A **ground floor** – on the lowest storey – lets into the ground no more than 0.18 W/m²K (Approved Document L Table 4.1), worked out as BS EN ISO 13370 works it: its build-up's resistance, its area against half its perimeter, and clay under it.

The template's **Floor – Screed on Slab 250mm** is now 50 of screed on 100 of PIR on a 100 slab – 0.17 under a 6 x 5 m house (it had 40 of PIR, 0.32). A **roof** lets out no more than 0.16, counting a ceiling under it with insulation on it, as a cold loft has: **Ceiling – Plasterboard under 270mm Mineral Wool** under the slate roof gives 0.11; **Roof – Insulated Slate on Rafters 230mm** (PIR between and under its rafters) gives 0.16 on its own; the 150 slate roof alone, with nothing in its rafters, 0.89.

A **floor between storeys** keeps sound in to Rw 40 (Approved Document E Table 0.2) and resists fire for 30 minutes (Approved Document B Table B2). A **pitched roof** is laid at least as steep as its covering wants – natural slate 20°, plain tiles 35°, interlocking tiles 15° (BS 5534), read from its top layer's material; under the IRC, slate 4 in 12 (R905.6.2), clay or concrete tile 2½ (R905.3.2), wood shingles and shakes 3 (R905.7.1), asphalt shingles 2 (R905.2.2).

A flat roof shut in by parapets – its walls carried up past it nearly all the way round – with one drain and none out through its edge is told it wants another way out for its water: more outlets (Approved Document H 1.7), an overflow (BS EN 12056-3), secondary drains or scuppers under the IRC (R903.4.1). The template has the coverings to go with it: **Roof – Plain Clay Tiles on Insulated Rafters 240mm** and **Roof – Concrete Interlocking Tiles on Insulated Rafters 240mm**, warm roofs at 0.16 as the insulated slate one is.

A cold roof pitched over 35°, or spanning more than 10 m, is to be aired high up as well as at its eaves – 5,000 mm² a metre at the ridge (BS 5250): tick the roof's **Vented at the Ridge**

## Check a curtain wall against the rules

A curtain wall type has its **Heat Transfer Coefficient (U)** – 1.4 W/m²K to start with – and **Safety Glazing (BS EN 12600)**, on by default. A curtain wall shows them in **Regulations** ("U 1.4 W/m²K, safety glass") and is checked: outside, 1.6 at most (Approved Document L Table 4.1, curtain walling with the windows); glass below 800 that is not safety glass (Approved Document K Diagram 5.1) – under the IRC, a pane over 9 sq ft coming below 18 in (R308.4.3); and the clear width its doors give, as any external door's – 850 (Approved Document M 2.20, 2.21, 3.22), 32 in under the ADA.

## Check gutters, downpipes and soffits against the rules

A gutter and a soffit have **Regulations** in Properties ("124.9 m² of roof drains into it; a 125 half round takes 65 m² to an outlet at its end – big enough"), and one that falls short is drawn red with the clearances. A gutter is sized as **Approved Document H** (H3) sizes it: the roof's slopes draining to its eaves at their effective area – plan area and half the elevation, 1.29 times at 30°, 1.50 at 45°, 1.87 at 60° (Table 1) – each downpipe's outlet taking the water from halfway to the next, the larger side counting (1.5), against what a level half round of its size takes to an outlet at its end (Table 2: 18 m² a 75, 37 m² a 100, 53 m² a 115, 65 m² a 125, 103 m² a 150), less where the water runs further than 50 times its depth to the outlet (1.4, BS EN 12056-3); a box, K-style or fascia gutter takes what a half round of as much section does.

It says when a run takes more than 6 m² with no downpipe, and when a downpipe is smaller than the outlet Table 2 gives for the area coming to it (1.10). A soffit under a **cold roof** – its insulation on the ceiling under it – wants air through it: BS 5250's 10,000 mm² a metre of eave at 15° or more, 25,000 below; under the IRC, 1/300 of the loft's area, half of it at the eaves (R806.2) – or, where the roof has no **Vented at the Ridge**, 1/150 of it at the eaves.

A downpipe that lets more than 25 m² of roof onto a lower roof – a dormer's onto the main roof – wants a distributor on its shoe so the gutter below is not over-topped (Approved Document H 1.9): tick its **Distributor on its Shoe**

## Check a chimney against the rules

A chimney has **Regulations** in Properties, and one that falls short is drawn red with the clearances. An open fire's opening is built 500 wide and 550 high – the largest **Approved Document J**'s Table 2 gives a 200 flue for – its hearth 150 past each side and 500 out in front (Diagram 24); in the US, 24 in square, its hearth 8 in past each side and 16 in out, 12 in and 20 in before an opening of 6 sq ft or more (IRC R1001.10).

Its flue is checked for its size – 200 across for an open fire (a flue of 15 per cent of a bigger opening's face, 2.7), 125 at the least for a stove; the IRC's round flue a twelfth of the opening (R1003.15) – and for its height: 4.5 m from the top of each fire's opening to the top of the stack, which Approved Document J takes as enough to draw (2.8) – an upper floor's fireplace often falls short.

A masonry stack standing free above the roof, its pot with it, is held to 4.5 times its least width (Approved Document A, 2D1). Under the US standards, a stack more than 30 in (762) across its uphill face that does not reach the ridge has a **cricket** built behind it, shedding the water round it: a level ridge from the middle of that face up the slope, half the stack's width at the roof's pitch above the roof there (IRC R1003.20).

The library's brick chimney has 200 clay liners. A gas appliance's flue is sited by its own rules: a balanced (concentric) flue's terminal stands 300 above the roof (Approved Document J, the table to Diagram 34, row I) – 12 in in the US, as direct-vent terminals are listed – and a Type B gas vent in the US stands as high above the roof as its pitch asks, 1 ft up to 6 in 12 rising to 8 ft at 21 in 12 (IFGC Table 503.6.5); the solid-fuel flue sizes and heights are not asked of them.

## Is the dwelling big enough

Plan view Properties shows **Dwelling Size (NDSS)**: its bedrooms (by the beds in them), bedspaces and storeys, the area of its rooms, and whether they reach the gross internal area Table 1 of the **Nationally Described Space Standard** asks – 50 m² for one bedroom and two bedspaces on one storey, 58 on two, up to 138 m² for six bedrooms and eight bedspaces on three, 37 m² for a one-bedroom flat for one with a shower room – and the built-in storage on top of it (1.0 to 4.0 m², in rooms called a store, cupboard or airing cupboard).

Rooms add up to less than the gross internal area, which takes in the walls between them, so short rooms may still make it. Where the rooms are named into dwellings, each flat is sized on its own – by the bedrooms, beds and storeys in its rooms, and their area – and each of its rooms shows its flat's verdict as **Dwelling Size (NDSS)**. Not under the US standards.

## Check a wall against the rules

Every wall has **Regulations** in Properties – "U 0.25 W/m²K" outside, "Rw 43 dB" inside – and one that falls short is drawn red with the clearances and counted with them: an outside wall letting out more than 0.26 W/m²K (Approved Document L Table 4.1); an inside wall round a bedroom or a room with a WC keeping sound in to less than Rw 40 dB (Approved Document E, Table 0.2); a wall between the house and an integral garage rated less than 30 minutes (Approved Document B 5.6) – or, under the IRC, with no 1/2 in gypsum board on it (R302.6).

A wall type ticked **Party Wall (separates dwellings)** – the template has **Party Wall – Cavity Blockwork 300mm** – is a compartment wall: to resist fire for 60 minutes (Approved Document B 5.8, Table B4), and to run up to the underside of the roof over it, fire-stopped (5.11): the topmost party wall on the line says how far short of the roof it stops.

## Fire ratings said

Every wall, door, window, floor, roof, ceiling, curtain wall, stair and ramp type the project starts with says its **Fire Rating**: a period where it is built to resist fire, or **Not rated** in so many words where it is not – an ordinary door or window, curtain walling, a stair's or ramp's flight (not an element of structure by Approved Document B Appendix A), a roof covering on rafters, a log wall or a US 2x6 wall that no tested assembly rates – never left blank, which an IFC reader cannot tell from none.

The concrete retaining wall is rated by BS EN 1992-1-2 Table 5.4, 120 minutes at 250 thick with its bars 35 in. Curtain wall, stair and ramp types now have a Fire Rating of their own, in Edit Type, saved, and written to Pset_CurtainWallCommon, Pset_StairCommon and Pset_RampCommon. Not rated counts as no period everywhere a period is checked, as a blank did.
