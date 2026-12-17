---
title: Roofs
description: "Pitched, flat, extruded and round roofs, dormers, roof windows, openings and sloped glazing."
sidebar:
  order: 7
---

A roof is drawn as a **footprint sketch**: its outline, usually picked off the walls under
it, with each edge either sloping up from an eave or standing as a gable. The roof is built
from the sketch, sitting on the walls it was picked from, and follows them when they move.
A roof the same all along, such as a gambrel or a barrel vault, is drawn instead as a section
pushed along its length.

![A house roofed in 3D: a hipped tiled roof with a gable dormer and a chimney, and gutters round the eaves.](../../../assets/screens/architecture/roof-3d.png)

## Drawing a roof

### Add a roof

1. Press `F4`, or click **Roof** on the Architecture tab. The roof sketch opens, on the green
   **Modify | Create Roof Footprint** tab.
2. With **Pick Walls**, hover just outside a wall and click. The edge goes along that face,
   out by the **Overhang** on the option bar, and follows the wall if it moves. Press `Tab`
   to pick the whole chain of joined walls at once.
3. Or draw the outline with **Line**, **Rectangle** or **Polygon**.
4. Click **Finish** ✓.

Corners between picked walls close by themselves. The roof sits on the tops of the walls it
was picked from. With **Defines slope** ticked it starts with a pitched roof type rather than
the flat one. **Cancel** ✗ throws the sketch away. When you finish a roof picked from walls,
it offers to attach the walls' tops to it, so the gable ends fill up to the roof.

### Change a line in the sketch

- Click a line's **△** to turn its slope on (filled, with its pitch beside it) or off (a
  gable end).
- With **Select Lines**, select lines and change **Defines slope**, **Slope**, **Overhang**
  and **Extend to wall core** on the option bar. `Delete` deletes them.
- To type a line's pitch, click the pitch shown beside it, type, and press `Enter`.

`Ctrl+Z` undoes the last change to the sketch, and `Esc` stops the line being drawn.

### Reopen a roof's sketch

Double-click the roof, or select it and click **Edit Footprint**.

### Why a roof won't finish

The lines at fault turn red and the status bar says why:

- the outline is open at the end of a line;
- lines cross;
- the sketch makes separate loops: a loop inside the outline is an opening, but one outside
  it would be a second roof, so make another roof for that part;
- a loop is inside an opening, or an opening encloses no area;
- a slope arrow no longer starts on a line of the outline.

### Slope a roof a way no edge says

In the roof sketch, click **Slope Arrow**, then click a line of the outline for the tail and
then where the slope rises to. On the option bar, **Specify** is either **Slope** (a pitch
from the tail) or **Height at Tail** (heights at both ends, and the pitch worked out between
them).

- One arrow on a flat roof makes it fall one way, diagonally from corner to corner if it is
  drawn that way.
- An arrow up from a raised gable end makes a half-hip.

### Draw a round roof

In the roof sketch, use **Circle** (the centre, then a point on it) or **Arc** (the start,
the end, then a point it passes through). A sloping circle makes a cone; a sloping arc rounds
off an end or a bay. **Split** divides an arc into two arcs of the same circle.

Two more arcs:

- **Tangent Arc**: click the end of a line already drawn, then where the arc ends. It leaves
  the line the way the line runs, and goes on arc after arc until `Esc`.
- **Centre-Ends Arc**: click the centre, where the arc starts, then toward where it ends. It
  goes the short way round.

### Take a roof line from something already drawn

In the roof sketch, click **Pick Lines**, then the edge of a floor, ceiling or other roof, a
wall's face, or a gridline. **Offset** on the option bar sets the line off toward the cursor.

Tick **Lock** on the option bar to keep the line on what it was picked from, wherever that is
moved afterwards, at the offset it was picked at, as **Pick Walls** lines do. A floor's edge
is found again by where it was if the floor gains or loses a corner; another roof's edge is
found by its own id, however that roof's outline is edited. A roof copied without what it is
locked to stays where it is put.

