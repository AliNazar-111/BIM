---
title: Doors and windows
description: "Place, flip and size doors and windows, divide them with bars and mullions, and check them."
sidebar:
  order: 3
---

Doors and windows stand in walls. Each cuts its own hole in the wall it is placed in, and
moves with that wall. Its **type** sets its size, design, frame and glass; a single door or
window can be given its own size where it needs one. Each one is checked against the rules
as it is placed: a door or window that falls short is drawn red in plan.

![A plan with doors and windows: each door's swing is drawn, and the windows sit in the outside walls.](../../../assets/screens/architecture/doors-windows.png)

## Doors

### Place a door

1. Press `D`, or click **Door** on the Architecture tab. A plain single door is picked to
   start with (an inch-sized one in a US project).
2. Move along a wall. A preview follows the cursor.
3. Point at the side the door should swing toward. Press `Space` to swap the hinge side.
4. Click to place it.

New doors are marked 1, 2, 3 and so on. Tick **Tag on Placement** to tag each one as it goes
in.

### Flip a door

Select it, then:

- click the ↕ arrows to flip which way it swings;
- click the ↔ arrows to flip its hinge side;
- or press `Space`.

### What flipping shows on a shut door

A door is hung in its rebate with the leaf flush on the side it opens to, and its hinges
proud of that face. So **Flip Facing** moves the leaf across the reveal and takes the hinges
with it, and **Flip Hand** moves them to the other jamb. Both show in 3D without opening the
door. Casement and tilt-and-turn sashes are hung the same way.

### Set one door's own size

Select it and type in **Properties → Width** / **Height**. Only that door changes, and the
hole in the wall with it. Its **Area** follows. Set it back to the type's size and it follows
the type again.

### Set a door's own properties

In Properties:

| Property | What it does |
|---|---|
| **Sill Height** | How far up it starts. |
| **Head Height** | Moves the door up or down, not its size. |
| **Orientation** | In a slanted wall: **Vertical** or **Slanted**. |
| **Frame Type**, **Frame Material** | Its frame. A blank Frame Material follows the type. |
| **Finish**, **Mark**, **Comments** | For schedules and tags. |
| **Phase Created**, **Phase Demolished** | When it is built and taken out. |

### Stand a door upright in a slanted wall

A door placed in a slanted wall leans with it. One that was already in the wall when the wall
was slanted stays upright. **Properties → Orientation** changes it either way.

### Move a door to another wall

Select it and click **Modify | Doors → Pick New Host**, then click the wall it should go in.
Its type, sill and facing stay as they were.

### Open or shut a door or window

Right-click it and choose **Open** or **Close** (or tick **Properties → Open**):

- a door's leaf swings on its hinges in 3D, and a pair swings apart;
- a slider runs along its track;
- a window opens the way it works: see [What Open does to a window](#what-open-does-to-a-window).

### Pick a door's design

In the door type, **Leaf Design** is one of **Flush**, **Panelled**, **Glazed**, **French
Glazed**, **Half Glazed**, **Louvred**, **Arched Top Light** or **Full Glass**. For French
glazing, set the **Glazing Rows** and **Columns**.

**Trim Width** and its projections set the architrave round it.

### The template's doors

Besides plain single doors, the template has French double, single glazed, louvred bi-fold,
arched entrance and curtain wall glass doors, and the doors the rules ask for:

| Door | What it is for |
|---|---|
| **Front Door - 1000 x 2100** | 860 clear, half glazed in safety glass, U 1.4. |
| **Fire Door FD30S - 900 x 2100** | Self-closing, for between a house and its garage. |
| **Single - 1000 x 2100** | 850 clear, for a wheelchair user. |
| **Garage Door - Sectional 2400 x 2100** | A garage. |
| **Exterior Door - 36 x 80 in** | The IRC's egress door: 32 in clear by 78 in. |

## Windows

### Place a window

1. Press `N`, or click **Window** on the Architecture tab. A casement is picked to start with
   (a double-hung window in a US project).
2. Click a wall.

In a 3D view, click the wall where the window should go: it lands there, centred on the height
you clicked.

### Pick a window's kind

In the window type, **Operation** is one of: **Fixed**, **Casement**, **Awning**,
**Hopper**, **Sliding**, **Tilt and Turn**, **Double Hung**, **Louvred** or **Bay**.

The template has one of each, and four divided by mullions and a transom (see below). All are
1.6 W/m²K or better, except the louvred light, which is single glazed for a store or a porch.
The fixed picture window and the bay have toughened glass.

### What Open does to a window

Each kind opens the way it works:

- a casement or tilt-and-turn sash swings out about its hinge;
- a slider runs its sash across the fixed one, leaving half the window clear;
- a double-hung window pushes its lower sash up behind the upper one;
- a fixed light has nothing to open.

A pair of casements is hung one sash on each jamb, so they swing apart. Handles, catches and
glazing bars go with the sash they belong to.

### Glazing bars

**Glazing Rows** and **Columns** on the type divide the glass with bars. They are what one
sash is divided into, as joinery counts it: six over six is six panes in each sash of a double
hung, not six in the whole opening. A pair of casements gets the same division in each leaf.

### Divide a window with mullions and a transom

On the window type:

| Setting | What it does |
|---|---|
| **Lights Across** | That many lights side by side, with a mullion between each. |
| **Opening Lights** | One letter for each light, across: **O** opens as the window's Operation says, **F** is fixed. OFO is two side-hung outer lights, hung on the jambs so they swing apart, with a fixed light between. |
| **Transom Height** | A transom that far up from the window's bottom, with fanlights over it. |
| **Fanlights** | Fixed or top-hung. |
| **Mullion and Transom Width** | How wide the mullions and transom are. |

A light is 200 wide at the least, so a window takes only as many lights as its width holds.
The divisions are drawn in 3D, elevation and plan (each mullion across the frame, and each
side-hung light's own swing), handed with **Flip Hand**, and exported to IFC4 as the window's
partitioning.

The template has **Casement 3-Light**, a **2-Light with Top-Hung Fanlights**, a **Fixed with
Top-Hung Fanlight**, and a **Double Hung Twin** mulled as they are in the US.

## Checks

### Check a door against the rules

Every door has **Regulations** in Properties, for example "760 clear - It gives 760 clear.
Approved Document M ...". A door that falls short is drawn red in plan and counted with the
clearances.

Its **Clear Opening Width** (a door type setting, read-only) is measured as Approved
Document M and the IRC measure it: from the stop on one jamb to the face of the leaf, open at
90°, on the other. That is its opening less its 50 mm frames and its 40 mm leaf, so a 900
door gives 760 and a 1000 door 860. A pair is measured at its main leaf, a slider at its
opening.

| Rules | What is asked |
|---|---|
| **Approved Document M (M4(2))** | 850 through every external door, a pair's main leaf (2.20d-e, 2.21); 750 through an internal door (Table 2.1); a 300 nib beside the leading edge, on the side it opens to, of every external door and every door on the entrance storey (2.20f, 2.22). |
| **M4(3)** | 850 and the 300 nib for every door (3.22, 3.24). |
| **IRC** | One side-hinged door out, at least 32 in (813) clear by 78 in (1981) (R311.2). |
| **ADA** | 32 in (815) through every door (404.2.3). |

**Fire doors.** A door between the house and an integral garage (a room called a garage, or
with a car in it) must be FD30S and self-closing (Approved Document B 5.6, Table C1); under
the IRC, 20 minutes and self-closing (R302.5.1). In a house with a storey more than 4.5 m up,
the doors from habitable rooms onto the stair (its protected stairway) must be FD20 (2.5a,
Table C1 item 11b). A door type's **Fire Rating** is read for its minutes ("30 min", "FD30",
"E 30 Sa"), and it has a **Self-Closing** tick.

**Glass and heat.** Glass in a door must be safety glass, ticked as the type's **Safety
Glazing (BS EN 12600)** (Approved Document K 5.1; IRC R308.4.1). An external door's U-value
must be 1.6 at most (Approved Document L Table 4.1).

Two doors whose swings meet are called out once, on the one put in later. A swing door given
two leaves is drawn in plan as the pair it is.

### Check a window against the rules

Every window has **Regulations** in Properties. It says what the window opens, for example
"Opens 1080 x 1080 clear (1.17 m²)", measured through its 60 mm frame:

- a casement's or tilt-and-turn's whole sash (each sash of one over 1300 wide);
- half of a slider or sash window;
- a top- or bottom-hung light only part way;
- a fixed light not at all.

It then says what the window falls short of. A window that falls short is drawn red in plan
and counted with the clearances.

**Safety glass.** Its glass must be safety glass (**Safety Glazing (BS EN 12600)** on the
type) below 800 from the floor, and within 300 of a door's edge below 1500 (Approved
Document K, Diagram 5.1). Under the IRC (R308.4): within 24 in of a door's edge below 60 in;
a pane over 9 sq ft that is low and tall; within 60 in of a bath or shower in its own room,
but not one a wall away.

**Heat.** Its U-value must be 1.6 at most in an outside wall (Approved Document L Table 4.1).

### Does a room have the windows it needs

A habitable room shows **Windows** in Properties where it falls short:

- **An escape window**, opening 0.33 m² clear, 450 by 450, its bottom 1100 up at most. It is
  needed in every habitable room but a kitchen, on a storey up to 4.5 m above the ground, in
  a house with no protected stair (Approved Document B 2.2, 2.10). Under the IRC it is needed
  in every bedroom: 5.7 sq ft clear, 24 in high, 20 in wide, the sill 44 in up at most
  (R310.2). A top-hung roof window over a room in the roof counts, its bottom measured over
  the floor.
- **Enough opening to purge its air**: a twentieth of its floor through windows and outside
  doors that open wide, or a tenth through those that open part way (Approved Document F
  Table 1.4). Roof windows over it count: a top-hung one opens wide, a centre-pivot one part
  way. What opens wide and what part way are each given, to three places where two would
  round a shortfall away.
- Under the IRC, **glass** of 8% of its floor and **openings** of 4% (R303.1).

A hall, a landing, a stair, a bathroom, a utility room or a garage is not a habitable room.

### Check a divided window

A window divided by mullions and transoms is checked light by light:

- **Escape** is what one light gives. A mullion is in the way of climbing through two, so a
  pair of 405 lights is no escape window, where the same hole undivided is (Approved
  Document B 2.10; IRC R310.2).
- **Air** is every opening light's together, a fanlight's counted as opening part way
  (Approved Document F Table 1.4).
- **Safety glass**, under the IRC, takes each light as a pane of its own (R308.4.3).
- **Guarding** goes by where its lowest opening light is. A fixed light under a transom with a
  fanlight over needs no guard for opening low: its fixed glass is the guarding (Approved
  Document K; IRC R312.2).

### Mark glass so it is seen

In a building other than a dwelling, in England, a door, window or curtain wall type has
**Manifestation (Approved Document K 7.4)** in Edit Type. It is kept with the project and
copied with the type.

Glass people might walk into is called out in its **Regulations** where Manifestation is not
ticked (Approved Document K K5.2, 7.1, 7.4, Diagram 7.2). That is door-height glazing, coming
down below 850, a pane 400 wide or more whose glass runs right across 850 to 1000 or 1400 to
1600 above the floor. A window is checked by its lights, a curtain wall storey by storey by
its clear panes, and a glass door in a slim frame by its leaf.

Nothing is asked where something else already shows the glass is there (7.3b, Diagram 7.1):

- panes less than 400 wide;
- rails across both bands: a window's transoms, a curtain wall's grid;
- a glazed door in its stiles and rails;
- a glass door whose hardware set gives it a large pull handle or push plate;
- glass that cannot be seen through: obscured, frosted, etched, a spandrel.

Nor is it asked in a dwelling, which K5.2 leaves out, or under the US codes.

Ticked, the glass is drawn marked in 3D and in renderings: a frosted band 50 high in each zone,
across each pane that runs through it.

## See also

- [Walls](/architecture/walls/)
- [Curtain walls](/architecture/curtain-walls/), and the doors and windows in them
- [Rooms](/architecture/rooms/)
