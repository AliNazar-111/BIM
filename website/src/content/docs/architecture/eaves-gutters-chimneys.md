---
title: Eaves, gutters and chimneys
description: "Eaves, fascias, gutters, soffits and downpipes round a roof's edge, and chimneys through it."
sidebar:
  order: 8
---

A roof's edges are finished with an **eave** (the rafters and what closes them), a
**fascia** across the rafters' ends, a **gutter** hung off the fascia, a **soffit** closing
the overhang back to the wall, and **downpipes** taking the water down. Each can be put on a
whole roof at once, or edge by edge, and each follows the roof when it is edited.
**Chimneys** stand in the room and rise up through the roof.

![A roof's edge in 3D: a closed eave with its soffit, a fascia, a gutter and a downpipe.](../../../assets/screens/architecture/eave-gutter.png)

## Fascias, gutters and soffits

### Put fascias, gutters and soffits on a roof

Select the roof and click **Fascia**, **Gutters** or **Soffits** on its panel:

- a fascia goes all round, covering the ends of the roof, mitred at the corners and up the
  verges;
- gutters go along every eave, hung off the fascia;
- soffits close the overhang back to the walls.

A main roof selected covers its dormers too, and so does a whole dormer selected.

Or, edge by edge: Architecture tab → **Fascia**, **Gutter** or **Soffit**, and click the roof's
edges one after another. They become one continuous run; `Esc` starts another.

They follow the roof when it is edited. Change their type, material or offsets in Properties.
On a dormer, where its eaves run back into the main roof, they go in with them and stop inside
it, so nothing of them shows in the room under the main roof.

:::note
A roof flush with its walls has no overhang for a soffit. Select it and set **Overhang** in
Properties. Roofs picked off walls start at 450 mm.
:::

### Choose a fascia

Pick the type on the option bar, or change it in Properties.

**By material:** **Timber** (pine, cedar), **uPVC**, **Aluminium**, **Composite** (wood fibre
and resin) or **Fibre Cement**, beside the original painted boards.

**By profile**, the type property **Profile**:

| Profile | |
|---|---|
| **Square** | A flat upright board. |
| **Capping** | A thin cover board over a sound old timber fascia, its leg turned back over the old board's top. Its thickness is the old board and the cover together. |
| **Ogee** | An S-curved face along its top. |
| **Round** | Its bottom edge rounded back. |
| **Moulded** | The original board, with a capping nose. |

**Fascia** on a selected roof still picks the plain board that stands out most against the
walls and roof. To use any other, pick it on the option bar first.

### Choose a gutter

Pick the type on the option bar, or change it in Properties.

| Style | |
|---|---|
| **K-Style** | A flat back, and a front moulded like a crown moulding: the usual house gutter. |
| **Half Round** | The classic U trough. |
| **Box** | A big square channel, for commercial and large roofs. |
| **Fascia** | Deep and square-fronted, in place of the fascia board, on the roof's edge itself. |

**Materials:** aluminium (white, or anthracite for the fascia gutter), copper (bright, or gone
green-blue with patina), vinyl (PVC), galvanised steel and zinc, beside the original PVC ones.

Every gutter has an **end cap** closing each open end and **hangers** across it, at the type's
**Hanger Spacing** (600 mm; 0 for none). Tick **Leaf Screen** on the type for a guard over it.

### Choose a soffit

Pick the type on the option bar, or change it in Properties.

| Soffit | |
|---|---|
| **uPVC Solid** | Sealed, for porch or carport ceilings and warm roofs. |
| **uPVC Vented** | Perforated all over, to let air into the roof against damp and mould. |
| **uPVC Centre Vented** | A perforated strip down the middle. |
| **uPVC Hollow** | A light cavity board, in planks. |
| **Aluminium Vented**, **Timber**, **Fibre Cement**, **Steel (colour coated)** | By material, beside the original 12 mm board. |

In 3D a vented board shows its slots, a centre-vented one a band of them, and a hollow one its
plank joints.

To make your own, set the type properties **Board** (Solid, Vented, Centre Vented or Hollow)
and **Free Air Area (mm²/m)**: 25,000 for vented, 10,000 for centre vented, none for solid or
hollow. Each soffit's **Free Air Area** is that along its whole length, to check the eaves'
ventilation against.

Put under a verge that overhangs its gable, a soffit slopes up with the roof, over the ridge
and down the other side, bending where the ridge crosses it. Soffits are saved, and exported
to IFC.

### Add downpipes

Select a roof (or a gutter) and click **Downpipes**. One goes at each end of each gutter, and
at each corner of a gutter that goes all round, brought back to where the wall is.

Or Architecture tab → **Downpipe**, and click on a gutter where one should go, in plan or 3D.

Each downpipe is:

1. a **drop outlet** in the gutter's bottom;
2. a **swan neck** (two elbows) under the eave, back to the wall;
3. the pipe down the wall;
4. a **shoe** at its foot.

A dormer's gutters get one at their low front ends only, since the top end runs into the main
roof and is stopped. Each runs down the dormer's cheek onto the main roof, letting its water
onto the roof below. One put where the gutter runs into the main roof goes along it to where
it comes out over the roof, never down into the room.

Its shape (round, square or rectangular) and size come from the gutter's type: **Downpipe
Shape**, **Width**, **Depth**. It moves, copies and deletes with its gutter and roof, and can
be dragged along the gutter. Its **Height** and **Length** are in Properties. It shows in plan
and 3D, is saved, and goes to IFC.

## Eaves

### Build an eave

Architecture tab → **Eave**, then click a roof's eaves one after another. Or select the roof
and click **Eaves** on its panel, for every eave at once (a dormer's too). Pick the type on
the option bar:

| Eave | What it is |
|---|---|
| **Closed** | A soffit fixed under the rafters, sloping with them: vented uPVC, timber, or fibre cement with a one-hour underside. |
| **Open** | The rafters and the boarding over them on show, with a fascia over their ends. |
| **Exposed Rafter Tails** | No fascia: the rafters' ends cut to a shape, plain or with **knee braces**. |
| **Box Cornice** | A level soffit back to the wall, with a frieze board and a bed moulding under it, plain or with **brackets** or **corbels**. |
| **Abbreviated** | A frieze and moulding close under a roof that hardly overhangs. |

Over an eave, the roof is cut back to its rafters at the wall's face. Only the covering goes
on out; the rafters' layer, insulation and ceiling stop inside. The rafters are set out one by
one from the wall's corner at their spacing, with a fly rafter at each verge, a hip rafter at
each hip with the jacks cut against it, and blocking between them at the wall.

An eave takes over the soffits on its edges, and an exposed rafter eave the fascia too, so
nothing is built twice. Over an open eave, a fascia is as deep as the covering and the
rafters' ends.

### Change an eave's type

**Edit Type** changes:

- the **Eave** kind (a box eave brings its frieze and moulding with it);
- the **Rafter Width**, **Depth** and **Spacing**;
- the **Rafter Tail**: Plumb, Square, Slant, Cove, Bullnose or Scroll;
- the **Boarding** over open rafters;
- the soffit's material, thickness and **Board**;
- the **Frieze**, and the **Moulding** (Cove or Ogee) and its size;
- the **Brackets** (Bracket, Corbel or Knee Brace), with their spacing, height, depth and
  width. Under an open eave each goes under the nearest rafter;
- the **Underside Fire Protection**.

Its Properties count the **Rafter Tails** and brackets. It is drawn in plan by the overhang
it is under, in 3D and elevations part by part, and cut in section rafter by rafter. It is
saved, and exported to IFC with its kind, rafters, air and fire protection.

### Check an eave against the rules

An eave has **Regulations** in Properties, and is drawn red with the clearances where it falls
short.

**Air.** Under a cold roof (with its insulation on the ceiling), its soffit board, or the
vents in the blocking between open rafters, must let in BS 5250's 10,000 mm² a metre of eave
(25,000 under 15°), or the IRC's share of 1/300 (R806.2).

**Party walls.** Where a separating wall meets a closed, box or abbreviated eave, the
fire-stopping is carried into the eave over it, drawn in 3D and section. Approved Document B
asks for a compartment wall to be continued across any eaves (5.11b, Diagram 5.2 note 2).
Untick **Fire-Stopped at Party Walls** and it is flagged.

**Lot line (IRC).** An eave's edge less than 2 ft from the property line is not allowed. From
2 to 5 ft, its underside must be one-hour fire-resistive construction, heavy timber, or
fire-retardant-treated wood (Table R302.1(1)). Or tick **Fireblocked at the Wall**, for
fireblocking from the top plate to the roof sheathing (note a); its vents then air nothing.
With **Sprinklers Throughout** ticked in the plan's Properties, 3 ft takes the place of 5 ft
(Table R302.1(2)).

A closed eave's vented soffit shows its slots sloping with it, as a verge's does.

## Chimneys

### Put up a chimney

1. Architecture tab → **Chimney** (Roof panel).
2. On the option bar, pick its type and what goes **At its foot**: an open fire, a stove, or
   nothing.
3. Click where the stack goes: in plan, or on a roof in 3D.

It rises from the storey up through the roof, cutting the roof and any floors and ceilings
it passes, and stands as far above the roof as its **Height Rule** asks. **Extra Height**
stands it higher. Changing a chimney's type takes on the new type's size, flues and
fireplace.

![A brick chimney in 3D: the stack with its oversailing course, a pot set in flaunching, and lead flashing where it meets the roof.](../../../assets/screens/architecture/chimney.png)

### Where it stands

A chimney stands in the room, never in a wall:

- clicked on a wall, or within 600 mm of one, it turns its back to the wall and goes against
  its face, on the room side;
- in a corner, it also slides along the wall, clear of the other wall;
- dragged into a wall, it comes back out against the face, and arrow-key nudges stop at the
  face.

Its fireplace never faces a wall. If it is rotated, dragged, mirrored, pasted or arrayed so
its front is against a wall (closer than a hearth's 500 mm), it turns round 180° on its own,
with its back against that wall and its fireplace to the room. The **Rotation** property says
so when it does. Where it cannot turn, in a passage too narrow for it either way, it is left as
it is.

### The fireplace

Its fireplace opens into the room through the front of the breast: a wider, deeper breast up
to near the ceiling with the opening at the floor, blackened inside, a fire on its grate or a
stove standing in it, a slate hearth 500 mm out in front, and a timber mantel beam over it.
The flues start above it, so nothing is open underneath. With no fireplace, the stack is
solid for its first 600 mm.

### Chimney types

| Type | |
|---|---|
| **Masonry, brick with clay liners** | A brick stack. |
| **Precast pumice block system** | Round liners, steel terminals. |
| **Twin-wall insulated stainless**, **Air-cooled triple-wall metal**, **Type B gas vent**, **Concentric 60/100** | Round metal flues, banded at the joints, with a storm collar over the flashing, a rain cap, gas cap or concentric terminal, and a stove at the foot when it has one. |
| **Self-supporting steel stack** | With a plinth, platform and rail. |
| **Guyed steel stack** | With three wires to ground anchors. |
| **Industrial multi-flue** | A concrete windshield with its steel flues standing out of the top, and an aviation band. |
| **Solar chimney** | A glazed front over a dark absorber, open under its cap. |
| **Framed chase** | Round a twin-wall flue, under a metal chase cover. |

Each type carries its flue's **internal diameter**, **temperature**, **pressure**,
**condensate**, **corrosion** and **soot-fire** classes, its **clearance to combustibles**
(which opens up the hole it cuts through roofs and floors) and its **fire rating**, and reads
out its **EN 1443 designation** (T600 N1 D 3 G40). An industrial stack stands to its type's
own least height.

### How high it stands

The **Height Rule** is one of:

- **Approved Document J**, Diagram 17: at least 1 m above where it meets the roof, or as high
  as the ridge of a pitched roof where that is lower; 600 mm above a ridge within 600 mm.
  Through a roof of thatch or shingles, Diagram 18 (2.12): 1.8 m above where it meets the
  roof, with the ridge no stand-in for it; 600 mm above the ridge within 2.3 m of it, and no
  lower than the roof within 2.3 m (never past the ridge for that); and 1 m above the top of
  an opening roof window, dormer or other window within 2.3 m.
- **US 3-2-10**: 3 ft above the roof, and 2 ft above anything within 10 ft.

### How a brick chimney is built

A brick stack is built as a stack is: brickwork open down each lined flue, an oversailing
course near the top, a concrete cap with the flues through it, mortar flaunching round each
pot, hollow clay pots with a rolled lip (dark inside), and lead flashing let into the stack
where it meets the roof, with its apron dressed over the roof.

The plan shows the stack and its flues on every storey it passes, and the breast, its
fireplace opening and hearth (and a guyed stack's anchors) on its own storey. It is saved,
and exported to IFC as an IfcChimney with Pset_ChimneyCommon (number of drafts, fire rating),
its construction, flue size, designation and clearance.

For a plain hole through a roof or floor, such as a stairwell or riser, use a
[Shaft](/architecture/roofs/#cut-a-chimney-flue-or-shaft-opening).

### A fireplace on each floor of one chimney

Select a brick or block chimney. Properties lists **Fireplace on First Floor**, and so on for
every floor its stack rises through under the roof: set each to **Open** or **Stove**.

Each fireplace gets a flue of its own, never a shared one. The stack is widened to carry them,
with a 100 mm withe of brick between flues and at the faces, and says so.

The flue from the fireplace below rises straight up through the breast above, beside its
opening, with a 200 mm jamb between. The upper fireplace's smoke gathers over its opening, and
its flue leans across to its own place in the stack: no more than 45° from upright under
Approved Document J, 30° under the US rule, and upright again before the floor above.

Each fireplace has a steel damper 203 mm (8 in) over its opening, a hearth, a mantel beam and
its fire or stove, and each flue ends in its own pot. The plan of each floor shows its breast,
opening and hearth, and the flues where the plan cuts them.

It is refused, saying why, where there is no room for the breast, or for the flue to lean
across before the floor above. It is one step to undo, and is saved and copied.

## See also

- [Roofs](/architecture/roofs/)
- [Rooms under roofs](/architecture/rooms/#rooms-under-roofs)
