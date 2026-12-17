---
title: "IFC"
description: "Export and open IFC4 and IFC2x3, with base quantities, classification, materials and the site described."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Export and open IFC4 and IFC2x3, with base quantities, classification, materials and the site described. 11 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Base quantities in the IFC

Every wall, curtain wall, floor, roof, ceiling, door, window, stair flight, ramp flight, railing, chimney and room goes out with its base quantities, by IFC4's own quantity set templates (buildingSMART's IFC4 ADD2 TC1): a wall's **Qto_WallBaseQuantities** – its length, thickness and height, its footprint, its side gross and net of the doors, windows and openings in it, its volume and weight likewise, from its layers' densities; a floor's **Qto_SlabBaseQuantities** – thickness, length and depth if it is a rectangle, perimeter, area and volume gross and net of its holes and shafts, weight; a roof's **Qto_RoofBaseQuantities** – its sloping surface, net of its roof windows, and on plan; a ceiling's **Qto_CoveringBaseQuantities**; a door's or window's **Qto_DoorBaseQuantities** or **Qto_WindowBaseQuantities** – width, height, perimeter and area – and the hole it stands in its **Qto_OpeningElementBaseQuantities** through the wall; each stair and ramp flight its length along its walking line and volume; a railing's and a chimney's length; and each room's **Qto_SpaceBaseQuantities** – its height and a hung ceiling's, its perimeter gross and net of its doors and open sides, its floor, wall and ceiling areas gross and net of its doors and windows, its volume.

IFC2x3 carries the same for its walls, floors, ceilings, roofs, doors, windows and spaces as their BaseQuantities. A pipe's length now goes out as a quantity, not a property.

## Base quantities of the structure and services

The structure and services go out with their base quantities too, by IFC4's templates: a column's and a beam's **Qto_ColumnBaseQuantities** and **Qto_BeamBaseQuantities** – its length (a beam's along its slope), its section's area, the faces its section's perimeter sweeps, with its ends, its volume, and its weight by what it is made of (steel 7850 kg/m³, timber 420, concrete 2400); each mullion and transom of a curtain wall its **Qto_MemberBaseQuantities** from its body as drawn; a pad or strip footing's and a ground beam's **Qto_FootingBaseQuantities** – length, width, height, section, surfaces, volume as a block and as built, weight from its concrete's density; a pile's **Qto_PileBaseQuantities**; a raft's as the base slab it goes out as; each reinforcing bar's **Qto_ReinforcingElementBaseQuantities** – one, its length, its weight at 7850 kg/m³ (0.888 kg a metre of H12); a pipe's **Qto_PipeSegmentBaseQuantities** – its length, its section whole and its wall's ring by its size table, its outside, its weight empty by its material and full of water (a drain or a gas pipe as it is); a duct's **Qto_DuctSegmentBaseQuantities** – its length, section and outside; and anything that goes out as a proxy its surface and volume (**Qto_BuildingElementProxyQuantities**). A duct's length now goes out as a quantity, not a property.

## Types coded to Uniclass from the start

A new project's types come classified to Uniclass 2015 as NBS publishes it: what is built of several products to its **Systems** code – a cavity wall **Ss_25_13_50 Masonry wall systems**, a stud partition Ss_25_10_30_35, a timber frame Ss_25_10_32_90, a concrete slab Ss_30_12_85_70, a timber floor Ss_30_12_33_90, a plain tile roof Ss_30_40_95_65, slate Ss_30_40_95_55, thatch Ss_30_40_92_85, a steel beam Ss_20_20_75_35, a strip footing Ss_20_05_15_91 – and what is bought as one to its **Products** code: a doorset **Pr_30_59_24**, a fire doorset Pr_30_59_24_28, a window Pr_30_59_98, a WC suite Pr_40_20_93_97, a gas combi boiler Pr_60_60_08_15, a smoke alarm Pr_75_80_30_80, copper pipe Pr_65_52_63_17, spiral ductwork Pr_65_65_25_14 – nine types in ten in all, people, cars, parking bays and turning circles, which no table names, left uncoded.

