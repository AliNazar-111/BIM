---
title: "Services coordination"
description: "Clash tests, holes in joists, builder's work, supports, gbXML, and the services in COBie and costs."
sidebar:
  order: 7
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Clash tests, holes in joists, builder's work, supports, gbXML, and the services in COBie and costs. 11 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Clash test the services

Coordinate → **Clash Detective** gives three tests of the services: **Pipes and ducts into structure** (beams, columns, foundations), **Pipes and ducts into each other** and **Pipes and ducts across doors and windows**. With **Allow for pipes' and ducts' insulation** ticked, a pipe or duct is taken with its insulation round it – a pipe's **Insulation (mm)** in Properties, a duct's from round M5 – so insulation running into a beam clashes, said by how much.

Pipes and ducts meeting at their ends or teed into one another, on a system or not, and a pipe at a fitting it joins, are not clashes; ones crossing elsewhere are, of one system or not. The tests look as far as the thickest insulation in the model. A pipe through timber joists is checked by their own rules instead; through steel ones it clashes.

## Notches and holes in joists

Where a pipe or duct crosses a timber joist within its depth, the notch or hole it asks is checked: in the UK as the NHBC Standards (2025, 6.4.18, Table 6) give it for joists up to 250 mm deep – notches in the top edge only, 0.15 of the depth at most, between 0.1 and 0.2 of the span from a support; holes on the centre line, 0.25 of the depth at most, between 0.25 and 0.4 of the span; cuts 100 mm apart; a deeper joist's cuts designed by an engineer.

In the US as IRC R502.8.1 – notches a sixth of the depth at most and not in the middle third, a quarter at the end; holes a third of the depth, 2 in from the edges and, edge to edge, from other holes and notches. A flat duct's hole is as wide as the duct. The pipe or duct says which joists it may not be cut so through and why.

## Cut openings for the services

Wherever a pipe or duct passes through a wall – straight or curved, a curved one perhaps twice – or a floor with no opening, it is wanting; Systems → **Cut Openings** makes them – a wall opening in a wall, a round or square shaft opening through a floor – the pipe's or duct's size and 25 mm all round for fire-stopping – at a slant to a wall, longer along it by the angle and the wall's thickness – as one step to undo.

An opening there too small for what passes through is said, and left for its size to be set. A pipe through a compartment wall or floor – a type marked Separating – says how it keeps it fire-separating in **Fire Stopping**: a **Proprietary seal**; **Fire-stopped** round a pipe no larger than Approved Document B's Table 9.1 allows – metal 160 mm bore, PVC-U 160 for a soil stack and 110 for a branch boxed in as Diagram 9.1 has it, any other material 40; or **Sleeved**, PVC-U to 160 mm in metal pipe 1 m either side.

In the US, a listed firestop system through the dwelling unit separation (IRC R302.4.1.2). The openings are costed as builder's work in connection with the services (NRM1 5.14)

## Pipe and duct supports