### Edit the lines of any sketch

These work in every sketch: a roof's footprint, and a floor's or ceiling's boundary. Turn on
**Select Lines** first.

| Tool | How |
|---|---|
| Drag a corner | Every line meeting there follows it, so a corner stays a corner. One step to undo. |
| **Move** | Select lines, click where from and where to. It copies only with **Copy** ticked. |
| **Mirror** | Click two points on the line to mirror about. It copies unless **Copy** is cleared. A mirrored arc bows the other way. |
| **Rotate** | Click the centre, then where the angle starts and ends; or type an **Angle** and click the centre. **Copy** turns copies. |
| **Array** | Type the **Count** (how many in all), then click where from and where the next one goes. Tick **Radial** and type the **Angle** round: 360 spaces them evenly all the way round; less puts the last that far round from the first. Then click the centre. |
| **Scale** | Type the **Scale** (2 doubles, 0.5 halves) and click the point to scale about. An arc keeps its shape. |
| **Align** | Click the line to align to, then a line running the same way. It is brought onto the first, with the lines at its ends following. |
| **Offset** | Type the distance and click the line on the side it should go. Its neighbours run on or back to meet it. Tick **Copy** to add a copy instead. |
| **Trim/Extend** | Click two lines, each on the part to keep, to square them to a corner. |
| **Fillet Arc** | Type the **Radius** and click two lines, each on the part to keep. Both are cut back square to where the arc meets them. It is refused, saying how much line it needs, when the radius is too big. |

`Ctrl+A` selects every line of the sketch, with its slope arrows, which go with the lines. A
line moved off the wall, gridline or edge it was picked from stays where it is put, and no
longer follows it. A floor's sketch arrayed into separate outlines makes a floor of each.

## Shaping a roof

### Change a roof edge

Select the roof and click one of its edges. It switches between an eave the roof slopes up
from, and a gable the roof is cut off at. Arrows show which edges slope while the roof is
selected.

### Reshape a whole roof

Select it and set **Properties → Roof Shape**: **Hip**, **Gable**, **Shed** or **Flat**.
**Slope** sets the pitch of every sloping edge at once.

### Change one eave's pitch or height

Select the roof. Properties lists **Slope at Edge N** and **Eave Offset at Edge N** for each
sloping edge. Drop one eave for a catslide, or raise the end eaves of a hip for a half-hip.

### Level the eaves of a roof

In the roof sketch, click **Align Eaves**. Each eave's height shows beside it. Click the eave
to match, then the eaves to bring to it. They are matched by their plate height, or, with
**Adjust Overhang** ticked on the option bar, by running their overhang out.

### Cut a roof off flat

Set **Properties → Cutoff Level** (None, Roof Base, or a level) and **Cutoff Offset**. The
roof stops there, with a flat deck on top: the base of a Dutch gable, with a small gable roof
placed on the deck.

### Change how the eaves are cut

**Properties → Rafter Cut**:

| Rafter Cut | |
|---|---|
| **Plumb Cut** | Straight down through the roof. |
| **Two Cut Plumb** | Straight down for the **Fascia Depth**, then level back to the underside, where a soffit goes. |
| **Two Cut Square** | Square to the slope for the fascia depth, then level. |

Fascia Depth can be anything up to the roof's thickness.

### Start the slope on the inside of the walls

Select a roof picked from walls and set **Properties → Rafter or Truss** to **Rafter**.
**Truss**, the default, starts the slope on the walls' outside faces.

## Roofs the same all along

### Add a gambrel, a barrel vault or any roof the same all along

1. Click **Roof by Extrusion**, next to Roof.
2. Click one end of the line the roof's section is drawn on, then the other end (the width it
   spans), then how far back the roof runs. Each click locks onto a wall corner near it: the
   ring and its label say **Outside corner**, **Inside corner**, **Wall end** or **Grid
   crossing**.
