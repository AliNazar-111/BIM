---
title: Ramps
description: "Put in a ramp, and let it lay out its own flights, landings, handrails and guarding to the rules."
sidebar:
  order: 10
---

A ramp, like a stair, lays itself out. You say where it starts and which way it runs, and it
works out its own flights and landings from how high it rises and how steep it may be, as
the rules ask. It lays itself out again when its levels move or its gradient changes.

## Putting in a ramp

### Put in a ramp

1. Architecture tab → **Ramp**.
2. Set it up on the option bar (see below).
3. Click where it starts, then which way it runs.

With **Auto**:

- from the edge of a floor, a doorway or a terrace out over open ground, it goes **down**. Its
  head is where you clicked, at that floor's height, and its foot wherever it comes out on the
  ground (or 450 below, with no ground modelled);
- anywhere else it goes **up** from its foot there: from the ground up to this storey's floor,
  or up the **Rise** on the option bar.

Or say **Up from here** or **Down from here**.

### The option bar

| Setting | |
|---|---|
| Type | What it is built of. |
| Shape | **Straight**, **Quarter Turn**, **Half Turn** (a switchback, doubling back on a landing beside itself) or **Custom**. |
| Turn | Which way it turns. |
| **In a dwelling** / **In another building** | Which rules it is laid out to. |
| **Width** | Between its kerbs. |
| **Gradient** | 1 in so many. |
| **Rise** | How far it goes up, where it is not going up to a floor. |

A **Custom** ramp is drawn by clicking along its walking line, a landing at each turn, then
double-clicking. It runs on from the last turn as far as it must. Drawn off a doorway or a
terrace's edge, it is drawn down from its head there, running on to its foot.

### Put in a ramp in 3D

Click a floor, terrace or the ground. With no ground modelled, the ground is taken to be at
the lowest level. Where a floor is level with it there is nothing to ramp to, and the tool
says so rather than making up a rise: model the ground outside lower with a **Toposurface**,
or give a **Rise**.

## How a ramp is laid out

### Flights and landings

No flight goes further than its gradient allows, or rises more than 500 (Approved Document M,
Volume 2 Table 1 and Volume 1 Diagram 2.1):

| Gradient | Longest flight |
|---|---|
| 1:12 | 2 m |
| 1:15 | 5 m |
| 1:20 | 10 m |

Gradients between go pro rata: 1:14 allows 4 m. Under the ADA, no run rises more than 30 in.

Each stretch between turns is split into equal flights, with a level landing between them:
1200 long in a dwelling, 1500 in another building, 60 in under the ADA. In a building other
than a dwelling with three flights or more, each landing between is a **passing place**, 1800
long and 1800 wide. Every landing is at least as long as the ramp is wide (Approved Document
K, Diagram 2.2).

A ramp that turns, in a building other than a dwelling, has passing places for landings, as no
one at one end can see the other. A home's ramp in the US is held to the IRC (R311.8): no limit
to a run, and landings 36 in long at its ends and turns. The type's **Longest Flight** can hold
its flights shorter than the rules would.

Every turn is a square landing at least that big, and a switchback's landing spans both runs
and the **Gap Between Runs**. **Landing at Head** (1200; 60 in) and **Landing at Foot** set its
end landings.

### Which end stays put

A ramp drawn down from a door stays put by its head (**Stays Put By**), so it stays at the
door whatever its gradient. One drawn up stays put by its foot.

## What a ramp is built of

### Ramp types

| Type | |
|---|---|
| **Concrete** | Solid, down below its foot, and filled down to the ground where the ground falls away under it. |
| **Concrete Slab** | A slab its **Thickness** under its surface. |
| **Timber Deck** | A deck its **Thickness** under its surface. |
| **Concrete, Glass Guarding** | Concrete, with glass guarding. |

### Kerbs, handrails and guarding

Each type has:

- a **Kerb** along its sides: 100 high and 100 wide (0 for none);
- handrails at a **Handrail Height** over its surface (straight up from the slope on a
  flight), of a **Handrail Diameter**, on posts, running on level past its foot and head
  (**Handrail Extension at Ends**, 300) and turned down at the ends;
