---
title: "Structural floors"
description: "Composite floors on steel decks, hollowcore planks and cross laminated timber."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Composite floors on steel decks, hollowcore planks and cross laminated timber. 3 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Lay a composite floor on a steel deck

Architecture tab → **Floor** with a composite floor type – **Floor – Composite Slab 130mm on 60mm Trapezoidal Deck** (CF1), **150mm on 80mm Trapezoidal Deck** (CF2) or **130mm on 51mm Re-entrant Deck** (CF3), and in a US project **5 1/2 in on 2 in Deck** (CF4) and **6 1/4 in on 3 in Deck** (CF5) – and sketch or pick its outline over the beams.

Each is a concrete layer over a **Structural Deck [1]** layer as deep as its deck: the type's **Structural Deck** picks the deck, and **Deck Usage** whether the layer over it fills its ribs (**Bound Layer Above**) or the deck stands alone (**Standalone Deck**). A floor of such a type is drawn with its **Span Direction** across its short way, the way its ribs run; change it in Properties.

A deck is a type of its own, under Families → Profiles in the Project Browser: double-click it for its Type Properties – **Deck Depth**, **Rib Spacing**, **Rib Width at Top** and **at Bottom** (narrower at the top is a re-entrant deck), **Sheet Thickness**, **Yield Strength**, **Sheet Material**, the maker's **Longitudinal Shear m** and **k**, and their **Moment Resistance** and **Second Moment of Area** where you have them – and what it works out: its steel area, mass, the concrete its ribs take and what the sheet carries alone.

A new depth changes every floor type built on it; a deck in use cannot be deleted or purged. In 3D the sheet and the concrete in its ribs are drawn under the floor; a section across the ribs shows each rib and the sheet, one along them the depth where it runs. The floor weighs its concrete over and in the ribs and its sheet, and its quantities and takeoff count the same.

It is not a plate of the analytical model: it spans one way onto the beams under it, and its concrete over the ribs is a diaphragm across their tops. The Analyse window's **Slabs** tab checks it by BS EN 1994-1-1 over its longest span – the sheet alone as it is cast, with the people casting it and ponding where it sags past a tenth of its depth; then the slab's bending, vertical shear, longitudinal shear where m and k are given, its sag and its least depths – and so do the calculations.

Billed by NRM2 as profiled metal decking (15.8) with edge trims (15.9.1.1) and the concrete laid on it net (11.2), with no formwork; exported to IFC with a **Deck** property set.

## Lay a hollowcore floor

Architecture tab → **Floor** with a hollowcore floor type – **Floor – Hollowcore 150mm with 50mm Screed** (PC1), **200mm with 75mm Structural Topping** (PC2), **250mm with 65mm Screed** (PC3), **300mm with 75mm Structural Topping** (PC4), and in a US project **8 in with 2 in Topping** (PC5) – and sketch or pick its outline over the beams or walls it bears on.

Each is a screed or a concrete topping over a **Structure [1]** layer of precast units as deep as they are: the type's **Hollowcore Units** picks them. A floor of such a type is drawn spanning its short way – change its **Span Direction** to turn it – and its units are laid side by side across that way from one edge, the last sawn to fit: the plan draws the joints between them, 3D draws each unit with its cores open at its ends, and a section across them cuts each unit round its cores.

The units' own types are under **Families &gt; Profiles** in the Project Browser – a double-click opens their Type Properties: **Unit Depth** and **Width**, **Cores** and **Core Diameter**, **Strands**, **Strand Size** and **Strand Axis Distance**, the **Concrete Strength fck** and **Strength at Transfer fck(t)**, the **Prestress after Transfer** and **Losses after Transfer**, and the **Bearing Length**; the steel, the concrete a square metre, the self-weight and the second moment of area are worked out.

A deeper unit deepens every floor type laid of it. **Analyse**: the floor spans one way onto what carries it, its topping – or its grouted units – a diaphragm, and the units are checked by BS EN 1992-1-1 and BS EN 1168 on the **Slabs** tab and in the calculations: the top's tension and the soffit's compression as the strands are cut, the soffit uncracked and the top's compression in service, bending, the webs' shear, the sag all told and after it is finished, and the strands' axis distance for the fire period the building wants.

The bill measures them as composite concrete work (12.1) under a structural topping, or as precast concrete goods (13.1) with their span.

## Build in cross laminated timber

Architecture tab → **Floor** with a CLT floor type – **Floor – CLT 160mm with 50mm Screed** (CL1), **200mm with 65mm Screed and Plasterboard Ceiling** (CL2) or **240mm with 50mm Screed** (CL3) – and **Wall** with **CLT Wall – 100mm** (CLW1) or **CLT Wall – 120mm Lined Both Faces 145mm** (CLW2), set **Bearing**. Each type's **Structure [1]** layer is of CLT panels and as thick as they are: the type's **CLT Panels** picks them.

A floor of such a type is drawn spanning its short way – change its **Span Direction** to turn it – and its panels are laid side by side across that way from one edge, the last cut to fit: the plan draws the joints between them, and a section cuts each lamella, those running across it seen end-on. The panels' own types are under **Families &gt; Profiles** in the Project Browser – a double-click opens their Type Properties: the **Lay-up (mm)**, written outer layer to outer layer as 40-20-40-20-40 – three layers or five, each 10 to 90 thick – the **Panel Width**, the **Lamella Strength Class** (C24 or C16), and the maker's **Rolling Shear Strength fr,k** and **Rolling Shear Modulus GR**; the thickness, the number of layers and the timber running along it are worked out.

A new lay-up thickens every floor and wall type made of it. The types' **Fire Rating** says Not rated, as a panel's period hangs on its load: put in the period its maker gives. **Analyse**: a CLT floor spans one way onto its walls and is a diaphragm over them, and its walls are stiff up their outer layers. On the **Slabs** tab and in the calculations each floor is checked by BS EN 1995-1-1 Annex B and BS EN 1995-1-2: bending, rolling shear and shear along its middle layer, its sag, its footfall vibration – its frequency, its sag under 1 kN and its impulse velocity – and in fire for the period the building wants, charred from its soffit through each lamella in turn, behind plasterboard where it is lined.

On the **Walls** tab each CLT wall is checked for compression with buckling, buckling with bending under the wind, rolling shear, bearing on a CLT floor it stands on, and in fire from its inner face. The bill measures the floors as decking (16.4.2.1) and the walls as panels by number and size (16.2.1.4); IFC carries a CltPanels property set. In a US project the panels are left to their maker, under the NDS and ANSI/APA PRG 320.
