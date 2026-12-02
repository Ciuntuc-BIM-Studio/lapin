---
title: Render
order: 72
summary: Render the 3D view as a photograph, light traced as it bounces, and save it as an image of any size.
---

# Render

The 3D view can be **rendered**: the light is traced as it really travels, from the sun, the sky and every lamp, bouncing off walls, floors and ceilings and through glass, until the picture looks like a photograph. Lapin renders exactly what the view shows (the same elements, materials and textures, the same cut by a section or the section box, the same storeys and hidden elements), with the view's own sky and sun on the project's day and hour, and with its exposure and white balance.

Rendering needs the **Medium** or **Realistic** view (View → **Display quality**, see [Realistic, with the sun](views.md#realistic-with-the-sun)).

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

The settings are kept on this computer; nothing of them goes into the project.

## Still images

**Any size.** A picture larger than the graphics card can hold (8K, 16K, a print at 300 dpi) is rendered in pieces: the camera looks at one part of the picture at a time, each piece gets its own samples and its own denoising, and the pieces are joined. Each piece is rendered a little larger than the part kept, so the denoiser has real neighbours at its edges and no seam shows; only the tracer's grain differs from one piece to the next, and that is the grain of the whole picture. The progress counts the pieces, and a time limit is shared between them. A JPEG is as large as the browser's canvas allows; where it is too large, save a PNG.

**What is in the file.** Every picture carries what it is: the project, the view, the date and time, the sun (its day and hour, azimuth and altitude) and the size and samples. A PNG keeps them as text chunks, a JPEG as a comment; any image program that shows a file's text shows them.

**The render queue.** View → **Render queue** (or **Render queue…** in the Render dialog) lists the project's 3D views. Tick the ones to render and give each its own **size** (1080p, 4K, 8K or your own), **quality** (draft 64 samples, normal 256, high 1024) and **file**. **Render** puts each view in front, one after another, and saves its picture, named after the project, the view and the size, in the folder you choose (the browser downloads them). The time shown beside each view is estimated from the last picture this computer rendered; before the first one, from a recent laptop's speed.

![The Render queue](shots/render-queue.webp)

A view that fails (the graphics card ran out of memory, say) is marked **Failed** with the reason, and the queue goes on with the next; run it again and it takes up where it was: the pictures done are not rendered again, the one that failed is tried again. **Stop** gives up the picture in progress and leaves the rest waiting. The queue works while the app is open and its window is in view (a window that is minimized or hidden may be paused by the system).

The queue's list (the views ticked, their sizes, qualities and files) is kept on this computer.

## By night

Set an hour after sunset in View → **Sun and shadows**: the sky darkens, the exposure opens and the light fixtures light the rooms (see [Lights and the night](views.md#lights-and-the-night)). A render then shows the rooms as their lamps light them, the light bouncing off the walls and the ceiling; at dusk the window still shows the sky's last light.

![A living room at dusk, lit by two downlights, a pendant and a spot](shots/render-interior.webp)

## How fast

A small house renders at 1080p and 256 samples in about a minute on a recent computer; a room at night, where the light bounces more, takes longer. The picture in the view is rendered at the screen's own pixels (on a high-density screen, half its device pixels), so it clears faster; a saved image is rendered at its full size.

The sky is the view's: the project's place, day and hour. A sky photographed (an HDRI) is for a later version.
