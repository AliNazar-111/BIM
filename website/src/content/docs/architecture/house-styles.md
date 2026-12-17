---
title: House styles
description: "Bay windows, thatch, shutters, half-timbering, split levels, and US house types and finishes."
sidebar:
  order: 16
---

The template carries what particular kinds of house need: a bay window built in one click,
thatch, shutters and half-timbering for English houses, and the walls, floors, finishes and
code checks for American ranch houses, colonials, farmhouses, townhouses and apartment
buildings.

## English houses

### Bay windows

The Window tool's option bar has **Bay**, which sets:

- its kind: **None**, **Canted** or **Box**;
- its width at the wall's face, and how far it stands out;
- how many storeys it rises;
- its roof: **Hipped**, **Flat**, or **None**, for a bay carried on up under a gable.

Clicking an outside wall then builds the whole bay at once, as on a Victorian or Edwardian
terrace. On each storey:

- the wall across the bay is taken out;
- three walls of the wall's own type go round it (a canted bay's sides splayed at 45°);
- a window goes in each face, made to the face's width where the chosen one is too wide (a
  window type of its own, "Casement - 870 x 1200 (Bay)");
- the storey's floor is carried out into it;
- and the roof goes over its top storey.

Rooms take the bay in. Every part is an ordinary wall, window, floor or roof afterwards, and one
Undo takes it all away. A choice typed in Properties is taken whatever its capitals.

### A thatched roof

**Roof - Water Reed Thatch 300mm on Insulated Rafters**, in the library: water reed 300 thick
(0.09 W/mK, the East Anglian Master Thatchers' Association's figure; 40 kg/m² wet) on insulated
rafters, U 0.13. It is drawn as thatch in the Realistic style and in renderings, its stems down
the slope in courses up it. A material named for thatch takes the **Thatch** pattern, with its
stem width and course set in the Materials window.

Its covering is EROOF(t4) unless shown better (Approved Document B 12.9). With the site's
property line drawn, it is checked:

- not within 6 m of the boundary;
- from 6 m to 12 m, only in parts of 3 m² (in effect, 12 m clear);
- not on a terrace of three or more, or a building over 1500 m³.

A solid fuel chimney through it stands 1.8 m above it, and 600 above the ridge within 2.3 m of it
(Approved Document J Diagram 18). Its stack must then be wide enough for Approved Document A's
4.5 times its least width, or tied back.

### Shutters

A window type's Edit Type has **Shutters** (None, Louvred, Panelled or Board) and their **Shutter
Finish**, its colour read from the words: "Painted Green", "Painted Black", "Natural Oak". A
shutter goes either side of every window of that type, on the wall's outside face, each half the
window's width, from sill to head, in 3D, in renderings and in elevations.

### Half-timbering and curved clay tiles

- **Half-timbering** is a pattern of its own: posts, plates, a middle rail and braces in black
  oak over white render, a storey high so its rails meet the floors. A **Half-Timbered** wall
  type uses it, for a mock Tudor upper storey.
- **Curved clay tiles** (Spanish, mission or barrel), pans and covers in rows down the slope, are
  another pattern, with a roof type of them.

### Split levels

A side split, back split or tri-level: levels half a storey apart, joined by short flights,
built end to end.

- A wall on a lower level that stands up through the levels over it, as the wall between a
  split's halves does, bounds their rooms too, and is cut on their plans.
- A flight passing through an opening cut in a wall, or a doorway, is not said to run through
  the wall.
- The ground's fall from the walls is read clear of the building: its corners, and the ground
  dug out over a lower level.

In the US:

- a stair type of 7 3/4 in risers and 10 in treads is the Stair tool's first choice;
- a smoke alarm on an upper split level does for the level half a storey below it, with no door
  between (IRC R314.3);
- a level below the grade plane, with the floor over it 6 ft or less above it, is a basement, and
  one with a habitable room needs an emergency escape and rescue opening. An egress casement is in
  the library (R202, R310.1);
- a hall, stair or utility room is asked for no window light or air (R303.1).

## US houses

### A US ranch house

One storey, with its garage attached.

- The wall to the garage has 1/2 in gypsum board on the garage side at least. A floor with
  habitable rooms on it over a garage has 5/8 in Type X gypsum board under it: in its own layers
  under its structure, or a ceiling of it in the garage (IRC Table R302.6). Neither parts dwelling
  units, though its type is the 1-hour one a duplex takes.
- A hallway is 3 ft clear at its narrowest, with what stands in it taken off (R311.6).
- A window by a tub or shower is a hazard only in the tub's own room (R308.4.5).
- The rooms' lights and receptacles go by the NEC: 210.70(A)(1) and (A)(2), 210.52(A), (G)(1)
  and (H).
- A **closet**, **pantry**, **larder**, **foyer**, **entry** or **mechanical** room is not
  habitable, and a **laundry** is a utility room, by its name.

### A US colonial

Two storeys, a centre hall, a front porch, and a garage with a bonus room over it.

- **A porch's or carport's roof on a beam over posts.** Where no wall runs under an eave, a beam
  along it carries the slope's weight, snow and live load to its posts, and the posts down to
  their pads. Set 6x6 posts inside Tuscan columns with a glulam beam over them, and the **Pad
  Footing** tool fits a pad under each.
- **A bonus room over the garage** asks for 5/8 in Type X under it (Table R302.6). The **Floor -
  2x10 Joists, 5/8 in Type X Ceiling, 1 hr** gives it, and parts no units.
- **A Hall Bath** is a bathroom, not a hall. Rooms are read as kitchens, bathrooms, WCs and
  utility rooms by their fittings and their names before **hall** is read: for lights and
  receptacles, hallway width, smoke alarms outside the bedrooms, escape, fire separation,
  cavities, rooflights and security.