The project's classification table starts with Uniclass's Elements/functions table whole and the codes the library uses, each title as published; the codes go out to IFC as classification references and to COBie as categories. Manage → **Classification** offers to give the types with no code the library's codes – for a project made before – as one step to undo.

A code in an IFC file being read now goes onto the type it is given for, over the library's.

## Valid IFC, and the last of where it is

The IFC4 and IFC2x3 the app writes – the building, its analysis model too – pass IfcOpenShell's validator, the schema and its rules, as 225 files exported from the test suite's 173 models do: properties with nothing in them are left out (they went out as a label or text of nothing), a type has one IfcRelDefinesByType holding everything of it, IFC4's point lists are written as IFC4 has them (the IFC library added IFC4.3's TagList), the building has a placement of its own on the site's, a level only to refer to leaves no placement behind in IFC2x3, gridlines all one way make a grid with both its rows – a lone gridline goes out as an annotation of it, ObjectType GRID, and comes back as a gridline – and the analysis model leaves out a node no member is joined to.

A map grid may be in feet: **Map Unit** in Properties – metre, foot or US survey foot – the survey point typed and shown in it, the IFC's map conversion in it; **Grid North** takes "site" to be worked out at the site, true north turned by the grid's convergence; **Year of Construction** and **Listed Building** go out in Pset_BuildingCommon, the building's eaves height in its base quantities.

## Every part measured, made of what it is, and coded

In both IFC files the parts of a model now say what they are made of, with their quantities and their code where IFC has a place for them. A pitched roof's faces are measured in their own planes – each face's **Qto_SlabBaseQuantities**: its area up the slope, its perimeter, its build-up's thickness, its volume and weight – and coded as their roof, the roof as a whole made of its build-up.

A stair's flights, landings, strings and rails are made of what the stair is – its strings of their own material, or steel where it stands on steel stringers or a spine; its rails of theirs, or stainless steel on a concrete stair – and coded as it; each landing has its area, perimeter and volume, the strings their surface and volume, each railing its length up its slope (**Qto_RailingBaseQuantities**).

A ramp's flights, landings, kerbs and rails the same. A curtain wall is made of its framing, its glazing and its infill (one set of them; in IFC2x3 a list), its panels measured by their faces – round a curved wall too – each through its own depth, a laminated pane thicker than a single one, and made of their glass; its anchors of galvanised steel.

A roof window is measured as the window it is (**Qto_WindowBaseQuantities**). A footing's wall or pier is made of its own material, with its height, footprint and volume, and coded as its footing. Chimneys, gutters, fascias, soffits, eaves, downpipes, roof windows, shaped walls, slab edges, cavity barriers and footings are made of their type's material, or what their type's name says – PVC-U, aluminium, cast iron, brick, pumice block, steel.

Downpipes are coded by what their gutter is made of (**Pr_65_52_03_88** PVC-U rainwater pipes and fittings); checkouts, thermostats and outfalls are coded; a fascia or soffit by its material where its name says nothing (painted timber, **Pr_35_90_28_97** Wood trim boards); a wall named for nothing and built all of concrete, **Ss_25_11_16_70**; a fascia or soffit whose name and material say nothing, as the trim board it is (**Pr_35_90_28**); a chimney placed with no type, as the one it is built as.

A wall's sweeps – skirtings, cornices, dados, string courses – are made of their materials, measured and coded (a skirting of nothing said, **Pr_35_90_43**). Every solid swept along a path – a wall's sweep, a gutter, a fascia, a downpipe, a chimney's logs – is now closed, its two ends facing out (one faced in, so a skirting's volume came out a third of what it is); a rectangular duct no longer faces in; a fascia whose profile changes where it turns up a verge is closed at the corner.

The IFC4 file says which shapes are closed, and the IFC2x3 file writes those that are not – a pane drawn as its two faces, a roof's layers – as surfaces, not solids. The IFC2x3 file gives walls, roofs, doors, windows, beams, columns, stairs, railings, pipes, ducts and their fittings their materials as the IFC4 file does; a roof window goes out as a window, a footing or pile as one, each measured; anything that goes out as a proxy has its surface and volume; fittings are coded as their runs' fittings.