3. Draw the section in the window that opens. Pick **Gable**, **Gambrel**, **Barrel Vault**,
   **Shed**, **Butterfly** or **Flat**, with a **Rise** and **Overhang**. Then drag points,
   double-click a line to add a point, right-click a point to take it out, and drag the
   diamond in the middle of a line to bend it into an arc.
4. **Base** is how high above the level it sits. It starts at the tops of the walls under it.
5. Click **Finish**. It offers to attach the walls under it, so the gable ends close.

### Change an extruded roof's section

Double-click it, or select it and click **Edit Profile**. Its depth is **Extrusion Start** and
**Extrusion End** in Properties.

### Join a roof by extrusion to another

Click **Join Roof**, then the extruded roof by the end that faces the other roof, then the
other roof. It is carried on until its section is buried in the other roof, and trimmed where
it meets it, in valleys. Click them again to unjoin.

## Dormers

### Add a dormer in one click

1. Architecture tab → **Dormer**, or select the roof and click **Add Dormer**.
2. On the option bar, set **Gable**, **Shed** or **Hip**, and the **Width**, **Height**,
   **Slope** and **Overhang**.
3. Click on the roof's slope where the front wall should be.

The walls, the dormer roof, the join and the opening are made together, and one `Ctrl+Z`
takes them all back.

On a low roof, the slope gives way first (a gable or hip comes down toward the roof's own
pitch, a shed toward 10°), and then the height comes down to what fits under the ridge.
Where no dormer can fit, the status bar says so.

A dormer is roofed as the house is: tiles or slates on insulated rafters up to 250 deep. On a
heavier build-up (the 320 mm warm flat roof) it gets the lighter **Roof - Slate on Timber
Rafters 150mm**, which is not insulated; change it with the type list in Properties.

A click on the dormer's roof or any of its walls selects the whole dormer. `Tab`, or a second
click in 3D, picks one part.

### How a dormer sits in the house

Its walls stand on the roof, so they do not divide the room under it: the room runs on under
the dormer. A window in its front wall is as high over the floor as the wall stands on the
roof, sill and all. A 150 sill in a wall standing 1449 up the roof is 1599 over the floor:
too high to look out of sitting down or to escape by, not a critical location for safety
glass, and asked for no guarding.

Its roof stands on the main roof's trimmers, and its load is taken with the main roof's. When
the house or its roof changes and gives a dormer more room, it grows to the height asked, its
side walls running back under its roof and its windows growing with it; it comes down again
if the room goes. A window put in its front wall is made to suit it (smaller, keeping its
proportions, with wall left all round it) and stays inside its gable if the dormer is
changed.

### Change a dormer after it is built

Click it, then change **Roof Shape** (Gable, Shed or Hip), **Dormer Width**, **Dormer
Height**, **Slope** or **Overhang** in Properties. Its walls and roof are rebuilt together
where it stands, still joined into the main roof and opened under it, and one `Ctrl+Z` puts
it back. Windows in it are sized again to suit it, and a fascia, gutter or soffit that ran all
round it runs all round it again (a gable's gutters move to the front when it becomes a
shed).

Made too high for the roof, it is made as high as fits. Made too wide, the status bar says
why and nothing changes.

### Put a dormer in an eave

In the roof sketch:

1. **Split** the eave twice.
2. Select the middle stretch and clear **Defines slope**.
3. Draw two **Slope Arrows**, from its ends to its middle.

The middle of the eave lifts into a little gable, with its own ridge and valleys.

### Build a dormer from walls

1. Draw the dormer's three walls on the main roof, and **Attach Base** them. They stand on
   the roof and follow its slope.
2. Sketch the dormer's roof over them, then **Attach Top** the walls to it.
3. **Modify → Join/Unjoin Roof**: click the dormer roof's back edge, then the main roof. It
   runs back into the main roof and meets it in valleys.
