---
title: Render
order: 72
summary: Render the 3D view as a photograph, light traced as it bounces, and save it as an image of any size.
---

# Render

The 3D view can be **rendered**: the light is traced as it really travels, from the sun, the sky and every lamp, bouncing off walls, floors and ceilings and through glass, until the picture looks like a photograph. Lapin renders exactly what the view shows (the same elements, materials and textures, the same cut by a section or the section box, the same storeys and hidden elements), with the view's own sky and sun on the project's day and hour, and with its exposure and white balance.

The live view comes close with its glow and bounced light (see [Lights and the night](views.md#lights-and-the-night)); a render is still the exact picture: every light with its shadow, every bounce, mirrors and glass.

Rendering needs the **Medium** or **Realistic** view (View → **Display quality**, see [Realistic, with the sun](views.md#realistic-with-the-sun)).

## The Render tab

The **Render** tab gathers what a picture needs, as shortcuts: nothing moved from where it was. **Camera** and **Save 3D view**; **Sun and shadows** (the day, the hour and the sky) and the light button (point, spot and area lights, see [Lights placed for rendering](views.md#lights-placed-for-rendering)) under *Lighting*; **Materials**; **Render**, **Render settings**, **Panorama and video**, **Render queue** and **Display quality**; and, in the desktop app, **Send to renderer** and **Send to Blender** (see [Send to a renderer](send-to-renderer.md)).

![The Render tab](shots/render-tab.webp)

## Cameras

A camera is placed in a plan, as in Revit or Archicad: Render → **Camera** (or View → **Camera**, shortcut CM), click where it stands, then where it looks. Lapin makes a saved 3D view named *Camera 1*, *Camera 2*…, looking level from 1.60 m above the level at the point you clicked, and opens it.

![The camera's own 3D view](shots/camera-view.webp)

In the plans of its level the camera is drawn as a small body at the eye, its view cone as wide as its field of view, and a circle at its target. It is drawn on the screen only: sheets and PDFs never print it, and Visibility/Graphics hides it with its **Cameras** annotation category. Select it to drag its eye (it keeps looking at its target), its target (it stays where it stands) or the whole camera; Move, Rotate and Copy work on it too. Each change is one undo step.

![A camera in plan, selected: its eye, its target and the grip that moves both](shots/camera-plan.webp)

The camera and its 3D view are one: the plan's symbol is drawn from the view's camera. Move the camera in plan and its 3D view follows; change the view's camera in Properties, or keep the camera as it is now from the project browser, and the plan's symbol moves. Deleting the 3D view deletes the camera. Cameras are views, not building elements: they are not written to IFC (the 3D exports carry the saved views' cameras).

## A 3D view's camera

Properties → **Camera** shows the camera of the 3D view in front, or of a saved 3D view selected in the project browser:

- **Projection type**: perspective, two-point perspective (verticals stay vertical) or orthographic.
- **Field of view (°)**: the vertical angle the camera takes in; smaller is a longer lens. Lapin's 3D view has 45°.
- For a saved 3D view, **Eye X / Y**, **Eye height**, **Target X / Y** and **Target height**: for a camera placed on a level, the heights are above that level.
- **Shown in plan**: draws a saved 3D view in the plans of the active level as a camera, or takes it out of them.

The project's own 3D view keeps its projection and field of view in the project; where it looks from stays the session's.

![The Camera section of Properties](shots/camera-properties.webp)

## Rendering the view

Press **Render** in the lower right corner of the 3D view (or View → **Render**). The picture starts grainy and clears sample by sample while the camera rests; turn, zoom or move and it starts again, the live view showing while the camera moves. The chip at the bottom says how far it has got (*128 samples · 0:42*); it stops when the picture is done (by default after 256 samples). **×** brings back the live view.

![A brick house at noon, rendered: the sky's light, the sun's soft shadows, the brick's relief](shots/render-exterior.webp)

What a rendered picture has that the live view has not:

- **Light that bounces.** A room lit by its lamps has its ceiling lit by the light thrown back from the floor and the walls; a corner is darker because less light reaches it, not because of a stand-in shade.
- **Every light.** The live view draws only the nearest lights, a few with shadows; a render takes them all, each with its own soft shadow (a bulb is a few centimetres across, a panel its own size), and a maker's IES distribution shapes its light.
- **The sun's soft shadows and the sky's light** from all of the sky at once.
- **Glass** that bends and reflects the light, and materials as rough or glossy as their maps say (see [Texture sets](materials.md#texture-sets)).

## Render settings

The chip's **Settings…** (or View → **Render settings**) opens the Render dialog:

![The Render dialog](shots/render-dialog.webp)

- **Size**: the window's, **1080p** (1920 wide), **4K** (3840 wide) **8K** (7680 wide), **16K** (15360 wide) or your own, up to 16384 pixels a side; the sizes keep the view's proportion. The saved image is rendered at that size, whatever the window's.
- **Done after**: so many **samples** (64 to 4096: more is cleaner and slower) or so many seconds.
- **Denoise** clears the last grain. In the view Lapin's own denoiser does it, guided by the picture's colours, normals and depth so edges, joints and textures stay sharp. A saved image on the desktop app is denoised by Intel Open Image Denoise, which comes with Lapin; in the browser, by Lapin's own.
- **Depth of field**: the near and the far go soft, as through a camera's lens. **Pick in the view** and click what should be sharp; the **aperture** sets how soft the rest goes (f/1.4 a lot, f/16 hardly).
- **Exposure** and **White balance**: the view's (View → **Display quality**), or the image's own.

- **File**: **PNG, 8 bit**, **PNG, 16 bit** (finer gradients, for grading afterwards) or **JPEG** (smaller).

**Save image…** renders the image at its size and saves it. While it renders, the view shows it coming and the dialog says how far it is (**Stop** gives it up).

The size, the file, the depth of field, the exposure and the white balance are the view's **render preset**: they are saved with the 3D view in front, in the project, so each saved 3D view keeps its own picture and a colleague who opens the project renders it the same. **Done after** and **Denoise** depend on the graphics card, so they stay on this computer for every view. A view of a project saved by an older build, which keeps no preset, shows what this computer had set, and keeps it at the first change.

## Still images

**Any size.** A picture larger than the graphics card can hold (8K, 16K, a print at 300 dpi) is rendered in pieces: the camera looks at one part of the picture at a time, each piece gets its own samples and its own denoising, and the pieces are joined. Each piece is rendered a little larger than the part kept, so the denoiser has real neighbours at its edges and no seam shows; only the tracer's grain differs from one piece to the next, and that is the grain of the whole picture. The progress counts the pieces, and a time limit is shared between them. A JPEG is as large as the browser's canvas allows; where it is too large, save a PNG.

**What is in the file.** Every picture carries what it is: the project, the view, the date and time, the sun (its day and hour, azimuth and altitude) and the size and samples. A PNG keeps them as text chunks, a JPEG as a comment; any image program that shows a file's text shows them.

**The render queue.** View → **Render queue** (or **Render queue…** in the Render dialog) lists the project's 3D views. Tick the ones to render and give each its own **size** (1080p, 4K, 8K or your own), **quality** (draft 64 samples, normal 256, high 1024) and **file**. **Render** puts each view in front, one after another, and saves its picture, named after the project, the view and the size, in the folder you choose (the browser downloads them). The time shown beside each view is estimated from the last picture this computer rendered; before the first one, from a recent laptop's speed.

![The Render queue](shots/render-queue.webp)

A view that fails (the graphics card ran out of memory, say) is marked **Failed** with the reason, and the queue goes on with the next; run it again and it takes up where it was: the pictures done are not rendered again, the one that failed is tried again. **Stop** gives up the picture in progress and leaves the rest waiting. The queue works while the app is open and its window is in view (a window that is minimized or hidden may be paused by the system).

The queue's list (the views ticked, their sizes, qualities and files) is kept on this computer.

## Panoramas

View → **Panorama and video**, the **Panorama** tab. Lapin renders the 3D view six times from where the 3D camera stands (the four sides, the top and the bottom, each 90°) and joins them into one 360° picture, 4096 × 2048 or 8192 × 4096, with the middle of the picture on the way the camera looks. The file (a JPEG or a PNG) carries the photo-sphere metadata (GPano) that viewers such as Facebook, Google Photos, Windows and VR headsets need to show it as a sphere you look around in.

**Made by** chooses how each face is rendered: **Path tracing** (the same renderer as the Render view, with the samples you pick and the denoise of the Render settings; the faces are rendered in pieces like a large still, so 8K is possible) or **The live view** (the view as the window draws it, much faster; its faces are as large as the window).

## Video

The **Video** tab renders one picture a frame and writes them as an **MP4 (H.264)**, encoded by the browser's own encoder, or, where the browser has none, as numbered PNG pictures (the dialog says so). What moves is chosen under **Moves**:

- **Camera path.** Put the 3D view where the video begins and press **Add a key from the view**; move the view, add the next key, and so on. Each key has its time in seconds. The camera flies a smooth path (a Catmull-Rom curve) through the keys, passing through each at its time, and its field of view follows too. The camera icon beside a key takes the view to it. The keys are kept on this computer for each 3D view.
- **Sun time-lapse.** The camera stays where it is and the sun runs from one day and hour to another (the same day from morning to evening, or the days of a season at the same hour), over the seconds you give.

Choose the size (720p, 1080p, 4K), the frames a second and, for path tracing, the samples a frame; the dialog shows the number of frames and a rough time. **Stop** gives up the video and writes nothing. Every panorama and video made, or failed, is listed in the [Render queue](#still-images).

The pictures are of what the 3D view shows (its layers, phases and section box), and the model is only read: nothing in the project changes.

![The Panorama and video dialog](shots/render-movie.webp)

## Trees and plants

In the realistic view the plants are drawn detailed (see [Trees and shrubs](site.md#detailed-in-the-realistic-view)), and a render takes them as they are: the leaves and needles are cut out of their pictures, so the sun comes through a crown in patches and its shadow is dappled. A garden of a few hundred plants adds about a million triangles to the render and a few seconds before its first sample.

![The garden rendered](shots/render-vegetation-traced.webp)

## By night

Set an hour after sunset in View → **Sun and shadows**: the sky darkens, the exposure opens and the light fixtures light the rooms (see [Lights and the night](views.md#lights-and-the-night)). A render then shows the rooms as their lamps light them, the light bouncing off the walls and the ceiling; at dusk the window still shows the sky's last light.

![A living room at dusk, lit by two downlights, a pendant and a spot](shots/render-interior.webp)

## How fast

A small house renders at 1080p and 256 samples in about a minute on a recent computer; a room at night, where the light bounces more, takes longer. The picture in the view is rendered at the screen's own pixels (on a high-density screen, half its device pixels), so it clears faster; a saved image is rendered at its full size.

The sky is the view's: the project's place, day and hour. A sky photographed (an HDRI) is for a later version.
