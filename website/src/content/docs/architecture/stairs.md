---
title: Stairs
description: "Put in a stair of any shape, reshape it by its handles, and check it against the rules."
sidebar:
  order: 9
---

A stair is laid out for you. You say where its first riser goes and which way it runs, and
it works out its own risers and treads from the storey's height and its type's limits. It
cuts its own opening in the floor above, puts on its handrails and guarding, and is checked
against the rules as it is drawn. When a level moves or a floor gets thicker, every stair on
it lays itself out again.

![A timber stair in 3D, with the deck it climbs to hidden: a quarter turn on winders, with a balustrade up both sides.](../../../assets/screens/architecture/stair-3d.png)

## Putting in a stair

### Put in a stair

1. Architecture tab → **Stair**.
2. Pick the shape, which way it turns, and its width (900 to start with) on the option bar.
3. Click where its first riser goes, then which way is up.

It runs from the floor it stands on to the floor of the level above. The storey's height is
shared equally among as few risers as keep each within the type's **Maximum Riser Height**
(a 3000 storey gives 15 risers of 200), at the type's **Going** (225).

### Stair shapes

| Shape | What it is |
|---|---|
| **Straight** | One straight flight. |
| **Quarter Turn** | Turning a right angle, on a landing or on winders: three treads fanned round a 100 newel post, each at least 58 at its narrow end. |
| **Half Turn** | Coming back beside itself, with a 100 well between, on a landing or on six winders round two newels, one at each end of the well. |
| **Spiral** | Treads fanned round a 120 column, each turning as far as makes its going along the middle the type's. |
| **Curved** | Round an open well, 1500 in from its centre. |
| **Bifurcated** | One flight, half as wide again, up to a landing that splits into two flights going off either way. |
| **Three Quarter Turn** | Three equal flights turning a quarter twice, on landings or winders. |
| **Custom** | Drawn by clicking along its walking line: its foot, each place it turns, then a double-click (or a second click) where it ends. |

**Balanced winders.** A quarter or half turn can be on balanced winders instead: no newel,
every tread the flight's going along the middle, and the turn's taper shared out among the
treads either side of it. As few treads are tapered as leave each 75 at its inside end, or as
many as there are. A quarter turn of 15 risers tapers nine treads, the narrowest 84 at its
inside end. It falls back to winders round a newel when there are too few treads either side.

**Custom stairs.** A custom stair turns up to a right angle either way at each corner, to the
nearest 15°, on a landing as wide as the stair round the corner (or, on winders, three round
a newel at each right angle). Clicked straight on, it has a landing part way up a straight
run. Its treads are shared among its flights in proportion to their length, and its handles
(a dot at each turn and at its head) reshape its walking line.

**Spiral and curved stairs.** Set the **Inside Radius** on the option bar (0 for the usual).
A spiral comes up through a round hole its own size, onto a quarter-circle landing level with
the floor. You step off the landing across its outside edge, where the guarding round the
stairwell is left open; its far edge, which drops to the stair below, has its own balustrade.

### Draw a stair down, or in 3D

On the option bar, **Auto** decides as the stair starts. Click where the stair starts, then
the way it runs:

- drawn from the edge of a floor, deck or terrace out over open space, with nothing to stand
  on ahead, it goes **down** to the storey below, its head where you clicked;
- otherwise it goes **up**.

The preview shows which before you click.

**Down from here**: click the stair's head (this storey's floor, or a balcony's or terrace's
edge), then the way down. It is laid out from the floor of the storey below, up to where you
clicked, its last flight coming up the way back.

**In 3D**, with the Stair tool, click a floor, a terrace or the ground. A straight stair is put
there, its foot there going up or its head there going down, from the storey whose floor was
clicked. Turn, move and reshape it by its handles.

Its clicks snap to the corners of floors, balconies and terraces on this level and the one
above, to railings' corners, beams' ends, columns and stairs' heads, and, near nothing, to the
nearest edge or wall line.

### A stair up every storey

Set a stair's **Repeat Up To** to a level higher than the one it reaches. It goes on up storey
by storey, each flight laid out from that storey's floor to the next, with its own risers
worked out from that storey's height. It cuts each floor it comes up through, and is drawn on
each storey and in 3D on each.