Every pipe and duct is held by clips or hangers at the spacing its material and size ask – evenly along it, none further apart and the ends within half of it – drawn across it on the plumbing and mechanical plans and counted in its Properties (**Supports**): copper 15 mm 1.2 m along and 1.8 m up, 22 and 28 mm 1.8 and 2.4, 35 and 42 mm 2.4 and 3.0 (BS 6700 Table 14 – withdrawn, its successor's table not published); PE-X at its makers' 0.3 to 0.8 m; PVC-U soil and waste 0.5 to 1.0 m along and 1.2 to 2.0 up; gas pipe as BS 6891 Table 4; steel ductwork 3 m (DW/144), a home's plastic ducting 750 mm and flexible duct 600 mm.

In the US the IRC's Table P2605.1 – copper tubing 6 ft, PEX 32 in, PVC 4 ft – and SMACNA's 10 and 12 ft for ducts, 4 ft for flexible duct. None on drains below ground, bedded in their trench, nor on pieces under 300 mm, held by what they join. Costed with the pipe or duct.

## Clearances round the electrics

Gas pipe 150 mm from a consumer unit or electricity meter and 25 mm from switches and sockets (BS 6891, 8.4.2); in the US a panelboard's dedicated space, its width and depth from the floor to 6 ft above it, clear of pipes and ducts (IRC E3405.3, NEC 110.26(E))

## Services from other programs' IFC

Opening an IFC file, its pipe and duct segments – IfcPipeSegment and IfcDuctSegment, or IFC2x3's flow segments typed as them – come in as pipes and ducts: their centre line the way they are extruded, or the long way through their shape, round or rectangular by their section, their size across it, on their storey; their kind from the distribution system – or IFC2x3's system – they are assigned to or their name, and on a system of it, named as in the file. A file this sends out comes back with every pipe and duct on its system.

## COBie for the services

The **System** sheet has a row for each component on each system – the source and every fitting on it, as COBie 2.4 asks – classified by Uniclass 2015's Elements/functions (EF_50 waste disposal, EF_55 piped supply, EF_60 heating, EF_65 ventilation, EF_70 electrical, EF_75 alarms); fittings on no system yet by what they serve.

The **Connection** sheet links each system's source to each fitting on it, upstream first, through their connectors (Supply, Flow, or Control where nothing feeds it) – realized by nothing COBie lists. Each component's ExternalObject is its IFC class; pipe and duct segments are left out, as COBie leaves them.

## The services in the programme and the cost plan

A programme made from the model runs each storey's services first fix – its pipes and ducts – before its ceilings, and the second fix – fittings, equipment and terminals – after them, the furniture last. Boilers and heat pumps are costed as the heat source (NRM1 5.5, UniFormat D3020), hot water cylinders with the water installations.

## Export gbXML

File → **Export gbXML**: the building for energy analysis – OpenStudio and EnergyPlus, IES VE, DesignBuilder – as gbXML 7.03, in metres. Each enclosed room a space and its own zone, heated or not as its heat loss has it; its walls at their centre lines, so the wall between two rooms is one surface adjacent to both; its floor and ceiling at its level and the next, so the floor between storeys is one surface – the upper space first, a ceiling of the lower; exterior walls – curtain walls with their U-value, and retaining and foundation walls as underground walls, among them – roofs and slabs on grade under the lowest rooms, each wound to face away from its first space and closing round each space; windows and doors as openings.

Constructions with their layers – each material's thickness, conductivity, density and R-value – and U-values; window types with U-value, solar heat gain coefficient and light transmittance (a window type's new **Light Transmittance**), all three as OpenStudio needs them. It validates against gbXML.org's 7.03 schema.

## Electrics in costs, files and IFC

Each circuit's cable is costed by the metre and its breaker each – an MCB or RCBO, an AFDD; a GFCI or AFCI breaker in the US – under NRM1 5.8 Electrical installations (UniFormat D5020). Everything above is saved; a project from before gives its standard lights and boards their figures. In IFC4 each circuit is an `IfcDistributionCircuit` with its voltage drop allowed and its earth loop (Pset_DistributionSystemTypeElectrical), its breaker an `IfcProtectiveDevice` at the board – a circuit breaker or residual current circuit breaker, its rated current and voltage – and the switching a control system.

## Ventilation in costs, files and IFC

Ducts cost by the metre and the unit, valves and terminals each under NRM1 5.7 Ventilation (UniFormat D3040). Everything above is saved; a project from before gains the duct types. In IFC4 each duct is an `IfcDuctSegment` – rigid or flexible, round or rectangular, its size and length – joined port to port to the fittings and to each other; the unit an `IfcAirToAirHeatRecovery`, the valves `IfcAirTerminal`s (diffusers), the outside terminals louvres and the background ventilators air terminals named so; a central extract unit an `IfcUnitaryEquipment`, a duct smoke detector an `IfcSensor` (smoke); the supply and outside air systems ventilation, the extract exhaust.

In the US the System Browser gives ASHRAE 62.2's whole-house rate beside the IRC's – 0.03 cfm a sq ft and 7.5 for each bedroom and one more, as it is reported.
