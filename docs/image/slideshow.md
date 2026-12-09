# Slideshow

[![Slideshow in Amuse](../images/image/video-13-thumbnail.jpg)](https://youtu.be/_gwO_5WaKfw)

*Video: Slideshow.*

The **Slideshow** view turns a set of images into a video, with music, transitions and text or image overlays. It doesn't need a model or a graphics card: Amuse renders the frames itself.

Use it for a reel of the images you've generated, a photo slideshow, or a title sequence for a longer video.

---

## Make a slideshow

1. Click **Image** at the top, then **Slideshow** on the left.
2. Click **Add Images** and pick your images. You can also drop image files onto the timeline, or drag images from your **history**.
3. Click **Audio** to add a music or voice track (optional).
4. Click **Preview** to watch it, then **Save** to add the video to your history.

![The Slideshow timeline with audio, slides and the selected slide's options](../images/image/slideshow-timeline.png)

The timeline has three tracks:

| Track | What it holds |
|---|---|
| **Audio** | One audio file, shown as a waveform. |
| **Images** | Your slides, in order. Each slide stays on screen until the next one starts. Drag a slide to move it. |
| **Overlays** | Text and images that sit on top of the slides for as long as you choose. |

The buttons under the timeline clear it, remove the audio, zoom in and out, move the selected slide left or right, and remove it.

## How long it runs

| Option | What it does |
|---|---|
| **Fit to audio** | Makes the slideshow as long as the audio track and shares the time between the slides. |
| **Timeline Length** | The length in seconds when **Fit to audio** is off or there is no audio. |
| **Slide Duration** | Select a slide to give it its own length in seconds. **Auto** shares the remaining time equally. |
| **Fade out audio** | Fades the audio out at the end. |

## Transitions

| Option | What it does |
|---|---|
| **Transition** | How one slide changes to the next: **None**, **Crossfade**, **Fade to Black**, **Slide** or **Zoom**. This is the default for the whole slideshow. |
| **Transition Duration** | How long each transition takes. A transition is never longer than the slides around it. |
| **Transition** (on a selected slide) | A different transition for that slide. **Default** uses the slideshow's setting. |

## Size and frame

| Option | What it does |
|---|---|
| **Width** / **Height** | The video size in pixels, 1920 × 1080 by default. |
| **Frame Rate** | Frames per second, 30 by default. |
| **Crop images to fill the frame** | Fills the frame and crops what doesn't fit. Untick it to show the whole image with bars. |
| **Add Color** | Adds a plain colour slide, useful as a title card or a pause. Select it to change its **Color**. |

## Overlays

Click **Add Overlay** to open the layer editor. Add text layers and image layers, and place them over a preview of the slide underneath. The background is transparent, so only what you add is drawn over the slides.

![The overlay editor with a text layer over a preview of the slide](../images/image/slideshow-overlay.png)

Click **Save** and the overlay appears on the overlay track. Drag it to where it should start, and select it to set its **Start** and **Length** or to **Edit** it again. An overlay fades in and out, and can run across several slides.

## Preview and save

![The rendered slideshow playing in the preview window](../images/image/slideshow-preview.png)

- **Preview** renders the slideshow and opens it in the preview window. If you haven't changed anything, **Save** reuses that render.
- **Save** adds the video to your history as an MP4, where you can drag it into [Video Compose](../compose.md), [Video Upscale](../tools/upscale.md) or out to Windows.
- **Cancel** stops a render.

A one-minute slideshow at 1920 × 1080 and 30 frames per second takes about 15 to 30 seconds to render.

---

## Tips

- Generate your images at the same shape as the video (for example 1344 × 768 for a 16:9 slideshow) so nothing is cropped.
- For a slideshow set to music, add the audio first and leave **Fit to audio** on.
- Use an overlay on a colour slide for a title, and another over the last slides for credits.

**Related:** [Text to Image](text-to-image.md) · [Gallery and history](../library/gallery-and-history.md) · [Compose and automation](../compose.md)