Where it comes up to a floor and goes on up from it, the guarding round the stairwell stops
where its next flight's lowest treads take over. Anything that falls short only further up is
said, with the storey it goes up from.

### What is in its Properties

Its Properties show its risers, riser height, going and pitch, and set **Risers Before the
Turn**, **Top Level**, its offsets, **Direction**, **Handrails** and **Cut the Floor Above**.

## Reshaping a stair

### Reshape a stair by its handles

Select one stair with the Select tool, and its handles show in plan and in 3D:

| Handle | What dragging it does |
|---|---|
| Arrows on its sides | Widen it. The other side stays put; a split stair widens both ways. |
| The dot where its first flight ends | Moves the turn a riser at a time up or down. |
| An arrow on a half turn's second flight | Pulls it away to widen the well. |
| Arrows on a spiral's or curved stair's inside and outside | Change its radius and width round the same centre. |
| **↻** in front of its foot | Turns it round its foot, in whole degrees, snapping to 15°. |
| **⇄** beside it | Flips it: a turning, spiral or curved stair turns the other way, and a straight one is reversed. |
| **▲** at its top and **▼** at its foot (3D only) | Raise its head off the level it reaches, or its foot off its floor. |

It lays itself out again as you drag (risers, going, opening, handrails), and the status bar
says what it has become and whether it still meets the rules. It stops where it can go no
further. Each drag is one step to undo.

### Copying, mirroring and moving levels

- Pasted up a storey, a stair goes on up to the next level, repeating as far further as it
  did. With no level above, it keeps the height it had.
- Mirrored, or a straight stair turned to go up the other way, its handrail on one side and
  its bullnose stay where they were in plan.
- Its top level is offered only from the levels above its base, and no base, top or offset
  that would leave it not rising is taken. A level moved below it afterwards is said.

## How a stair is built

### What carries the treads

The type's **Support** says what carries its treads:

| Support | |
|---|---|
| **Closed Strings** | The treads are housed in strings. |
| **Cut Strings** | The open side's string is cut to the steps, so the treads sit on it with their ends showing. A closed string still runs along a wall. |
| **Mono Stringer** | One steel spine up the middle, with a bracket to each tread. |
| **Steel Stringers** | Dark steel plates either side. |
| **Cantilevered** | Each tread built into the wall beside it, with nothing under it. It warns if no side runs along a wall. |

A concrete stair is cast as one, and a spiral's treads are fixed to its column, whatever the
Support says.

**Open Risers** can have **Bars Across Open Risers**: a bar halfway up each gap between the
strings, or, with no strings, an upstand hanging from each tread.

**Balustrade** is **Balusters** or **Glass**. Glass is toughened panels under the handrail,
standing on the string or the floor, or fixed to the side of a stair with no string.

The template's stair types include **Timber, Cut String**, **Oak Treads on a Steel Spine**
(with glass), **Oak Treads on Steel Stringers**, and **Floating Oak Treads** (with glass).

### Shape a stair's steps

- **Bottom Step**, on the stair: a bullnose at its left, its right or both. The end of the
  first tread is rounded out past the side, a half round as deep as the tread.
- **Nosing Profile**, on the type: **Square**, **Rounded** (a half round as thick as the
  tread) or **Chamfered**.
- The **Riser**, **String**, **Handrail** and **Baluster Materials**, on the type: each its
  own, or as usual.

### Stair handrails

**Handrails** set to **Auto** looks at the walls beside the stair:

- open sides get a balustrade: newels at the ends and turns, balusters 120 apart (88 clear,
  short of the 100 sphere), and an oak handrail 900 over the pitch line;
- a side against a wall gets a rail on the wall where one is needed: on both sides of a stair
  1000 wide or more, or on the left of one between two walls.

The stairwell on the floor above is guarded round its open edges, except where the stair
comes up. Or set **Both Sides**, **Left Side**, **Right Side** or **None**.

### Handrail details

On the stair type:

| Setting | |
|---|---|
| **Handrail Profile** | **Round** (a 44 mopstick, to start with) or **Rectangular**, with its **Diameter or Width** and **Depth**. |
| **Handrail Clearance from Wall** | 60: the gap a hand needs. Steel brackets from the wall to the rail, no more than 900 apart. |
| **Handrail Extension at Ends** | How far a wall handrail runs on, level, past the top and bottom risers (300 in a building other than a house). |
| **Handrail Ends** | **Return to Wall**, **Return to Floor**, **Post** or **Cut**. |
| **Guarding Height on Landings** | 920: how high it stands where it is level, along a landing and round the stairwell above, apart from the handrail's 900 over the pitch line. |
| **Second Handrail at 600** | A lower rail, for children. |

A round rail is one smooth bar round its corners, and up a spiral's helix.

## Where a stair goes

### Stair openings and headroom

A stair cuts its own opening in the floor over it: a floor, a ceiling, or a flat roof deck
the storey above stands on (a pitched roof is left alone). The opening goes over the steps
that would otherwise have less than 2000 headroom (6 ft 8 in under the IRC), so it is as long
as it needs to be and no longer, and the floor's area is less the hole.

In plan the floor above shows the hole, the stair seen down it, and a **DN** arrow. Turn
**Cut the Floor Above** off, and the stair warns of its headroom instead.

### A stair through a roof

A stair cuts a pitched roof it comes up into (under the eaves outside, or up into an attic)
over each step the roof comes down into the headroom of, as it cuts a floor. Turn **Cut the
Roof** off, and its headroom under the roof is said instead; **Make It Pass** turns it back
on.

A stair's **Cuts Through** says what it has cut openings in (each floor, flat roof and roof,
with its level), or that nothing over it comes into its headroom.

### What a stair meets

- Its headroom is measured under a pitched roof coming down over it, as up to an attic or
  under the eaves outside, where it is not cut for it. It is said, with a dormer or a higher
  place for the stair as the way out.
- A wall across its steps is said, step by step. One along its side, or under it, is not.
- A door at its foot or its head is found by the height of its sill, so one up a wall two
  storeys high counts at the floor it opens onto. None may swing out over its top steps.
- Round a stairwell, only the edges with floor beside them are guarded.

### A stair outside

A stair stands on whatever is in front of its first riser (a floor, or a patio set down below
the level), and comes up to whatever it is stepped off onto at its head: a balcony, deck or
roof terrace set down a step below the storey's floor, raised on its decking, or a flat roof
with its falls, as high as that is there. Where the storey's height would leave it short of a
deck close by, it is laid out to the deck's height.

It says when it comes up short of the floor beside it, or runs on past a deck's edge into it;
**Make It Pass** sets its foot back so it comes up at the edge. Put down outside the walls, it
is marked **Outside**, and a house's stair outside asks for goings of 280 at least (Approved
Document K, Table 1.1). It is exported as IsExternal.

A few steps need no handrail: two risers in a house, three under the IRC. An open side left
without a railing is said where it drops more than 600 in a house, beside two risers
elsewhere, or more than 30 in under the IRC.

Under Approved Document M, a stair outside that is the only way up to every outside door of
the house says so. M4(2) and M4(3) ask for a step-free approach to the entrance, or to another
entrance (2.6, 2.7; 3.7, 3.8): a ramp beside it, or another door reached without steps.

### A stair hung from a terrace stays there

A stair whose head comes up onto the edge of a terrace, balcony or deck (up to it from the
garden, or drawn down from it) keeps its head there whatever is changed: its **Shape**,
**Turns**, **Width** or base, the type picked for it, or the type's **Going** and **Maximum
Riser Height**. It is laid out back from its head, coming up onto the terrace the way it did,
its foot going where it must, and the railing stays open for it.

A spiral is set beside the terrace, its landing stepped off onto it, with the railing open as
wide as the stair. **Make It Pass** keeps it there too. A stair coming up through a floor
inside keeps its foot instead. Each change is one step to undo.

## Checking a stair

### What a stair is for

A stair's **Use** sets the limits Approved Document K holds it to (Table 1.1):

| Use | Rise | Going | Also |
|---|---|---|---|
| **Private**, within a dwelling | 150 to 220 | 220 to 300 | 42° at most |
| **Utility** | 150 to 190 | 250 to 400 | 16 risers to a flight |
| **General Access** | 150 to 170 | 250 to 400 | 12 risers to a flight |

