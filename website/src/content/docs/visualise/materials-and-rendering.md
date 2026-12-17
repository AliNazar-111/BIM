---
title: "Materials and rendering"
description: "Materials, painted faces, rendering, walkthroughs, and the model in Blender, Twinmotion, Lumion or Unreal."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Materials, painted faces, rendering, walkthroughs, and the model in Blender, Twinmotion, Lumion or Unreal. 8 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## See the model in its materials

The 3D view's Visual Style **Realistic**: lit as Shaded, each face in its material's pattern at its true size – brick and block in stretcher bond, coursed stone, boards with their grain and staggered ends, tiles and paving on their grid, slates and plain or interlocking tiles in courses up the roof, standing seams, render, concrete, metal, grass, gravel and planting – laid level along a wall, along the eaves and up a roof's slope, and along the plan on a floor, so neighbouring faces meet in step.

Each brick, board and slate a shade of its own. The patterns are drawn by the program, not loaded from pictures. A 3D view on a sheet in Realistic is drawn shaded.

## Edit materials and their faces

Manage → **Materials**: every material of the project, searchable, each with a swatch of its face. A material's name, its colour in elevation and 3D and where it is cut, and its face: the **Pattern** it is laid in, its unit (a brick's length and height, a board's length and width, a slate's width and gauge up the slope, standing seams' centres), its joint's width and colour (mortar, grout, or the shadow between boards and slates), and its **Reflectance** – each shown as a 1.2 m square at its true size and each change one step to undo.

Picking another pattern starts it at that pattern's usual unit. **New** starts a material laid as its name says; **Duplicate** copies one under a name of its own. A project made before patterns has each material's guessed from its name – Brick, Common as brick, Roof Slate as slates, Timber as boards, Paint as a plain finish – and the ground's regions by what they are.

## Render the 3D view

View → **Render**: a picture of the 3D view as it looks – its camera, perspective or orthographic, its filters, hidden storeys and section box – path traced. The sun is placed by the Astronomical Almanac's formulas for the site's latitude and longitude, the date and the time on its clocks (British Summer Time or US daylight time as the country has them, or as set), and the project's **True North**; low in the sky it is weaker and redder through the air it crosses (Kasten and Young's air mass).

Shadows are cast; the blue sky, brightest round the sun, and the ground light what the sun does not reach, bouncing up to three times off everything else; or an overcast sky (CIE) lights it without the sun. Glass is seen through and reflects, more at a glancing angle; polished metal reflects, rough slate and tiles a little and blurred; each face is in its material's pattern, its joints and slate tails sunk and standing proud in the light.

The ground is grass out to the horizon where the model has none of its own. Its size up to 3840 x 2160, its quality from Draft (4 paths a pixel) to Best (384), and its exposure are set in the window, with the place, date and time, as one step to undo, kept with the project; England starts at London, a US project at its latitude in the middle of the country, on 21 June at 10:30.

It renders on every core, a rough picture at once and smoother each pass, and can be stopped; **Save PNG** or **Copy** it. At dusk and after – or when **Lights** is set to On – the model's light fittings come on, each giving its lumens: a ceiling light downward and a wall light all round, the fitting itself glowing; the sky falls a tenth for every 2.4° the sun is below the horizon, and the picture is brightened up to ten stops as the eye adapts, so a lit room reads as it does at night; **Off** keeps them off.

A rendering goes on a sheet with **Place on Sheet**. Not yet: lamps' own photometry from IES files, coloured or dimmed light, and the sun's own disc in the sky.

## Take the model into Blender, Twinmotion, Lumion or Unreal

File → **Export 3D Model (glTF, FBX)...**. Choose the file type: **.glb** (glTF, one file with everything in it – Blender, Unreal, Twinmotion, three.js and web viewers read it), **.gltf** (the same, with its triangles and pictures in a **.bin** of the same name beside it), or **.fbx** (binary FBX 7.4 – 3ds Max, Maya, Blender, Unity, Unreal, Twinmotion, Lumion).

What goes out is what the 3D view shows – its filters and phases, the storeys and kinds of element hidden in it, its section box – or the whole model when the 3D view is not open. Each storey is a node and each element a node in it, named for its category, type and mark ("Walls – Cavity Wall (W2)"), carrying its id, category, type, mark and storey (glTF as extras, FBX as its own properties).

Each material goes out in its colour, see-through where the model is (glass, a faded phase), and where it has a pattern – brick, slates, boards, block – the pattern's picture goes in the file and is laid on each face at its true size, as the realistic view lays it. glTF is in metres and FBX in centimetres, both with Y up and the model's north away from you.

## Walk through the model

**Walk** on the 3D view's bar. From a camera, you stand where it stands; otherwise a few paces back from what is in the middle of the view. W, A, S, D or the arrows walk and step aside, the left and right arrows turn, Shift hurries, a drag looks round and up and down, the wheel takes a stride; Esc stops. The eye stays 1750 above whatever is underfoot – floors, stair treads, ramps, the ground, a roof terrace – climbing a step or a stair as it comes and dropping off an edge; walls, glass, railings and beams stop you, doors do not. Where you walked to is kept in the view.

## Make a walkthrough

View tab → **Walkthrough**: click along the way the camera is to go and double-click where it ends. It is listed under **Walkthroughs** and opened on its first frame: **Play** plays it (300 frames at 15 a second – 20 seconds – to start with, at an even speed), **|&lt;** goes to the first frame, **&lt;** and **&gt;** step from key frame to key frame – the points clicked – and Esc stops it.

The camera looks a few paces ahead along the path, at the **Eye Elevation** above the storey. **Export Video** saves it as a video – a Motion-JPEG AVI, which Windows' own player and VLC play – every frame of it at its frame rate, the size the 3D view is; the window goes on answering as it is written, the frame it is on shown below.

Properties: **Total Frames**, **Frames per Second**, **Eye Elevation**, **Path Length**, **Duration**. Its path is drawn dashed on its storey's plan; select it there to move, turn, mirror or delete it.

## Paint a wall's face

Select a wall → **Paint** on its Modify tab, or Modify → **Paint**, pick the **Material** on the options bar (paints, masonry paint and tiles are in the template, or any material), and click the face: in plan on the side to paint, at the plan's cut height; or anywhere on it in an elevation or the 3D view. It paints the part split off there, or the whole face.

The wall's type is unchanged and the paint has no thickness. **Remove Paint** takes it off. Painted areas are listed in the material takeoff as Paint, by area, with any door or window and anything painted over them left out.

## Split part of a face off to paint it

Select a wall → **Split Face** on its Modify tab, or Modify → **Split Face**, then in an elevation or the 3D view click two opposite corners on a wall's face: that rectangle is split off it, drawn as you move, and can be painted on its own – a tiled band, a feature panel. Take a corner to the face's edge (within 50 mm) and that side runs to the edge, so a band clicked from end to end follows the face whatever its corners do.

Later parts lie over earlier ones; doors and windows cut through them. Paint and split parts are saved, copied, mirrored, rotated and scaled with the wall, and divided when it is split.