- Gable walls rise to the roof once **Attach Top** is used on them.

### A US modern farmhouse

Board and batten under a standing-seam roof, the primary suite downstairs, a great room with an
island, a mudroom with the laundry, an open loft upstairs, and a porch across the front.

**Roof - Standing Seam Steel on Plywood, 2x8 Rafters**, in the US library, is prepainted steel
panels drawn with their seams. A roof's covering is pitched as the IRC asks of metal, the
covering known by its outer layer's name:

| Covering | Least pitch |
|---|---|
| Standing-seam panels | 1/4 in 12 |
| Lapped panels | 3 in 12; 1/2 in 12 where the material's name says lap sealant (R905.10.2) |
| Metal shingles | 3 in 12 (R905.4.2) |

Metal shingles on a noncombustible deck are Class A (R902.1 exception 2).

A closet, store or cupboard is asked for no window. A **Loft** in a US home is lived in, with its
light, air and receptacles asked for, where in England a loft is the roof space.

### Board and batten, shingles and stucco

Three more wall finishes, drawn as they are laid in the Realistic style and in renderings:

- **board and batten**: boards stood upright, with a batten standing proud over each joint and
  shading the board beside it;
- **shingles**: courses of shingles of their own widths, each course's butts standing proud and
  shading the course below; cedar on a wall and asphalt on a roof;
- **stucco**: coarser than render.

The Materials window offers them as patterns, with their batten spacing, shingle width and
exposure. The US library has 2x6 wood frame walls finished each way.

On a US home with its ground modelled:

- wood siding is kept 6 in clear of the ground and 2 in clear of paving, unless it is cedar,
  redwood or treated (IRC R317.1);
- stucco's weep screed is 4 in over the earth (R703.7.2.1);
- wood shingles go over 1/2 in wood sheathing (R703.6.1).

### Townhouses and duplexes

In a US project, a **Townhouse** or **Duplex** Building Type, or rooms named into two or three
dwellings, or party walls, bring in the IRC's walls and floors between dwelling units.

**A townhouse:**

- its common wall rated 2 hours, or 1 with sprinklers, or two 1-hour walls side by side as a
  double wall (R302.2.1, R302.2.2);
- nothing but sprinkler pipe running in a common wall's cavity;
- the wall running from the foundation up to the roof sheathing (R302.2.3);
- a parapet 30 in over the roof, or a Class C roof on a fire-retardant or noncombustible deck 4 ft
  either side, with no roof window, chimney or pipe within 4 ft (R302.2.4);
- a parapet rated as the wall, and faced noncombustible (R302.2.5);
- a double wall's units not tied by one floor running across (R302.2.6).

**A duplex:** its walls and floors between units 1 hour, or 1/2 with sprinklers, the walls under a
rated floor rated as long (R302.3, R302.3.1). A wall may stop at a 5/8 in Type X ceiling under an
attic with a draft stop.

A **detached** or **single-family** house is one dwelling whatever its walls. A 1-hour wall or
floor between a house and its garage parts no units, whatever the Building Type: it is the wall a
builder often takes for the gypsum R302.6 asks there.

Pipes through any of them are firestopped (R302.4). Fire ratings may be written in hours: "1 hr",
"2-hour", "1/2 hour". The US library has a 2-hour area separation wall, a 1-hour stud wall and
floor with Type X gypsum, and asphalt shingle roofs on plywood or fire-retardant plywood. A
material's roof covering may be given a US class, "Class A".

### Apartment buildings

A US project whose Building Type is **Apartments** (or condos, a triplex, a fourplex, a
multifamily building) is Group R-2 under the IBC. Its dwelling units are the rooms named into
them, and its common parts the rest.

**Fire and sound separation:**

- walls between units are fire partitions of 1 hour, and floors between them horizontal
  assemblies of 1 hour (1/2 hour in Type IIB, IIIB or VB, sprinklered) (420, 708.3, 711.2.4.3),
  up to the deck above (708.4);
- corridor walls are 1/2 hour, sprinklered (Table 1020.2);
- exit stair enclosures are 1 hour, or 2 for four stories or more (1023.2);
- all of them STC 50 (1206.2).

**Life safety:**

- sprinklers throughout (903.2.8);
- a fire alarm where a unit is three stories up or there are more than 16 units (907.2.9.1);
- two exits from each story, one only as Table 1006.3.4(1) allows;
- corridors and common stairs 44 in wide, or 36 in for fewer than 50 people (1020.3, 1011.2);
- common stairs with 7 in risers and 11 in treads and handrails both sides (1011.5.2, 1011.11);
- guards 42 in in the common parts (1015.3);
- smoke alarms within each unit (907.2.11.2);
- escape windows only on a story with one exit (1031.2).

**Each story is walked:**

| | Sprinklered | Not sprinklered |
|---|---|---|
| Exit access travel (1017.2) | 250 ft | 200 ft |
| On a story of one exit | 125 ft | 125 ft |
| Common path before two ways open (1006.2.1) | 125 ft | 125 ft |
| Dead-end corridors (1020.5) | 50 ft | 20 ft |
| Two exits apart (1007.1.1) | a third of the diagonal | half the diagonal |

A room's **Means of Escape** row gives its story's exits and occupants, and how far its farthest
point is walked.

The US library has a 1-hour demising wall of STC 51, and a concrete pan stair of 7 in risers and
11 in treads.

## See also

- [US projects](/getting-started/us-projects/)
- [Regulations and checks](/regulations/)
- [Roofs](/architecture/roofs/) and [Eaves, gutters and chimneys](/architecture/eaves-gutters-chimneys/)