A project saved before this opens with the library's new codes given to its types still without one, and its fittings and furniture saying what they are made of, once; after that, whatever is left empty stays so. Still without: IFC4 has no quantity set for a stair, a piece of furniture, a lift or a tree, and an appliance's or fitting's holds only its weight, which no type says; people, cars, parking bays and trees are made of nothing and coded to nothing.

## What fittings are made of

Every fitting, piece of furniture and piece of equipment type has **Made Of** in Edit Type – "Vitreous china", "Stainless steel", "Melamine-faced chipboard" – and the library's 214 products say what such things are commonly made of, for the specifier to change; what is not a product (a person, a car, a parking bay, a turning circle, a wheelchair space, a tree) says nothing.

Written to IFC4 and IFC2x3 as each one's material – IfcRelAssociatesMaterial, the material in its IFC4 category (steel, wood, plastic, ceramic, copper...) read from its name – or, where the type's Material is one of the project's, that material instead.

## Storeys, the building and the site described

Manage → **Levels** has a **Building Storey** tick for each level: untick a level that is only to refer to – a parapet's top, a ridge, a steel's top – and in the IFC and COBie it is no storey, what stands on it going out as the storey's it is in, the nearest under it, still at its own height. The IFC4 written describes each storey by **Pset_BuildingStoreyCommon** – whether the building is entered at it, whether it is above the ground, sprinklers, its planned areas – and **Qto_BuildingStoreyBaseQuantities**: its height to the storey over it, its clear height under the floor over it, its gross floor area to the outside faces of its walls (its gross external area, as the area plans measure it), its rooms' net area and its volume; the building by **Pset_BuildingCommon** – its storeys, its use, a US building's construction type as its fire protection class, sprinklers, its areas – and **Qto_BuildingBaseQuantities**: its height from the ground floor to its highest part, its footprint, areas and volume; and the site by **Pset_SiteCommon** and **Qto_SiteBaseQuantities** from the property line edged red – or the one the building stands in – its area, perimeter, the area inside its setback, how much the building covers and its floor area ratio, the line itself the site's footprint.

The client goes out as the project's actor, in the role of client. IFC2x3 carries the same as its BaseQuantities. **Levels Labelled From** in Properties labels levels in sections and elevations, and spot elevations, from the project's 0 or above datum – the site's altitude added, "+15.500 AOD" in England, "AMSL" in the US.

A building's footprint now covers the squares at its corners, where two walls meet end to end.

## Export the model as IFC

File → Export IFC... A small window says what is being written and how far along, with **Stop**: stopped, or gone wrong part-way, no file is left – written beside it first, then put in place. Furniture and kitchen units go out as `IfcFurniture` (chair and armchair, table, coffee table and round table, desk, bed, bunk bed and cot, sofa and corner sofa, shelf; a wardrobe, a chest of drawers or a TV unit as user-defined, named for what it is), WCs, basins, baths, sinks and showers as `IfcSanitaryTerminal`, radiators as `IfcSpaceHeater` (radiator), sockets as `IfcOutlet` (power outlet), switches as `IfcSwitchingDevice` (toggle switch), fridges, cookers, dishwashers and washing machines as `IfcElectricAppliance` (fridge-freezer or refrigerator, electric cooker, dishwasher, washing machine), lights as `IfcLightFixture`, trees and shrubs as `IfcGeographicElement` (user-defined, named for what they are, as IFC4 has a tree), and anything else (a car, a person) as a proxy.

Each has its body as the 3D view shows it, its type's common property set (reference, length, depth, height, built-in for casework) and a **Component** set with its category, **Room**, material and cost.

## IFC walls, gridlines and furniture

Each wall goes out with its **Axis** – the middle of its body from end to end, an arc as a run of points – as well as its body, which is what IFC's views ask of a wall and what a receiving application lays it out by. The gridlines go out as one `IfcGrid` on the lowest storey, those running one way its U axes and the rest its V axes, each named. A component is placed where it stands and turned as it is, its shape in its own frame.

