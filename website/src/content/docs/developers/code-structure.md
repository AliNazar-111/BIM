---
title: "How the code is put together"
description: "The solution's projects, and the ideas the model is built on."
sidebar:
  order: 2
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

:::note
This part is for people working on the app's code. To use the app, start at [Getting started](/getting-started/).
:::

## The projects

| Project | Purpose |
| --- | --- |
| `BIMDesigner.Core` | The BIM model: elements, types, parameters, geometry. No UI, no database, no file formats. |
| `BIMDesigner.Infrastructure` | File formats and interoperability: `.bimx` serialization; IFC4 and IFC2x3 export and IFC import via Xbim.Essentials. |
| `BIMDesigner.UI` | WPF shell: the plan, section, elevation, interior elevation, 3D and sheet views; PDF, DWG and DXF export (DWG and DXF via ACadSharp, which also reads them in). Builds as `BIMDesigner.exe`. |
| `BIMDesigner.Tests` | xUnit tests over Core, Infrastructure and the UI. |
| `installer/` | The WiX MSI installer, built by `build/release.ps1` - not part of the solution. |
| `website/` | The product website and its documentation (Astro Starlight), the documentation made from this README by `npm run docs:import` - not part of the solution. |

`Core` references no WPF, which is what will let the same model back a web viewer or a
headless IFC exporter later.

## How the model is put together

```
BimDocument                    one project
├── Levels                     horizontal datums (§2.3)
├── Materials                  physical / graphical / identity data (§2.1)
├── ElementTypes               shared by every instance of a type
│   └── WallType               layers, fire rating, U-value, cost (§13.1 type params)
│       └── CompoundStructure  ordered exterior face → interior face
└── Elements                   everything placed in the project
    └── Wall                   where, how tall, which level (§13.1 instance params)
```

**Type vs. instance** is the difference between BIM and CAD. Layers, fire rating and cost
live on `WallType` and are shared: edit one and every wall of that type changes. Height,
offsets and mark live on the `Wall` and are its own.

**Quantities are never stored.** `Length`, `Area` and `Volume` are computed from the wall
and its type on every read, so they cannot drift out of date when either changes.

**Millimetres everywhere.** Lengths are mm, areas mm², volumes mm³, all as `double`.
Conversion happens only when formatting for display, in `BIMDesigner.Core/Units.cs`.

**Walls join by touching.** Two walls mitre because their endpoints coincide — there is no
stored join record to maintain or let go stale. `WallJoins` pairs the two walls' faces by
which side of the corner they fall on, so the mitre is the same whichever way either wall
was drawn. Snapping to existing endpoints is what makes the corners land exactly.

**A wall that runs into the side of another stops at its face.** It is cut back so it butts
against it, rather than carrying on to the other wall's centreline and pushing half a wall's
width inside it. The wall being run into is never altered — it simply passes through.

A run that has been **split** counts as one wall for this, which is what makes splitting a
wall leave a junction looking exactly as it did. And a wall whose neighbour carries straight on
is cut square *before* anything else is considered, even when other walls meet at the same
point: without that rule the two halves of a split wall each mitre with the stem between them
and meet as a notch.

An end is **butted square** rather than mitred in these cases, because in each of them a
mitre is either meaningless or ambiguous:

- the end is free, or a neighbour carries straight on;
- **three or more walls meet with no run through them** — no single mitre is right against
  two different neighbours, so picking one arbitrarily would just be wrong in a different way;
- the mitre would **reach too far** past the joint. As two walls approach parallel, their
  faces do too, and the mitre corner runs away — drawing the wall as a long tapering spike.
  This is the same mitre limit a vector-graphics renderer applies to a stroked corner. Two
  bounds apply, whichever is tighter:
  - **twice the wall's width**, which starts butting at about 29° between walls (the same
    cut-off as SVG's default mitre limit);
  - **half the shorter wall's length**, because a corner longer than the wall it belongs to
    is never right however wide the wall is.

  A corner too sharp to mitre is **bevelled** rather than left square: both walls share the
  mitre line out to a bevel across the tip, within those same bounds, so the outside of the
  corner is closed and neither wall runs through the other. Two straight walls only - a curved
  wall sharp at its joint is still butted square - and walls so nearly parallel that their
  inside corner lies past half the shorter wall are butted square too, as before.

**A branch meeting a wall at a shallow angle still stops at its face.** The cut along the
other wall's face is allowed twice the corner's reach, so a partition leaving a run at 20° is
cut along the run's face rather than square into its middle; under about 15° the face line
runs away and the branch is cut square.