A stair drawn in an office, a shop or any building other than a home comes in as **General
Access**. One left at Private there is checked as one (a private stair being one within a
dwelling), unless it stands in a room named into a dwelling. So is a block of flats' common
stair: one in a room named into no flat, where flats are named.

A utility or general access stair, in a building other than a dwelling, also wants closed
risers, nosings standing out 25 at most, handrails on both sides running on 300 past its top
and bottom, 1000 between them, landings 1200 clear, no door swinging across the landing at its
foot, and guarding 1100 high where it is level.

A door beyond a wall at a stair's foot or head, such as into a WC behind it, is not taken to
swing across its landing.

### Loft conversions

Tick **Loft Conversion** in a stair's Properties for a stair up to a loft conversion. Where
2000 cannot be had, 1900 headroom over the middle of
the stair and 1800 at its sides are accepted, and its opening is cut for 1900. Only there are
these allowed, with handrails both sides:

- **Alternating Tread** stairs: paddle treads half its width, left and right in turn, a tread
  every half its type's going;
- a fixed **Ladder**: steep, 127 at least to a tread, 90 nosings.

Under the IRC, an alternating tread device or ship's ladder to a loft: 20 in between
handrails, 5 in treads (8½ in with their nosing), 9½ in rises, handrails 30 to 34 in.

### Check a stair against the regulations

Every stair is checked against the project's standard (plan Properties → **Clearance
Standard**). A stair that falls short is drawn red in plan, and its **Regulations** property
says why. The **Stair Schedule** lists every stair's risers, riser height, going, pitch and
verdict.

**Approved Document K** (a private stair):

