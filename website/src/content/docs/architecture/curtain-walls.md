---
title: Curtain walls
description: "Glazed walls: their grids, panels, mullions, doors and shopfronts, and the wind on them."
sidebar:
  order: 4
---

A **curtain wall** is drawn like any wall, but is built as a grid of glass panels framed by
mullions and transoms. Its type sets the grid spacing, the panels and the mullions. Each panel
can then be changed on its own: to other glass, a solid or spandrel panel, a door, or nothing.
Its mullions are checked as beams under the wind on the glass.

![A curtain wall in 3D: a stick system grid of glass panels, with a door cut into one bay.](../../../assets/screens/architecture/curtain-wall.png)

## Drawing curtain walls

### Draw a curtain wall

Choose the Wall tool, pick a **Curtain Wall** type, and draw as you would any wall: straight,
as an arc, or as a shape.

### Set a shopfront into a wall

Draw a curtain wall whose type has **Automatically embed** ticked, along the inside of a wall.
It cuts its own opening in the wall.

### Where a curtain wall meets another wall

It stops against the face of what it meets, like any other wall, and its frame comes with it:
the mullion at that end stands at the shortened end and the glass stops short of it, rather
than the glazing running on into the masonry and losing its edge.

### Make one wall of two in line

Select both and click **Modify | Walls → Merge Walls**. Or select one: the walls of its type
running on from its ends in a straight line join it. A glass gable split in two becomes one
sheet: the joint goes, and each half's grid lines, doors and glass stay where they were.

### Glaze a gable end up to the roof

Select the curtain wall under the gable (or click one of its panes and **Modify | Curtain
Panels → Select Wall**), then click **Attach Top**. Its glass runs up to the roof's underside:
the grid is set out to the ridge and cut off along the slope, the panes shaped to it, and a
mullion run up each slope. Bays wholly above the slope are left out.

**Curtain Grid** shows the gable shape. **Detach Top/Base** takes it back to its own height.

## The grid and its panels

### Change a curtain wall's grid or panels

Select the wall and click **Curtain Grid** on the Architecture tab. In the grid editor:

| To | Do this |
|---|---|
| Change a panel | Click it and choose what fills it: glass (clear, tinted, frosted, laminated, or an opaque spandrel panel), solid, empty, or a door of a door type you pick. |
| Move a grid line | Drag it. |
| Add a grid line | Double-click. Hold `Shift` for a horizontal one. |
| Remove a grid line | Select it and press `Delete`. |

### Take out part of a grid line

In **Curtain Grid**, click a line. Only the stretch between the lines crossing it is
selected. Press `Delete` (or click **Delete Selected**): that stretch goes, the panels either
side become one, and the mullion stops there, as Revit's Add/Remove Segments does. It shows
dashed; select it and Delete again to put it back.

Double-click a line to select all of it. A stretch whose removal would leave an L-shaped panel
is refused.

### Select one panel

Click the pane in a 3D view. Properties shows that panel alone: which bay it is, what fills
it, its glass, its door type, its size and its area. Clicking a mullion selects the whole wall.

With a panel selected, the **Curtain Wall** panel on **Modify | Curtain Panels** acts on the
wall it is part of: **Select Wall**, **Curtain Grid**, **Attach Top** and **Detach**.

### Move a panel

Select it and set **Properties → Distance Along Wall**. The bay slides along the wall, lines
and all, keeping its width. **Height Above Floor** says where its underside is.

### Resize a panel

Select it and set **Properties → Width** / **Height**. The grid lines round it move, and the
bays beside it give up what it takes.

### Reglaze a whole curtain wall

Select the wall and set **Properties → Glass**. Every panel follows it, except the ones given
glass of their own.

## Doors and windows in curtain walls

### Put a door in a curtain wall

Choose the **Door** tool and click low on the curtain wall. A bay is cut for the door, with
glass beside it and a transom light over it, and the mullion under it goes. A panel that is
already a doorway is taken as it is.