4. Select the main roof, click **Dormer Opening**, then the dormer's roof. The main roof is
   cut away under it, between its walls.

## Roof windows and openings

### Put a roof window in a roof

1. Architecture tab → **Roof Window**, or select the roof and click **Roof Window**.
2. Pick the type on the option bar: centre-pivot roof windows, a top-hung escape window, or a
   fixed rooflight.
3. Click on the roof's slope, in plan or in 3D.

It lies in the slope, its frame standing up out of the roof, and the roof is cut away under
it. A top-hung one low enough over a room in the roof is that room's escape window. It
moves, copies and deletes with its roof.

It is refused, with the reason, over a ridge, hip or valley, off the edge, or over another
opening. One that opens is also refused on a slope flatter than 15°, the least roof windows
are made for; put a fixed rooflight on its upstand there.

### Change one roof window

Select it and change **Width**, **Height (up the slope)**, **Frame Width**, **Upstand**,
**Frame Material** or **Glass Material** in its own properties. That changes this window
alone: not the others of its type, and not the next one put in. A size that would not fit
where it is (over a ridge, off the edge, onto another opening) is refused with the reason.

Set **Frame Material** back to **&lt;by type&gt;** to take the type's again. The same
properties under **Type** change every window of that type that has not been given its own,
and the ones put in after.

### Move a roof window

Drag it, in plan or in 3D. In 3D, select it, then press on it and drag: it slides along the
roof under the cursor, lining itself up with whichever slope it is over. One Undo puts it
back.

It stops short of a ridge, hip or valley, the edge and other openings, saying why in the
status bar. A drag or Move in plan that leaves it somewhere it does not fit goes back, with
an error saying why. The arrow keys nudge it up to the edge of its slope and no further.

### Cut an opening square to a roof's slope

For a rooflight or hatch trimmed between rafters:

1. Structure tab → **By Face** (Opening panel).
2. On the option bar, set its **Width** across the slope and its **Length** up it, measured
   on the roof's face, not in plan.
3. Click on a roof's face where its middle goes, in plan or 3D. Its outline follows the
   cursor in plan.

It is cut square to the face: its sides straight down, its head and sill square to the
slope. So underneath, it is further up the slope than on top, by the roof's thickness times
the sine of its pitch.

It is refused where it would run off the face (over an edge, hip, valley or ridge) or into an
opening already there. It is one of the roof's openings: **Edit Footprint** shows it as a
loop, and it stays square to the face while its loop is left where it is. 3D, section, plan,
the roof's sloping area and IFC all take it out, and it is saved.

### Cut a hole of any shape in a roof

Select the roof and click **Edit Footprint**. Draw a **Rectangle**, **Polygon** or **Circle**
inside its outline and click **Finish** ✓. The shape is cut straight down through the roof.

### Cut a chimney, flue or shaft opening

1. Structure tab → **Shaft**, or select the roof and click **Shaft**.
2. Choose **Rectangle** or **Round**, and the size, on the option bar.
3. Click where its middle goes: in plan, or on a roof, floor or ceiling in 3D.

Clicked under a roof on the same level, it goes straight down through the roof, a little past
its top: a chimney or flue hole. Anywhere else it goes up through the floor of the level
above: a stairwell, a lift shaft or a riser. Clicked on a floor in 3D, it cuts just that
floor.

