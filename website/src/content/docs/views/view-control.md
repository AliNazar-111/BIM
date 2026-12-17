---
title: "View control"
description: "Detail level, view templates, filters, phases and design options."
sidebar:
  order: 4
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Detail level, view templates, filters, phases and design options. 6 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Detail level by view

View tab → Coarse, Medium or Fine, or the plan's view bar, sets the detail of the view shown – the plan, or the callout open – and is kept by that view: one plan can be coarse while its callout is fine. One step to undo; saved.

## View templates

View tab → **Templates**: **Create from View** makes a template of the view shown – for plans, sections, elevations or 3D views – with its scale, detail level, walls shown by function, wall join display, and for a 3D view its visual style and what it shows. **Manage** lists them: rename, duplicate or delete one, and set each setting, ticked **Include** or not.

**Apply to View** sets the view shown from a template once. Pick a template as a view's **View Template** in its Properties to have it govern the view – a plan, a callout, a 3D view, a section, an elevation or an interior elevation: with nothing selected, Properties show the view last clicked into, its name, template and scale.

Governing it, what the template includes is set by it, shown greyed in the view's Properties and refused in the ribbon and the 3D bar, and a change to the template reaches every view it governs at once – one step to undo. Deleting a template leaves its views as they were, governed by nothing. Saved with the project.

## Phasing

Every element has a **Phase Created** – Existing, New or Future, or Temporary for works up only through the new – and a **Phase Demolished** in Properties. Each view has a **Phase** and a **Phase Filter** in its Properties (with nothing selected). In its phase an element is New (built in it), Existing (there from before), Demolished (taken down in it) or Temporary (up and down in it); one not built yet, or gone before, is not drawn.

The filters are Revit's: **Show All** (new as itself; existing faded, demolished red and dashed, temporary faded and dashed), **Show Complete** (the finished building: new and existing as themselves), **Show New**, **Show Previous + Demo** (a demolition plan: what stays and what goes), **Show Previous + New**, **Show Previous Phase**, **Show Demo + New**, and **None**.

Walls taken out of a view take their joins with them, so what stays is drawn whole. Dimensions, tags, notes and marks are not phased; a tag goes with what it labels. In plans, on sheets, in sections, elevations and 3D; a view template can carry the phase filter.

## View filters

Manage tab → **View Filters**: a filter picks things out by their parameters – the categories it looks at (none, every one), and rules as a schedule's filters are put: "Function equals Exterior", "Fire Rating contains 60", "Width is greater than 900" (lengths in millimetres), every rule passing or any. Added to the view shown, what it picks out is hidden, or drawn in a colour of its own, or faded – a later filter's colour over an earlier's – in plans, on sheets, in DXF and in 3D.

It says how many it picks out now. A view template can carry a view's filters to the views it governs. One step to undo.

## Design options

Manage tab → **Design Options**: sets of alternatives for part of the building – two kitchens, three porches – each with a primary. **Work On It** makes new work go into an option, until Main Model is picked again; anything drawn then is in it. Every view shows each set's primary unless its Properties pick another (**Design Option: &lt;set&gt;**).

**Accept Primary** makes the primary part of the building and deletes the other options with what is in them; deleting an option deletes what is in it. One step to undo; saved with the project.

## Detail level

View tab → Coarse, Medium or Fine — see below.

## How each detail level draws a wall

Detail level is a property of the **view**, not of the zoom. Zooming magnifies
the drawing; it never changes what the drawing contains, any more than leaning closer to a
printed sheet would.

| Level | Walls are drawn as |
| --- | --- |
| Coarse | One body in the wall type's coarse-scale fill colour |
| Medium | Every layer in its material's cut colour, no separating lines |
| Fine | Every layer, with a line between each |

At Fine, the separating lines are dropped once the layers fall below about two screen
pixels apart. That is a stroke-weight decision, not a content one: a 0.7 px line between two
sub-pixel bands covers more of the wall than the bands do, so the wall would read as a grey
smear. The layers themselves are always drawn.