- a **Second Handrail at 600**, if asked;
- **Guarding** (balusters or glass) wherever a side drops too far: more than 600 in a dwelling,
  380 elsewhere, 30 in under the IRC and IBC, to the ground or floor beside it, or below its
  foot where nothing is modelled.

Along a wall beside it there is no kerb, and its handrail is on brackets 50 off the wall
instead of posts. The side is split wherever the wall starts or stops.

Guarding stands 900 along a flight and 1100 round a landing in a building other than a
dwelling (Approved Document K); 36 in round a home and 42 in elsewhere in the US.

A slab or deck ramp ticked **Closed Underneath** has its sides taken down to the ground, so no
one walks in under it.

## Checking a ramp

### Check a ramp against the regulations

Every ramp says what falls short in **Regulations**, and is drawn red in plan when something
does:

- steeper than 1:12;
- narrower than 900 in a dwelling (1200 on a communal approach), 1.5 m between kerbs in another
  building, or 36 in between handrails under the ADA;
- rising more than 2 m in another building (a lift is needed as well), or more than 300 with
  no steps near it (signposted steps are needed as well);
- no level landing at its head and no floor beyond it, or its foot off the ground or floor in
  front of it, or under it, starting underground;
- a door swinging over its head landing;
- less than 2 m of headroom over it under a floor, a beam, a joist or a roof (80 in in the US);
- in a building other than a dwelling, a slab or deck ramp with a space under it lower than
  2 m left open (Approved Document K 2.7);
- under the IRC, steeper than 1:12 up to the door a home is left by, or 1:8 elsewhere
  (R311.8.1), and no handrail on one side of a ramp steeper than 1:12;
- handrails missing where they are asked for: both sides in another building; both past 6 in
  of rise under the ADA; in a dwelling (Approved Document K) none up to 600 of rise, one side
  under 1 m wide, and both over;
- handrails not 900 to 1000 high (34 to 38 in), not running on 300 (12 in), or not 32 to 50
  thick;
- no 100 kerb on its open sides in another building, or no edge protection under the ADA;
- a side that drops too far with no handrails or guarding.

Gentler than 1:20, it is a sloping path, not a ramp, and none of this applies.

A switchback's inner handrail runs on round its landing without a break, as the ADA asks
(505.3), and its landings are level and as wide as its flights.

### Make a ramp pass

Tick **Make It Pass**. It mends what it can, as one step to undo: it is made 1:12, widened, and
given its landings, handrails and guarding, closed underneath, and has its handrails and kerb
made as asked on a copy of its type for it alone. It then says what is left: steps or a lift
beside it, a door swing, headroom.

## Seeing and changing a ramp

### See and change a ramp

**In plan**: its flights and landings, its kerbs and handrails, its guarding, the line walked
up it from a dot at its foot to an arrow at its head, **UP** by its foot and each flight's
gradient. From the floor it comes up to, **DN**.

Select it and its handles show: its anchored end, to move it; one up it, to turn it round that
end; its side, to widen it; a drawn ramp's turns; and, in 3D, arrows to raise its head or foot.

### A ramp and what is round it

- A path that is the approach to a door, too steep on its own, passes when a ramp is built
  over it: the ramp is checked instead.
- A floor's edge where a ramp comes up is not counted as open by **Guard Edges**.
- A railing drawn along a ramp stands on it, rising with it.
- The **Ramp Schedule** lists each ramp's width, gradient, rise, flights, length and
  regulations.

### A ramp in IFC

An **IfcRamp** (straight, two straight runs, quarter turn or half turn) made of
**IfcRampFlights** with their clear width and slope, its landings as **IfcSlab** LANDING, its
kerbs as a member, and its handrails and guarding as **IfcRailings**, with
**Pset_RampCommon**.

## See also

- [Stairs](/architecture/stairs/)
- [Railings and guarding](/architecture/railings/)
- [Site](/site/), for the ground a ramp comes down to