A shaft is an element of its own: move, copy, mirror or delete it and the holes go with it.
In Properties: **Base Constraint**, **Base Offset**, **Top Constraint** (Unconnected, or up to
a level), **Top Offset**, **Unconnected Height**, **Shape**, **Width**/**Depth** or
**Diameter**, **Rotation**, and **Cuts Through**, which says what it passes through.

### What a shaft cuts

Every roof, floor and ceiling between its base and its top, wherever it is over them. The hole
shows in 3D, section and plan, comes out of the quantities (a floor's **Area** and **Volume**
are less the hole), and goes to IFC as the whole slab with an `IfcOpeningElement` voiding it.
As in Revit, a shaft standing on a floor does not cut it: its base has to be below the floor
for that.

It is drawn on the plan of its own level, and of each level it passes up through, as its
outline with a cross.

## Glass roofs

### Sloped glazing

Give the roof the **Sloped Glazing - Aluminium Bars, Double Glazed 28mm** type, or tick
**Sloped Glazing** on a roof type of your own. Each face of the roof is then laid in glass
between glazing bars, in its own slope:

- bars up the slope at **Bars Up the Slope - Spacing**, along the eave, centred on the face;
- bars across the slope at **Bars Across the Slope - Spacing**, measured up the face from the
  eave;
- a bar along every eave, verge, hip and ridge;
- raked panes where a face narrows.

It is drawn in plan, and in 3D as glass you can see through, with its bars. Its properties
give **Glazed Area**, **Glazing Bar Length** and **Panes**.

It weighs its glass and its bars (**Glazing Bar Mass** a metre, at a metre of bar each way for
each spacing), and lets the overcast sky and the sun through for daylight. Its heat loss, SAP
and overheating take it as glazing, face by face: its U and g from the type, its frame factor
from the glass between the bars, facing down each slope at its pitch.

## Flat roofs

### Make a flat roof drain

1. Architecture tab → **Roof Drain**, or select the flat roof and click **Roof Drain**.
2. Click where each rainwater outlet goes, in plan or 3D.

The roof's insulation is then tapered so it falls to its drains. Each drain sits at the
bottom of four faces falling straight at it, with valleys from its corners, and a ridge
wherever two drains' falls meet. The deck stays flat, and what is on the insulation rises
with it.

The roof's **Drainage Fall (1 in)** sets how steeply. It is 1 in 40 to start: the design fall
that leaves 1 in 80 once built (BS 6229). The US code asks for 1/4 in per foot, about 1 in 48.
Properties give:

- **Fall along Valleys**, which is shallower: 1 in 57 at 1 in 40;
- a **Finished Fall Check** against 1 in 80;
- how many drains, and the **Thickest Tapered Insulation**;
- each drain's **Catchment Area**.

The plan draws the valleys, ridges and an arrow down each face; 3D, section and fascias follow
the falls. Drains move, copy and delete with their roof, and are saved and in IFC.

### Where a roof drain's water goes

Each drain's **Water Goes** in Properties is one of:

- **Down inside the building**: a rainwater pipe straight down through the floors (a sleeve
  is cut in each) to the drain under the ground floor;
- **Out through the roof's edge to a downpipe**: an outlet through the edge into a hopper head
  on the outside wall, and a downpipe down the wall to a shoe at the ground.

A drain put within 1 m of the edge goes out through it; one further in goes down inside. Only
one near the edge can go out through it. Its pipe shows in 3D and plan (on the storeys it
passes), with its **Pipe Length**.

### Lay a flat roof's falls by hand

1. Select the flat roof and click **Shape Editing**.
2. Type the **Rise** on the option bar.
3. Click a corner, a point on an edge, or anywhere inside, to raise the roof there. Less than
   none lowers it.
4. `Ctrl`+click two places for a **split line**: the ridge or valley the faces meet along.

The top becomes flat triangles through the points, with the insulation laid thicker or
thinner to them over a flat deck. Each point's rise is shown on the plan, and the faces'
falls are arrowed. Properties says **Shape Edited**, and gives the **Thickest Tapered
Insulation**.

**Reset Shape** puts it back as built. Once shaped, a roof's falls are its own: its drains no
longer set them.

## See also

- [Eaves, gutters and chimneys](/architecture/eaves-gutters-chimneys/)
- [Rooms under roofs](/architecture/rooms/#rooms-under-roofs), and their headroom
- [Walls](/architecture/walls/#make-a-wall-follow-the-floor-or-roof-above), attached to the roof
- [Trusses](/structure/framing/#put-in-a-truss), and the roofs that load them