**A wall's layers that go on into another wall are cut out of it.** A partition's studs that
run past a brick wall's outer leaf to its blockwork, at a corner it runs past, across a run of
two walls or coming in aslant, take their place out of the other wall's layers, so the plan's
layers and the 3D model build each piece once and the quantities count it once.

**Openings are positioned along their host, not in the project.** A door stores how far
along its wall it sits, never an X/Y point. Move the wall, drag its end, change its location
line, and every door in it follows without anything having to notice and update them. A
stored coordinate would fall out of the wall the first time the wall moved. (§2.5)

**Annotation reads the model; it does not repeat it.** A dimension holds references, not
coordinates, and measures them when it is drawn — so moving a wall moves the number. A tag
holds a field name, not text, and reads it when it is drawn — so renaming a door type
relabels every door on every sheet. Typed-in numbers and labels are how drawing sets come to
contradict the building they describe, and that contradiction is the most expensive kind of
error a set can carry onto a site. (§6.3)

A dimension whose ends only reference *points* is drawn in a different colour from one
attached to elements, because the reader should be able to tell which numbers will keep up
with the building and which will not.

**A section is a question too.** A section marker stores the cut line, the direction it looks
and how far it sees — and nothing else. The drawing is produced by cutting the model on every
repaint, so moving a wall moves it in the section immediately, and there is no regenerate step
to forget. Walls become vertical bands of their real layers, floors and roofs sit at their
true elevations, doors and windows leave gaps between their sill and head heights, and what
lies beyond the cut is drawn faded behind it. (§6.1)

Cutting lengthways along a wall would report metres of masonry as its thickness, so a wall
running within about 11° of the cut line is shown in elevation instead of being sliced.

**A sheet holds references, not pictures.** A viewport stores which view it shows, where it
sits on the paper and at what scale — never the drawing. The sheet asks the model for each
view on every repaint, through the same renderers the editors use, so a sheet is exactly as
current as the building is. Its size is derived too: extend a wall past the edge of the
building and the viewport grows to include it, rather than silently cropping it off the
drawing. (§6.5)

Millimetres on a sheet are millimetres of *paper* — the only place in the application where
they are not millimetres of building. The viewport is where the two meet, and the scale is the
conversion. Scale lives on the viewport rather than on the view, because the same plan is
legitimately 1:100 on a general arrangement and 1:20 on a detail. Fitting a view picks from
the scales that appear on a scale rule: a drawing at 1:87 cannot be measured.

The title block reads the project, so a project renamed once is renamed on every sheet, and
the scale it prints is the scale the viewports are actually at rather than one typed in and
forgotten.

**IFC is the handover format, and the one place we use a library.** File → Export IFC writes
IFC4: project, site, building and a storey per level; walls, floors and ceilings as
extruded solids; roofs as `IfcRoof`, a pitched one aggregating one slab per face; doors and
windows as real voids in their walls, with the door filling the
hole; rooms as spaces; furniture, sanitary fittings, kitchen appliances and lights as
`IfcFurniture`, `IfcSanitaryTerminal`, `IfcElectricAppliance` and `IfcLightFixture`, each
with the room it is in; and compound
structures as material layer sets, so a brick-on-block
wall arrives as brick on block rather than an anonymous lump. Property sets carry both the
standard IFC ones and every parameter our own elements report. (§8)

The schema is handled by **Xbim.Essentials** (CDDL), referenced from `BIMDesigner.Infrastructure`
only — Core does not know IFC exists. That is the opposite of the decision made for PDF, on
purpose: a PDF of our drawings is a handful of operators, while IFC4 is hundreds of entity
types with strict attribute ordering, and the failure mode is a file that looks right to us and
that Revit refuses. Element ids become IFC GlobalIds, so exporting twice says the same thing
and the receiving end can tell an edited wall from a new one.

**PDFs are written, not printed.** `BIMDesigner.UI/Export/PdfWriter.cs` emits vector PDF by
walking the same WPF drawing the sheet view produces — no dependency, no printer driver, and
the same file every time. Printing to a PDF driver would have been less code but would have
made the export depend on what happens to be installed on the machine.

Every geometry is flattened to polylines before it is written, so curves, arcs and text
outlines all become the one thing the writer has to understand, and the whole thing fits in a
single file. Text goes out as outlines rather than embedded fonts: nothing has to travel with
the drawing and nothing can be substituted at the other end.

The viewport frames and the paper's drop shadow are **not** exported. Both are editor
furniture, and a dashed box printed around every drawing would be read as part of it.

**A schedule is a saved question, not an answer.** Nothing about the building is stored in
one: the rows are produced from the model whenever it is opened. A stored table would be a
snapshot of the building as it was when someone last remembered to refresh it, and a
schedule nobody trusts is worse than no schedule. (§6.4)