| | |
|---|---|
| Rise | 220 at most |
| Going | 220 at least |
| Pitch | 42° at most |
| 2R+G | 550 to 700 |
| Handrail | 900 to 1000 high, on both sides when the stair is 1000 wide (a split stair's wide first flight counts) |
| Winders and tapered treads | 50 at the narrow end, the flight's going along the middle |
| Headroom | 2000 |

A curved stair's going is measured along the middle when it is under 1000 wide, and 270 in
from each side when it is wider.

**Spiral stairs** are checked against **BS 5395-2**, which Approved Document K points to (a
house's main stair): 800 wide, a going of 190 along the middle, 120 at least 270 in from the
column and 350 at most 270 in from the outside, and rises of 170 to 220.

**IRC R311.7:**

| | |
|---|---|
| Rise | 196 (7¾ in) at most |
| Tread | 254 (10 in) at least; a curved stair's at the walkline, 305 in from the narrow side |
| Width | 914 (36 in); 800 (31½ in) clear at a handrail on one side; 686 (27 in) between handrails on both; a wall rail standing out 114 (4½ in) at most (R311.7.1) |
| Handrail | 864 to 965 (34 to 38 in) high |
| Winders and tapered treads | 152 (6 in) at the narrow end |
| Headroom | 2032 (6 ft 8 in) |
| Spiral stair | 660 (26 in) wide, treads 171 (6¾ in) deep at the walkline, that walkline 622 (24½ in) at most from the centre, rises of 241 (9½ in) at most, headroom 1982 (6 ft 6 in) |
| Nosings | ¾ to 1¼ in (19 to 32) on closed-riser stairs where treads are under 11 in (279) |

**ADA**, for a stair that is not a home's (its Use Utility or General Access): rises 102 to
178 (4 to 7 in), treads 279 (11 in) at least and none tapering, closed risers, nosings 38
(1½ in) at most (504); handrails both sides running on 305 (12 in) past the top riser and a
tread past the bottom one (505.2, 505.10); 1118 (44 in) wide (IBC 1011.2); and its guarding
42 in (1067) where it is level (IBC 1015.3). Make It Pass works to these.

**Everywhere:**

- A spiral or curved stair that comes round over itself is checked for headroom over its own
  lower treads.
- Open risers: Approved Document K asks that no 100 sphere pass between the treads (a bar
  across each gap halves it) and that they overlap by 16. The IRC asks that no 4 in (102)
  sphere pass through a gap more than 30 in (763) over the floor below, and asks none up a
  spiral (R311.7.5.1).
- Balusters must leave less than 100 between them (the IRC: 4⅜ in, 111, up a stair).
- Handrails must be ones a hand can grip: round 32 to 50 across, or no more than 50 wide and
  39 deep (Approved Document K); round 1¼ to 2 in (32 to 51), or 4 to 6¼ in (102 to 159) round
  its edge and no more than 2¼ in (57) across (the IRC's type I). On a wall, 50 to 75 clear of
  it (the IRC: 1½ in, 38, at least). Under the IRC, its ends returned to the wall or floor, or
  ending on a post.
- Guarding where it is level: 900 high (the IRC: 36 in, 914).
- Landings: the IRC allows 3835 (151 in) at most between floors and landings. Approved
  Document K asks for a change of direction of 30° or more after 36 risers (a landing
  straight on is no turn), lets a door swing across the landing at a stair's foot only if it
  leaves 400 clear across the stair, and wants the landing at its head clear of doors. No door
  may swing over its steps.

The gap under a balustrade's bottom rail that Approved Document K (1.39) and the IRC
(R312.1.3) check is never left: balusters stand on a closed string or on the treads, and
glass runs down past the treads' ends.

### Make a stair pass

Tick **Make It Pass** in a stair's Properties. Within the limits for what it is for, and as
near to what it had as it can, it:

- works out its risers and going afresh for the storey's height;
- puts its handrails on (both sides where wanted), at 900, round, 44 across and 60 off the
  wall, their ends returned;
- raises its guarding;
- bars or closes its open risers;
- sets its nosings;
- widens it where it must be wider;
- swaps winders the IRC cannot pass for a landing;
- cuts its floor for headroom;
- widens a spiral that comes round over itself too low;
- gives a straight run too tall for the IRC a landing halfway.

Whatever its type must change is changed on a copy of the type, given to this stair alone. It
says what it changed, and what it could not (a door over a landing, a floor too low), and it
is one step to undo.

## Seeing a stair

### See a stair

**In plan**, on its own storey: its treads up to the 1200 cut, a break line across there, and
the rest dashed above. The walking line runs from a dot at its foot (**UP**) to an arrow; a
split stair has one up each way. Its handrails are drawn, with the newels at winding corners
or a spiral's column.

**In 3D**: oak treads housed in strings with white risers (or open risers), landings, newels,
white balusters and handrails; or concrete cast down to a soffit, with steel balustrades. A
curved stair's strings and handrails curve with it, and a spiral's treads are fixed round its
column with balusters standing on them.

The **Stairs** checkbox hides them. In a section, its flights, strings and handrails are cut.

### Label a stair

In a stair's Properties:

- **Number the Risers** numbers them in plan from its foot, each just up from its riser to one
  side of the line walked, the last on the floor at its head.
- **Dimension the Flights** dimensions each straight flight along its side (on the outside of
  any turn) as so many treads at its going and how far that comes to: "6 @ 225 = 1350".

The **Tag** tool, clicked on a stair, reads its **Stair Summary**: its type mark, risers and
treads, "ST1: 15 R @ 200, 13 T @ 225", with a leader back to it.

### A stair in IFC

A stair goes out as an **IfcStair** made up of its pieces, as IFC asks:

- an **IfcStairFlight** for each flight (straight, winding, spiral or curved), with
  **Pset_StairFlightCommon**: its risers and treads, riser height, going, nosing, walking line
  offset, the going at its narrow end and, for concrete, its waist;
- an **IfcSlab** (LANDING) for each landing;
- an **IfcMember** (STRINGER) for its strings or spine;
- its **IfcRailings**: **HANDRAIL** on walls, **BALUSTRADE** up its open sides, and
  **GUARDRAIL** round its stairwell.

The IfcStair itself is a straight run, quarter turn, quarter winding, half turn, half winding,
spiral, curved run, or double return for a split stair. It is drawn by the line walked up it,
its **Axis** (a 3D curve rising through each riser), and keeps **Pset_StairCommon** (risers,
treads, riser height, tread length, headroom).

## See also

- [Ramps](/architecture/ramps/)
- [Railings and guarding](/architecture/railings/)
- [Floors and ceilings](/architecture/floors-and-ceilings/)
