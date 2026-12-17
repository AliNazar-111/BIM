---
title: "Handover"
description: "Parameters, classification, COBie, the asset register, the maintenance plan and the O&M manual."
sidebar:
  order: 6
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Parameters, classification, COBie, the asset register, the maintenance plan and the O&M manual. 8 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Project and shared parameters

Manage tab → **Project Parameters**: a parameter of the project's own – its name, whether it holds text, a number, a length, an area, yes or no and so on, whether it is on each element or each type, where it is listed and the categories it is on. It is in Properties (Type Properties for a type one), in schedules, in IFC and in COBie.

**From Shared File...** takes parameters from a shared parameter file – tab-separated, META, GROUP and PARAM lines, as other BIM software writes it – keeping each one's GUID, so it is the same parameter everywhere; **To Shared File...** writes the project's out the same way.

## Classification

Each type has **Classification** and **Classification Title** in Type Properties, and each room a **Classification** of its own. A project starts with Uniclass 2015's Elements/functions codes for walls, floors, roofs, ceilings, stairs, ramps, doors, windows and services (EF_25_10_25 External walls, EF_25_30_25 Doors ...); Manage tab → **Classification** loads any table of codes and titles from a CSV or tab-separated file – NBS's own downloads of Uniclass's tables included – or edits it.

The codes go to IFC4 and IFC2x3 as classification references, come back in when an IFC file is opened, and go to COBie as categories.

## COBie

File → **Export COBie...** (or Manage tab → COBie): the building handed over as a COBie 2.4 spreadsheet, as BS 1192-4 puts it to use – asks who it is from (an email, as COBie names everyone) and the currency. The facility, its floors, its spaces with their areas and heights, zones by department; the types of what is kept up – doors, windows, roof windows, fittings, equipment, furniture – Fixed or Movable, with their sizes, cost and classification, and each one as a component in its space; systems by what they serve (lighting, small power, heating, sanitary, fire alarm); every parameter as an attribute, and where each component is.

Every sheet and column in COBie's order, the headings coloured as COBie colours them; a required field with nothing to say says n/a.

## The asset register

Coordinate tab → **Assets**: what is kept up in the home, found from the model – its boiler or heat pump, cylinder, radiators and controls; its ventilation units, fans and background ventilators; its smoke, heat and carbon monoxide alarms; its consumer unit; its sprinklers; its meters and stop valve; its gas fires, kitchen appliances and sanitaryware; its drains' access points and soakaways; its doors, fire doors, windows and roof windows; its gutters and chimneys.

Each is tagged by its mark – a mark that is only a number taking its kind's letters, so door 1 and window 1 are told apart – or by its kind and a number, BLR-01, SA-03 (**Tag Assets** writes the tags into the marks, so the drawings, the labels and the register say the same), and shown where it is – its room and storey – with its maker and model, set in its type's **Handover** properties with its warranty and **Expected Life**, and its own **Serial Number**, **Bar Code**, **Installation Date** and **Warranty Start Date**, typed in the register or in Properties.

What each still wants is said. How long each lasts is its type's Expected Life, else the National Association of Home Builders' Study of Life Expectancy of Home Components (2007), the shorter end of a range taken; the UK's tables (BCIS, CIBSE Guide M) are sold, so are not used.

## The maintenance plan

The **Maintenance** tab: each task that keeps each asset up, how often – or on what occasion – by whom, and what it rests on, cited: the law (the gas safety check every 12 months, Gas Safety (Installation and Use) Regulations 1998 reg. 36; the wiring inspected every 5 years and the alarms checked at each new tenancy where the home is let; fire doors in a building of flats with a storey over 11 m, the Fire Safety (England) Regulations 2022 reg. 10), a standard (smoke alarms tested monthly, BS 5839-6 Table 3; RCDs six-monthly, BS 7671 514.12.2; the wiring every 10 years, IET Guidance Note 3; sprinklers yearly, BS 9251; in the US smoke alarms replaced at 10 years, NFPA 72 10.4.6, chimneys inspected yearly, NFPA 211), the makers' instructions or common practice – said as such.

Each falls due its interval on from when it was last done, or the asset was installed, or the home handed over (**Settings**, with whether it is let or a building of flats); what is overdue is red, and in Warnings once the home is handed over. Pick tasks and **Record Done** with the day and who; **Year Ahead** lists each time each comes round, **Replacements** what comes to the end of its life year by year for 30 years at its type's cost, and **Work Done** what has been recorded – all one step to undo.

## The operation and maintenance manual

Coordinate tab → **O&amp;M Manual** (or File → **Operation and Maintenance Manual...**): the manual Approved Document L, Volume 1 (2026), Section 9 asks to be given with a new home, as a PDF written for it – the Home User Guide, then each of its services and fittings group by group: what they are and are for, how to work them, each one's tag, place, maker and model and how it is kept up; each storey's plan with every asset's tag marked where it is; the asset register; the maintenance plan with what each task rests on and the first year month by month; the replacements; the warranties; a label for each piece of equipment to fix to it, a heat pump's with the design figures 9.4 asks for – its heat loss calculation's temperatures and date, its design flow temperature, its emitter circuit – and spaces for the commissioning engineer's; the work recorded; and what to keep with it – the makers' manuals, the commissioning sheets, the BREL report and the EPC's recommendations. In the US, the maintenance instructions and labels the IECC asks for (R303.3).

## The Home User Guide

Coordinate tab → **Home User Guide**: the guide on its own, as Approved Document L 9.3 and Approved Document O 4.3 ask – how the home is heated and its hot water kept, at what temperatures it was designed for, how a heat pump or a condensing boiler is best run; how it is ventilated and what to keep open or boost; the electricity its solar panels make; staying cool in hot weather – which windows to open, by day and at night, when, and from May to September; where to turn off the gas, the water and the electricity; and what the occupier does to keep it up.

## Hand the asset data on

COBie's **Type** sheet carries each type's model number, parts and labour warranties and their guarantor, expected life and replacement cost; its **Component** sheet each asset's serial number, installation and warranty start dates, tag and bar code; its **Job** sheet each task on each type – its kind, what is done, how long it takes, how often – and its **Resource** sheet the trades that do them.

IFC4 carries the same on each product – Pset_ManufacturerTypeInformation, Pset_ManufacturerOccurrence, Pset_Warranty, Pset_ServiceLife – each grouped into an IfcAsset by its tag, and the maintenance plan as an IfcWorkSchedule of IfcTasks, each recurring by an IfcTaskTimeRecurring at its interval and assigned the assets it keeps up.