Only a **Curtain Wall Door** type can be a panel, so a glass one of the nearest size is used.
Tick **Curtain Wall Door** on any door type to offer it. Making the panel glass again takes the
door away.

### Mirror a curtain wall door

Select the panel and press `Space` to flip which way it opens, or click **Modify | Curtain
Panels → Mirror** to hang it on the other side. **Properties → Flip Hand** / **Flip Facing** do
the same.

### Open a curtain wall door

Right-click the panel and choose **Open** (then **Close**), or tick **Properties → Open**. It
swings out of its bay like any other door. A panel that is not a door has nothing to open.

### Keep a door clear of the eaves

A door opens only to a side it has room to. One that would swing up into a soffit or a roof's
overhang, such as a tall shopfront door under the eaves opening out, is opened the other way
instead. **Flip Facing** (or `Space`) will not turn it to open out; a warning says what it
would hit. New doors are hung to open to the side they clear.

### Put a window in a curtain wall

Choose the **Window** tool and click the curtain wall where the window should go. It is cut
into it like a window in any wall: an element of its own, selected on its own, with its own
type, size, **Sill Height** and **Distance Along Wall**. The glass and the mullions give way to
it, and it shows in the **Edit Curtain Grid** elevation where it sits.

Or, from the grid editor: **Curtain Grid** → **Window (cut into the wall)**. Pick the type, set
how far along and up from the middle of the panel it goes, then click a panel.

## Curtain wall types and mullions

### Make or edit a curtain wall type

Architecture tab → Wall Types → **New Curtain**, or pick a curtain type. It sets the grid
spacing, the panels and the mullions.

### Mullion types

Architecture tab → Curtain → **Mullion Types** lists the mullions curtain walls are framed
with, each a type of its own:

| Section | |
|---|---|
| **Rectangular** | So wide each side of its line, so deep, offset in or out, with a **Cover Cap** standing out of its face as a stick system's pressure plate cap does. |
| **Circular** | A round mullion. |
| **L**, **V**, **Trapezoid**, **Quad** | Corner sections, with their two legs. |

Each is **Aluminium**, **Steel** or **Timber**, hollow (with its extrusion's wall) or solid,
with its material, and how stiff it is across the wall (**Second Moment**).

The template has boxes 50 x 100, 50 x 150 and 65 x 200, a capped 50 x 150, a round 50, steel
60 x 120, timber 60 x 140, and the four corners. **Duplicate** makes one of your own. A
mullion type that frames a curtain wall type cannot be deleted.

### Frame a curtain wall type's lines

In Wall Types, pick a curtain type and set its **Vertical** and **Horizontal Mullion Types**:

- **Interior**: between panels;
- **Border 1** and **Border 2**: the wall's start and end, or its bottom and top.

Each is a mullion type, or **None** (the glass butted). **Join** says whether the mullions run
through with the transoms stopping at them, or the transoms run through.

The same settings are in Type Properties. The wall is as thick as its deepest mullion. The
template's **Curtain Wall - Stick System 1500, Capped** has capped mullions and transoms between
panels, and plain boxes round its edges.

### Change one mullion

In **Curtain Grid**, click a stretch of a line (double-click for all of it), and pick
**Mullion on the Selected Line**: **As the type**, **None - the panels butted**, or any mullion
type.

The choice stays with that stretch when the line is dragged, or the wall is split, joined to
another, or split at a floor. When another line splits it, both halves keep it.

### Turn a corner in glass

Give a curtain wall type a corner mullion (L, V, trapezoid or quad) as its **Border 1** or
**Border 2**. Where two curtain walls meet at an angle, one corner mullion stands there, built
by one of them and shaped to the angle between them, and each wall's glass stops where its leg
ends. Away from another curtain wall it is a box like any other.

## Wind and fixings

### Check a curtain wall's mullions

Each mullion is a beam under the wind on the panels either side of it, held at the floors it
passes: its deflection is 5wL⁴/384EI, from its section and what it is made of.

| Rules | Mullions in outside walls |
|---|---|
| CWCT standard for building envelopes | span/200 up to 3 m; 5 mm + span/300 up to 7.5 m; span/250 beyond |
| US codes | span/175 or 3/4 in (IBC 2403.3); span/240 + 1/4 in over 13 ft 6 in (AAMA TIR-A11) |

Each transom is checked too, and for how far its glass makes it sag between its setting
blocks: span/500 or 3 mm (span/360 or 1/8 in in the US).

A curtain wall shows **Mullion Deflection** in Properties, and its worst member among its
**Regulations**. The wind on each member is worked out for the site where a basic wind speed is
set (below). Otherwise it is the **Wind Pressure on Cladding (kPa, with no wind speed)** in the
plan's Properties, 1.0 to start with.

### Work out the wind for the site

In the plan's Properties, set:

- **Basic Wind Speed**: in England, the UK National Annex map's, in m/s (Figure NA.1); under the
  US codes, the design wind speed for the building's risk category, in mph (ASCE 7 Figure
  26.5-1);
