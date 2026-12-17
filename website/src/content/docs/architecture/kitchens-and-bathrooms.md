---
title: Kitchens and bathrooms
description: "Fit out kitchens, showers and bathrooms, with their planning checks."
sidebar:
  order: 14
---

Kitchen units, appliances and sanitaryware are [components](/architecture/components/),
placed with the **Component** tool. Put down along a wall, kitchen pieces back onto it and
close up into one run, and wall units hang at the right height over the worktop. With
**Clearances** on, anything placed where the kitchen or bathroom rules don't want it is drawn
red.

![A kitchen in 3D: base units, a sink and a hob in one run along the wall, with wall units and a cooker hood over them.](../../../assets/screens/architecture/kitchen.png)

## Kitchens

### Fit out a kitchen

Choose the **Component** tool and pick from the list:

| Appliance | |
|---|---|
| **Fridge Freezer - 600** | 600 x 650 x 1850, the fridge over the freezer. |
| **Fridge Freezer - American 910** | Side by side, with water and ice in the freezer door. |
| **Fridge - Under Counter 600** | Under the worktop. |
| **Oven and Hob - 600** | A built-in oven under a four-burner hob. |
| **Range Cooker - 1000** | Two ovens, six burners. |
| **Dishwasher - 600**, **Dishwasher - Slimline 450** | Under the worktop. |
| **Washing Machine - 600** | Under the worktop. |
| **Tumble Dryer - 600** | Under the worktop. |
| **Sink Unit - 1000** | A bowl and drainer set into the worktop, its tap behind. |
| **Sink Unit - 600** | A bowl. |

They are the sizes UK appliances come in: 600 wide to take a unit's place, and the dishwasher,
washing machine and under-counter fridge 850 or less, to go under the 900 worktop. Put them down
along a wall with the base units and they back onto it and close up into one run.

The shape follows the size:

- a cooker 900 or wider gets two ovens and three burners across;
- a fridge over 800 wide has its doors side by side, and one a metre high or less goes under the
  worktop;
- a sink unit 800 or wider gets a drainer, and one 1100 or wider a bowl and a half.

The units and sink units have doors, one to every 600. The worktop over an appliance is the
type's **Material**; the appliance itself is white enamel, black glass and stainless steel.

In plan, the hob shows its burners and the sink its bowl, drainer ribs and tap; the rest are
lettered **FF**, **F**, **DW**, **WM**, **TD** and **OV**. A section through the sink cuts its
bowl.

### Wall units, tall units, a hood and an island

| Piece | |
|---|---|
| **Wall Unit - 600** and **- 1000** | 720 high and 350 deep, with doors (one to every 600) and their handles along the bottom. Clicked on the wall over the worktop, they close up to each other and hang 500 over it, as they do over a sink, cooker or dishwasher. In plan they are dashed, overhead. |
| **Tall Unit - Larder 600** | A tall door under a short one. |
| **Tall Unit - Oven Housing 600** | A drawer, the oven at eye level (its underside at 850), a microwave over it, and a door to the top. |
| **Cooker Hood - Chimney 600** and **- 1000** | A stainless canopy and its chimney. Clicked on the wall over a cooker, it hangs 700 over the hob: the middle of the 650 to 750 Approved Document F asks for (28 in in the US). |
| **Island - 2400 x 1000** | Stands where it is put. |

The tall units are 2120 high, so their tops line up with the wall units', and are drawn in plan
crossed corner to corner.

A project whose wall unit was drawn as open shelves has it given its doors. The hood and the
dryer go to IFC as `IfcElectricAppliance` (user-defined; tumble dryer).

### US kitchens

A 600 unit is 23 5/8 in, so a US project has stock **Base Cabinet - 24 in**, **Base Cabinet -
36 in** and **Sink Base - 36 in**, 24 in deep, with the counter 36 in up.

### Kitchen planning checks

With **Clearances** on, a kitchen piece set where the kitchen's rules don't want it is drawn red
and counted with the clearances.

**A hob** is called out:

- under a window that opens (the NKBA's Kitchen Planning Guideline 20; a fixed light is fine);
- without worktop beside it: 300 each side in the UK, or 12 in (305) one side and 15 in (381)
  the other in the US (Guideline 17). A tall fridge or larder beside it does not give that;
- with anything that can burn hung over it lower than 650 (hob makers' instructions), or in the
  US 30 in (762), or 24 in (610) with a hood (IRC M1901.1);
- with its hood lower than 650 or higher than 750 over it (Approved Document F 1.21; 24 to 30 in
  in the US), or narrower than it (Diagram 1.1).

**In the US**, besides: 24 in (610) of worktop on one side of a sink and 18 in (457) on the other
(Guideline 11), 15 in (381) beside a fridge (Guideline 16), and the dishwasher within 36 in
(914) of the sink (Guideline 13).

### Is the kitchen well laid out

A room with a sink or a hob in it shows **Kitchen** in Properties:

- its **work triangle** between sink, hob and fridge, measured from their fronts, "5.6 m (sink to
  hob 1.4, hob to fridge 2.8, fridge to sink 1.4)", against Guideline 3's 1.2 to 2.7 m a leg and
  7.9 m in all;
- under M4(3), its worktop's length (units, sink and appliances) against Approved Document M's
  Table 3.3 for the dwelling's bedspaces, counted from its beds: 4.33 m for two, 4.73 for three
  or four, 5.63 for five, 6.73 for six to eight;
- with no hood over the hob, the extract asked instead: 60 l/s, not 30 (Approved Document F
  Table 1.1), or 100 cfm (IRC M1505.4.4).

## Bathrooms

### Put in a shower

Choose the **Component** tool and pick:

| Shower | |
|---|---|
| **Shower Tray - 900 x 900** | A 45 low tray on its own, for a wet room or your own screen. |
| **Shower Enclosure - Corner 900 x 900** | Glass across the front and down one side. |
| **Shower Enclosure - Alcove 1200 x 800** | A sliding door across the front, one pane behind the other. |
| **Walk-in Shower - 1400 x 900** | A 700 fixed panel from the wall, the rest open to step in, with a stay back to the wall. |
| **Shower - Level Access 1200 x 1200** | A wet-room former flush with the floor, the size Approved Document M asks of a wheelchair user's bathroom. It is rolled over, so it is never in a clear space's way. |

The glass is 8 mm and 1900 high on the tray, seen through in 3D, and cut as glass in a section.
Put down in a corner, a corner or walk-in shower turns so its glass or its way in is on the room
side, whichever corner it is. The type's **Enclosure** setting changes one kind into another. In
plan the tray is crossed corner to corner, with its waste and its glass.

### Basins, WCs and baths

| Fitting | |
|---|---|
| **Basin - Pedestal** | Its rim at 850. |
| **Basin - Wall Hung** | Its rim at 850, on its bottle trap, with no pedestal under it. (It was placed with its rim at 1100 before.) |
| **Basin - Hand Rinse 400** | For a cloakroom, also at 850. |
| **WC - Close Coupled** | Its seat at 420. |
| **WC - Wall Hung** | Its cistern in the wall behind a flush plate, the pan clear of the floor, its seat at 420. |
| **Bath - 1700 x 700**, **Bath - 1800 x 800** | Baths. |

### Bathroom checks

With **Clearances** on, a socket, switch, light or fitting where the rules don't want it is drawn
red and counted with the clearances.

**In the UK** (BS 7671 section 701):

- a socket within 2.5 m of the edge of a bath or shower in the same room (701.512.3; only a
  shaver supply unit may be nearer);
- a switch within 600 of one, in its zone 2, where a pull cord should be.

**In the US** (the NEC and the IRC):

- a receptacle within 3 ft (914) of a tub or shower (406.9(C));
- a basin with no receptacle within 3 ft of it (210.52(D));
- a pendant within 3 ft of a tub and 8 ft over it (410.10(D));
- a shower under 30 in (762) across, or under 900 sq in (IRC P2708.1).

A socket on the far side of the bathroom's wall is not in the bathroom.

### What a bathroom must have

A room with a WC, a bath or a shower in it shows **WC or Bathroom** in Properties, such as
"Bathroom: bath, basin and WC", and what Approved Document G asks of it:

- a basin with every WC, in its room or in the room next to it that is its only way in and not a
  kitchen (G4, 4.10), such as "WC: WC, its basin in 2 Lobby";
- no WC in a room where food is prepared; there must be a door between them (G4(3), 4.11).

The clear space round each fitting is checked too: see [Check the clear space fittings
need](/architecture/components/#check-the-clear-space-fittings-need).

## See also

- [Components](/architecture/components/)
- [Water](/services/water/) and [Drainage](/services/drainage/), for the pipes to and from these fittings