Its cells are the elements' own live parameters, which is what gives the bidirectional
editing §6.4 asks for: typing a fire rating into the table writes it to the wall, because
the cell *is* the wall's parameter. There is no second write path that could drift.

A numeric column is only totalled if the sum is a quantity. Adding up five wall heights
gives 15 m of nothing, and a schedule that prints a meaningless total teaches its reader to
distrust the ones that mean something.

**A slab stores its outline; a room does not.** This is the sharpest distinction in the
model so far, and it is deliberate. A room is a *space that exists because walls enclose
it*, so its shape is traced live and follows them. A floor is a *thing someone decided to
build*, so its outline is its own — it does not change shape or vanish because a wall moved,
any more than a poured slab would. Picking an enclosed space is offered as a quick way to
sketch that outline, not as a link to it. (§3.2)

Floors, ceilings and roofs share one `SlabType` built on the same `CompoundStructure`
as walls, so material takeoff, cost and U-values work identically for horizontal and
vertical construction with no second implementation to keep in step.

**A roof is its edges.** A roof by footprint stores one thing per edge of its outline:
whether the roof slopes up from it. That single setting is the whole shape — all four edges
of a rectangle sloping is a hip roof, two opposite ones a gable, one a shed, none a flat
roof — and everything else is worked out from it: the faces, the ridges, hips and valleys,
the height over any point, and the area of the sloping surface a roofer would quote for.
None of it is stored, so a roof cannot disagree with itself.

**A roof is drawn, not guessed.** The Roof tool opens a sketch, as Revit's does: the outline
is picked off walls or drawn, checked when it is finished, and kept with the roof so Edit
Footprint can open it again. An edge picked from a wall is not a line but a position on that
wall — its face, or its core, and the overhang — so when the wall moves the edge goes with
it, whatever moved it, undo included. And a roof **stands on its base** rather than hanging
from it: its underside is at its level plus its base offset where it bears on the wall face,
its build-up rises from there, and an overhanging eave carries on down past the wall to its
edge, lower than the plate by the overhang times the pitch, as a built eave is. A new roof's
base is the top of the walls it was picked from, so it sits on them. (Roofs saved before this
hung down from their offset; they are lowered by their thickness on opening, so they stay
exactly where they were.)

The surface is the *lowest* of the planes its eaves define, each restricted to its own
inward side and to the wedge its two corners leave it. Four planes rising inward cut each
other into a hip roof without hips ever being mentioned. The wedge is what makes an L or a
T come out right: extended, a wing's eave plane passes under the main range lower than the
range's own roof, and without it would take a slice out of a roof it has nothing to do
with. At an outside corner each plane keeps the side where it is lower, which meets its
neighbour in a hip; at an inside corner it keeps the side where it is higher, which meets it
in a valley. Which side is which is asked a little way along the eave itself: asked at a
point in from the edge, as it once was, the answer came out the wrong way wherever the line
between two planes leaves the corner at under 26.6° - any corner sharper than 53°, or 25°
against 45° of pitch - and a triangle lost a third of its roof. An eave at an inside corner
beside a gable stops on the gable's line, rather than running on under the other wing down to
its own gutter height. It agrees with the straight skeleton that IfcOpenShell's roof tool
builds, and keeps working when the pitches differ. The build-up is measured square to the slope, the
way a roof is specified and built, so faces at different pitches still meet flush.

The common shapes are each tested as someone would build them — the list from Balkan
Architect's *10 Common Roof Shapes*: shed, gable, gable with catslide (one eave dropped
lower), clerestory (two sheds at different heights), hip, half-hip (end eaves raised so
they only clip the top), dutch gable (a hip cut off with **Cutoff Height** and a gablet
built on the deck), cross-gabled (a T footprint, valleys and all) and butterfly (two sheds
sloping from a central gutter). The gambrel is the one that cannot be built from a
footprint — each side has two pitches — and needs a roof by extrusion.

**A roof by extrusion is a section pushed back through the building.** Three clicks in plan
say where the section is drawn and how far the roof runs back from it; the section itself is
drawn square-on in a window of its own, starting from a gable, gambrel, barrel vault, shed or
butterfly and moved point by point from there. The line drawn is the roof's underside, and
its build-up stands on it, mitred at each change of pitch so the top runs through unbroken.
A section that stands a line upright, or folds back under itself, cannot roof anything and is
refused with the reason. Any line can be bent into an arc, and an arc is kept as one: a
barrel vault is a single arc, built from pieces fine enough to read as a curve, shaded as one
smooth surface in 3D and drawn in plan without a line along every join. The clicks lock onto
the corners of the walls, and the walls under the finished roof are offered attachment, so
the gable ends rise to the arch.