- **Site Altitude**;
- **Terrain Upwind**: sea or coast, open country, suburban, or town.

**Wind on Cladding** then shows the pressure at the building's height. Set the speed back to 0
to give the pressure yourself.

**In England** it is BS EN 1991-1-4's peak velocity pressure: the map speed raised for altitude
as the National Annex has it (1 + 0.001A, less above 10 m), and the terrain's roughness and
gusts by the Eurocode's own expressions (4.3 to 4.5) rather than the National Annex's charts.
On each member, the wall coefficients of Table 7.1 (zone A within a fifth of e of a corner, B
within e, C beyond, D on the face into the wind) for the area it carries, between the 1 m² and
10 m² values, against +0.2 or -0.3 inside.

**In the US** it is ASCE 7-16's qh at the building's height (Kz for the exposure, Kd 0.85), with
the components and cladding coefficients for walls (zone 5 near a corner, zone 4 beyond) for
its effective wind area, against ±0.18 inside. Its deflection is checked at 0.6 times that
(IBC 2403.3).

The building's height is its highest wall over the ground, and its corners are where its
outside walls end.

### Anchor and splice the mullions

In Wall Types, pick a curtain type and open **Fixings** (or Type Properties):

| Setting | |
|---|---|
| **Mullions Anchored at Floors** | A bracket behind each upright at every floor it passes, at its base and at its head. |
| **Mullion Splices** | Joins each upright to the next length a little above every floor, or every other floor (**Splice Above Floor**, 300 to start with), with a **Stack Joint** gap between. |
| **Anchor Capacity** | What the maker rates each anchor at, to check it against. |

The Stick System type is anchored and spliced at every floor, with 25 mm joints. Each anchor
takes the wind on half the span either side; the one at the foot of each length takes its
weight too (its glass and itself), and the rest are slotted.

**Mullion Anchors and Splices** in Properties says how many there are and the worst loads. They
are checked:

- each stack joint must be wide enough for its length's movement over the -17 to 82 °C a metal
  face sees (AAMA's curtain wall guide specification: aluminium 0.023 mm per metre per degree,
  steel 0.012, timber 0.005), with 1/2 in of slab-edge deflection and 1/8 in of column
  shortening;
- no aluminium length may be longer than the 24 ft (7.3 m) mullions are sold in;
- no anchor may be over its capacity.

They are drawn in 3D and exported to IFC4: each mullion and transom as an IfcMember of its own,
named for its type, and each anchor as an IfcDiscreteAccessory bracket.

## See also

- [Floors against a curtain wall](/architecture/floors-and-ceilings/#floors-against-a-curtain-wall),
  and spandrels at the floors
- [Mark glass so it is seen](/architecture/doors-and-windows/#mark-glass-so-it-is-seen)
- [Glass as guarding](/architecture/railings/#glass-windows-and-doors-as-guarding)