## Export IFC2x3

File → **Export IFC 2x3...**: the model as IFC2x3, Coordination View 2.0, for software that does not yet read IFC4. Straight upright walls go out as `IfcWallStandardCase` with their axis, body and material layer set; floors as `IfcSlab`, ceilings as `IfcCovering`, doors and windows in the openings they fill, rooms as `IfcSpace`, gridlines as an `IfcGrid`, each with its common property set and every parameter.

Everything else – stairs, ramps, railings, beams, columns, a pitched roof, furniture, fittings, a leaning or shaped wall – goes out as what it is with its body as the 3D view draws it, a faceted solid (IFC2x3 has no triangulated face set)

## Open an IFC file

File → **Open IFC...** (or open an `.ifc` file with BIMDesigner) reads an IFC2x3 or IFC4 model into a new, unsaved project, in the file's own units. Its storeys become levels. Walls standing straight on a line become walls – from their axis, or down the middle of their body – with their height, base and layers: a wall type made of the file's material layer set, its layers' functions read from their names, or the project's own type where it has one of that name and thickness; a curved wall keeps its curve.

A wall's layers are put where the file sets them on its axis, whichever way they run – Revit draws a wall's line down its middle, ArchiCAD on a face. A wall clipped to the roof over it comes in shaped to it, a gable or a rake; a wall given as a solid of faces comes in as a wall where it is one – upright, its plan a long thin rectangle – its top shaped where it is not level.

Walls drawn up to the face of the wall they meet, or past its middle, are carried on or cut back to its middle, so they join and rooms close. Doors and windows in them become doors and windows where their opening is along the wall, at their sill and their size, of a type made to that size – those that do not say which wall they are in, in the wall they stand in.

Floors, flat roofs and ceilings laid as one outline, or as a solid with a level top and bottom, become floors, roofs and ceilings with their outline, holes and thickness; a pitched roof made of its sloping faces becomes a roof by footprint again – its faces' outlines joined into its outline, each edge an eave at the pitch and height of the face behind it or a gable – kept only where it rebuilds the faces drawn, to 20 mm, the holes its faces leave its openings; a curtain wall made of its panels, mullions and transoms a curtain wall on the line through its panels, its own grid where its members stand, of the project's type of its name or one made with its mullions; a stair of one straight flight a stair from the middle of its first riser, up the line through its treads' middles, as wide, between the storey it stands on and the one a rise over its top tread reaches – and one of two straight flights with a landing between, at a quarter turn or a half turn, a quarter-turn or half-turn stair turning the way its second flight goes, so many risers to its landing, its well the gap between its flights, kept only where it lays out again within 100 mm of its flights and 30 mm of its landing's height – and one of more flights with a landing between each two, a straight run broken by a landing or a three-quarter turn, a stair laid along its walking line, a stretch for each flight and a turn at each landing, straight on or square either way; a stair's landings taken in with it, never again as floors of their own; each of the project's stair type of its name where its going and risers match, otherwise one made from it with the going and rise measured; spaces become rooms with their name and number, told by a point well inside their outline; where the walls do not close a room as the file draws it – a kitchen open to the living room, a corridor to an open office – room separators are put in along its outline where no wall runs; gridlines become gridlines.

Shapes clipped by planes are cut where they are clipped and closed over the cut; Revit's advanced solids are read. Anything else with a shape – a stair, a railing, a column, furniture, a pitched roof's faces, a proxy – comes in as a component carrying that shape: one type to each kind of thing alike, placed and turned where it was, furniture and sanitary fittings in their categories.

A model set out kilometres away on a national grid is brought to the origin, and says so – and remembers how far, so the IFC written from the project and its BCF viewpoints are set out where the original was. Each element keeps the IFC GlobalId it came with as its own id, so issues raised on the original IFC find it, and the IFC written from here gives it the same GlobalId again. What did not come in as itself, and why, is listed when it opens.