Roofs export as `IfcRoof` with the shape recorded on them — `HIP_ROOF`, `GABLE_ROOF`,
`SHED_ROOF`, `GAMBREL_ROOF`, `BARREL_ROOF`, `FLAT_ROOF` — a pitched one as an assembly of one `IfcSlab` per face, each
lying in its own plane, which is what IFC asks for. A roof is deliberately not exported as
a slab: a pitched roof is not a slab, and every quantity downstream would inherit the lie.

**A wall attached to a pitched roof rises to meet it.** Its top follows the roof's underside
along its whole length, so a wall under a gable end fills the triangle up to the ridge and
one under an eave stays at the plate. The outline is worked out from the roof whenever it is
needed, never stored, so a new pitch or footprint reaches the walls at once — and since it is
an outline, the wall's solid, plan cut, section, doors and windows and quantities all follow
it, as they do an edited profile. The underside is taken over the wall's inner face, so no
wedge of air shows along the inside of an eave wall; the extra is hidden in the roof's own
build-up. A stretch of wall running out past the roof steps back down to its own height. An
outline drawn by hand still wins, and curved, leaning and stacked walls keep a level top.
Finishing a roof picked from walls asks whether to attach them, as Revit does.

**Slope arrows are planes too.** An arrow in the sketch is a plane of its own — level across
the arrow, rising along it — and it takes its place among the eave planes by the same rule.
At each corner a face keeps the side of the line between it and its neighbour that its own
edge is on, which is what lets the two arrows of a dormer each take their half of the stretch
of eave between them, and the eave either side keep the rest. An arrow starting at a corner
beside a sloping eave starts at that eave's height, so a dormer continues the eave it is cut
into even where the eave overhangs; elsewhere its height is measured from the roof's base.
Faces that come out in the same plane — the two halves of a split eave — are joined into one.

**Round roofs are one surface.** A circle or an arc in a roof's sketch is kept as a circle or
an arc: sloping, it rises as a cone - a turret, a rounded bay, the apse of a wing. The roof
is built from pieces a few degrees wide, but the plan draws no hip down every join between
them and the 3D view shades them as the curve they are; Edit Footprint gives the arc back as
one line. **Rafter or Truss** says where a roof picked from walls starts its slope: on the
walls' outside faces for a truss, their inside faces for rafters.

**A dormer with walls is built as it is on site.** Its walls stand on the main roof - Attach
Base finds the roof a wall rises out of, the wall's base follows the slope, and a side wall
ends where it is buried in the roof, as a dormer's triangular cheek does. Its own roof,
**joined** to the main roof, is carried back until it meets it and trimmed where it runs in,
so the two meet in valleys; in plan it shows only where it is above. Then **Dormer Opening**
cuts the main roof away under it, between the inside faces of its walls, back to where its
underside meets the main roof. Every part of that is worked out from the elements each time,
so moving the dormer's walls or roof moves the hole.

**A building can start as a mass.** A mass is the shape of the building before it is one - a
box, a cylinder or any outline, so high, flat on top, tapered to a smaller top or a point, or
rising to a gable, hip or shed at a pitch - drawn see-through, with its gross floor area at the
levels it rises through, its volume and its surface area. Its faces are then made into the
building: **Wall by Face** stands a wall on a side, its outside face on the mass's face - leaning
in with a tapered mass, shaped to the gable at a gable end, in two halves round a cylinder;
**Curtain System by Face** puts a curtain wall there; **Floor by Face** lays a floor at each of
its mass floors, the mass's footprint at that height; **Roof by Face** makes its top a roof - flat,
pitched as its top slopes, or up from its foot to a point, a cone over a cylinder. Each is
remembered by the mass, and when the mass is changed **Update to Face** brings them all back to
it in one step.

**A loop inside a roof's outline is a hole in it.** Draw a rectangle, polygon or circle inside
the outline in the roof's sketch and it is cut straight down through the roof - a skylight, a
chimney, a light well - in 3D, section, plan, quantities and IFC. **Opening by Face** cuts one
square to the slope instead, as a rooflight is trimmed between rafters: drawn where it is on
the roof's top, its head and sill run square to the slope down through the build-up, so it is
further up the slope underneath by the roof's thickness times the sine of its pitch. The **Shaft** tool does the
same with a click, and through floors and ceilings too: a shaft is an element of its own,
between a base and a top, and cuts whatever roof, floor or ceiling it passes through, so a
chimney, a stairwell or a lift shaft is one thing to move. And a whole dormer can be
clicked onto a slope with the **Dormer** tool: the walls, its roof joined into the main roof,
and the opening under it, in one step - lowered to fit under the ridge if it would not.

