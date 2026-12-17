---
title: US projects
description: Feet and inches, the US codes a project is checked against, and the US catalogue of doors, windows, fittings, pipes and ducts.
sidebar:
  order: 11
---

A project made from the **House – United States** template works in feet and inches and is
checked against the US codes, where an English project uses millimetres and the Approved
Documents. Choose the template in the first of the
[New Project steps](/getting-started/projects-and-files/#start-a-new-project).

![A US project: walls of 39'-4" and 29'-8", rooms in square feet, and the cursor and the 4 in grid in the status bar.](../../../assets/screens/getting-started/us-project.png)

## Feet and inches

### Work in feet and inches

In a US project:

- lengths are shown to the nearest sixteenth, as a US drawing writes them: 12'-6 1/2",
  6", 1/4";
- areas are in sq ft and volumes in cu ft;
- the status bar gives the cursor's X and Y, and the snap grid (4 in), in feet and inches;
- dimensions use the **Linear – feet and inches** style, with arrows;
- levels read like "GL -0'-6"".

The model itself is kept in millimetres either way. A project keeps its units in its file,
and one saved before projects had units opens in feet and inches if it was made for the US.

### Type lengths in either unit

Every box that takes a length reads what you type in either unit:

| You type | Read as |
| --- | --- |
| `12'-6 1/2"`, `12' 6"`, `12'6"`, `150"`, `12 ft 6 in` | Feet and inches |
| `12` (no unit) | 12 feet in a US project; 12 mm in an English one |
| `3600 mm`, `3.6 m` | Millimetres or metres, in either kind of project |

An English project takes feet and inches too, as long as they have their marks. The options
bar shows and takes feet and inches in a US project.

### Starting sizes

The tools start on round US figures:

| Tool | Starts at |
| --- | --- |
| Wall opening | 3'-0" |
| Stair width | 3'-0" |
| Ramp and path width | 4'-0" |
| Joist spacing | 16" |
| Ground and pad below the floor | 6" |
| Mass height | 30' |
| Duct height | 8'-6" |
| Drain fall | 1/4" a foot |

### Results in US units

The checks say what they find in the same units, for example "Each riser is 7 7/8": the IRC
allows 7¾ in at most". Likewise:

- the cut and fill is banded at 2 in, 1 ft and 3 ft;
- the heat loss is in Btu/h, sq ft and cfm;
- the cost plan is priced by the square foot;
- airflows are in cfm, duct pressures in in. w.c., heat in Btu/h and water temperatures in °F;
- U-values are given as U-factors;
- wind on cladding is in psf, and loads in pounds and lb/ft;
- a fitting's own figures (a fan's rate, a unit's airflow, a tap's flow in gpm, a boiler's
  output) are shown and typed in US units.

### The project's own settings

The plan's Properties ask each project only what its own rules need:

| A US project asks for | An English project asks for |
| --- | --- |
| The frost line depth | The clay's shrinkage |
| The ground snow load | The heating design location |
| The water pressure | The water use the homes are held to |
| The winter design temperature | The homes' space standard |
| The site's altitude, in feet | |

## Checked by the US codes

### Check a US project by its own rules

Where an English project is checked against an Approved Document or a British Standard, a
US project is checked against its own codes:

| What | How it is checked |
| --- | --- |
| Extract from wet rooms | 20 cfm continuous (25 for a kitchen), or 50 cfm (100 for a kitchen) when the fan runs, by IRC Table M1505.4.4. The system runs at the larger of those and the whole-house rate. |
| Flexible duct | No longer than it was sized for. A unit with no pressure given is taken at 0.25 in. w.c., the pressure fans are rated at. |
| Heating equipment | Against the house's heat load, as IRC M1401.3 sizes it by ACCA Manual S. A heat pump that falls short leaves the rest to supplementary heat. |
| Underfloor heating | The floor's surface kept to ASHRAE 55's 84 °F, and each loop to the 300 ft makers allow for ½ in PEX. |
| Heating pipes | Sized as ASHRAE's Fundamentals sizes them: 4 ft/s up to 2 in, and 4 ft of head lost in 100 ft. |
| Ceiling heights | IRC R305.1: 7 ft, or 6 ft 8 in in a bathroom or laundry. Under a sloping ceiling, the required 70 sq ft at 5 ft or more, and half of it at full height. |
| Low-slope roofs | Laid to ¼ in a foot (R905). |
| Guarding | A roof reached only for its upkeep is not guarded (R312.1.1). A curtain wall's open bay is guarded under 36 in. |
| Chimneys | Put up to the 3-2-10 rule. |
| WC rooms | Described, but not checked for where their fixtures are: the IRC does not ask that of a home's fixtures. |

## The US catalogue

### A US project's own catalogue

The Door, Window, Component, Fitting, Pipe and Duct pickers offer each country its own
types where the other country has different ones:

| | A US project | An English project |
| --- | --- | --- |
| Doors | 30, 32 and 36 x 80 in, and a 20-minute garage entry door | Metric doors |
| Windows | A 36 x 60 in double-hung and a 24 x 48 in casement | Metric windows |
| Beds | Twin to California king | Metric beds |
| Baths and showers | A 60 x 30 in bathtub and a 36 in shower | Metric baths |
| Fans | 50 and 80 cfm bath fans and a 150 cfm HRV | Metric fans |
| Electrics | A load center and receptacles | A consumer unit and sockets |
| Water heating | A water heater | |
| Pipes | Type L copper, CTS PEX and Schedule 40 PVC DWV | PVC-U soil and drain pipe |
| Ducts | Round, flexible and rectangular, in whole inches | In millimetres |
| Parking and footings | A 9 x 18 ft parking space, footings in inches | Parking bays and footings in millimetres |

A type you make or bring in yourself is offered in both. A project saved before these types
came gains them when it opens.

## See also

- [Projects and files](/getting-started/projects-and-files/): choosing the template.
- [Regulations and checks](/regulations/): what the checks look at.
