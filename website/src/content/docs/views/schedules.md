---
title: "Schedules"
description: "Schedules of your own, sorted, calculated and formatted, and key schedules."
sidebar:
  order: 8
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Schedules of your own, sorted, calculated and formatted, and key schedules. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Key schedules

**New...** (or **Edit...**) in the schedule panel, tick **A key schedule, its key called** and name the key – **Room Style**, **Hardware Set** – then pick the fields a key gives: a room's finishes, department, occupancy, comments, the project's own parameters. Its rows are keys: **Add Key** and **Delete Key**, and each key's name and values are typed into its row.

Every element of the category then has the key in Properties: set to one, it takes the key's values and keeps following them as they are changed, those fields shown but locked; set back to **(none)**, it keeps them to type into again. Undo puts an element back exactly as it was, a key renamed stays with what has it, and a room schedule can show each room's key.

## Schedules of your own

**Schedules** (`Ctrl+T`), then **New...**, **Edit...**, **Duplicate** or **Delete** by the schedule picker – or right-click a schedule under **Schedules/Quantities** in the project browser. The schedules a project starts with are its own to change. The editor sets its **Name** and **Category**; **Fields** – those its elements report, in the order shown; **Filter** – rows passing every filter; **Sorting/Grouping** – sort, group, totals, itemize every instance, and which fields are totalled; **Formatting**; and **Calculated**.

Edits are made to a copy, one step to undo on OK; deleting takes it off any sheet it is on. Saved with the project.

## Sort a schedule by several fields

In a schedule's editor → **Sorting/Grouping**: **Sort by** a field, then **Then by** up to three more – floor, then type, then length – each **Ascending** or **Descending**; numbers sort as numbers, and a row with nothing in the field comes last either way. Tick **Header** for a line over each group giving its value, **Footer** for a line under it with its count and subtotals – saying **Title, count and totals** ("Ground Floor: 5"), **Title and totals**, **Count and totals** or **Totals only** – and **Blank line** for a gap after it.

A later level's groups fall within an earlier's, their headings set further in. **Grand totals** closes the schedule with the same choice and a name of its own ("All walls: 11"). The grid groups by each level, the sheet sets each heading, footer and gap out as asked, and **Export CSV** writes the same lines. A schedule from an older file keeps its sort and group as the first levels.

## Calculated fields

In a schedule's editor → **Calculated** → **Add**: a value worked out for each row, shown as a column of its own. A **Formula** over the row's fields by name – `Length * Unconnected Height`, `[Clear Width] - 50`, `if(Width < 800, 1, 0)` – with + – * / ^, = &lt;&gt; &lt; &gt; &lt;= &gt;=, and if, and, or, not, round, roundup, rounddown, abs, min, max and sqrt; lengths in millimetres, areas in square millimetres, volumes in cubic millimetres, Yes as 1 and No as 0; held as a **Number**, **Length**, **Area**, **Volume**, **Currency** or **Yes/No** (a test).

It reads as it is typed – or says why not – and the fields it can use are listed to double-click into it. Or a **Percentage**: a field's share of the whole schedule's total, or of its group's. A cell that cannot be worked out is left with a dash and the reason shown over the table. Calculated fields can be sorted, grouped and filtered on.

## Conditional formatting

In a schedule's editor → **Formatting** → **Add Rule**: a field, a test – equal to, not equal to, greater or less than (or equal to), between, not between, contains, does not contain, has a value, has no value – its value (from and to for between), and a colour. Lengths compare in millimetres, areas in square metres, volumes in cubic metres – or with their units, 0.9 m, 7 m² – so "Area less than 7" means what it says.

The first rule a cell passes colours it in the schedule; **Show the colours on sheets too** prints them.

## A schedule on a sheet

Place **Schedule: ...** on a sheet: it is drawn as a table, the size its text is (2.5 mm, with no scale) – its title, its headings over their columns, each group under its heading with its subtotal, and its total; numbers set to the right. It reads the model each time it is drawn, so it is always the building as it is.

**Sheet List** lists every sheet by its number with its name, current revision and its date and issue date.