Sloped glazing lays a roof in glass between glazing bars on each face, in its own slope (round 62). Not yet: openings cut square to the slope, fascias and soffits. (§3.3)

**A room stores where it is, not what shape it is.** Its outline, area, perimeter and volume
are traced from the walls around it each time they are asked for, so moving a wall changes
the room's area without anyone editing the room — the difference between a room and a
rectangle labelled "room". When the walls no longer enclose the point it is reported as
**not enclosed** rather than quietly reading zero, because a silent zero is how a wrong area
schedule reaches a client. (§3.7)

An unenclosed room reports **no area at all** — not zero — everywhere: in the property panel,
in a schedule and in a CSV export it shows a dash, and it is left out of IFC entirely. Zero
square metres is a claim about a room; a dash is not, and an area schedule has to be able to
tell the two apart.

Area is measured **to the wall faces**, not the centrelines. Measuring to centrelines would
count half of every wall as floor area, which is not what anyone builds, sells or heats.

**A wall's holes are derived too.** `WallOpenings` asks which openings are hosted in a wall
and returns the stretches that remain solid; the wall is drawn as those stretches. An
opening is not painted over the wall afterwards — the wall genuinely is not there. Deleting
a wall deletes its doors and windows, because a door with no wall would quietly corrupt
every schedule that counts them. (§2.5)

**A mitre cuts every layer on one line**, so a corner turns as a single piece of
construction.

**Three or more walls meeting with no straight run through share the junction.** Going round
the joint, each pair of neighbouring walls meets at a corner where their facing sides cross;
each wall is cut from the corner on one side of it, through the middle of the junction, to
the corner on the other. Every piece of the junction belongs to exactly one wall, so they fill
it once with no overlap and no gap. Where several straight runs cross, the heaviest carries
through and the rest stop against it. Two walls that cross part-way along both, with no end
there at all, are joined the same way: the heavier carries on and the lighter is drawn as two
pieces stopping against its faces. Anything that cannot be joined cleanly falls back to a
square end that overlaps.

**Each end can be told how to join**: Mitre, Butt, Run Through, Square Off or Disallow. A
corner has one join and two walls, so setting one end sets the other to match.

**Joined ends are not drawn.** A finished plan does not rule a line across every corner and
tee: the outline follows the faces, leaves a gap where another wall carries on, and closes
only exposed ends and the sides of openings.

**Finishes wrap** round exposed ends and into openings, as the wall type's *Wrapping at Ends*
and *Wrapping at Inserts* say: the wrapping layers outside the core turn the corner, and
everything they wrap round is set back behind them. In 3D the wrap into an opening is left
out, since there it would run the full height of the wall rather than stopping at the head.

**Levels are datums, and deleting one deletes what stands on it.** A wall constrained to a
level works its height out from it every time it is asked, so raising a storey raises every
wall that reaches it and every slab that sits on it, and the section redraws, with nothing in
between to update. Deleting a level cascades to everything hosted on it, as one undoable step;
walls that only reach *up* to it keep their height instead. (§2.3)

**Copying is three operations.** A copy gets a new id; a copied wall brings its doors,
rehosted onto the copy; and references within the copied set follow the copies while
references out of it stay put — a tag copied with its wall labels the new wall, a tag copied
alone still labels the old one. Marks are deliberately not copied, because two doors both
marked D-04 is a defect that reaches the site through the door schedule. (§2.4)

**Paste in place is how storeys are built.** Copy the ground floor, open the first floor,
`Ctrl+Shift+V`. A pasted wall's top constraint moves up with it, so a wall that reached the
first floor now reaches the second.

**Parameters are a view over real properties.** Geometry code reads `wall.Length` directly.
The property panel reads the same value through `GetInstanceParameters()`, which returns
`ParameterValue` objects bound to those properties. One source of truth, one uniform data
view — and the panel generates itself, so new categories need no new property-panel XAML.

**Large models stay quick to draw.** Joins and rules are worked out afresh whenever something
is drawn, so while one plan, section or 3D view is drawn `ModelCache` keeps what it works
out - each wall's end cuts, the walls near a point (from a grid over the plan), room outlines,
facts about the whole building - and drops it when the drawing ends or the model changes.
On a block of 225 rooms over three storeys (2,883 elements) a release build redraws the plan
in about 0.6 s and builds the 3D model in about 0.9 s.
