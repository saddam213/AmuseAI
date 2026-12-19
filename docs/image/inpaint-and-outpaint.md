# Inpaint and Outpaint

Two tools change part of a picture and leave the rest alone:

| Tool | Use it to |
|---|---|
| **Image Inpaint** | Replace, remove or add something *inside* a picture. You mark the area, and only that area is repainted. |
| **Image Outpaint** | Extend a picture *beyond its edges*: make a square photo wide, or add room around the subject. |

**Before you start:**

- Load a model. **FLUX.2 Klein 9B** is used here, and **FLUX.2 Klein 4B** gives very similar results in about half the memory. Both tools list only the models that work with them (see [Which model to use](#which-model-to-use)).
- To select objects with one click, download **MobileSAM** from the **Models** page (**Model Type**: **Extractors**). It's a small download, under 50 MB.

---

## Inpaint

[![Inpaint in Amuse](../images/image/video-14-thumbnail.jpg)](https://youtu.be/G9RXbuE5r3Q)

### 1. Open Image Inpaint and add a picture

1. Click **Image** at the top, then **Image Inpaint** on the left.
2. Choose the **Device** and **Model**, and click **Load**.
3. Drag an image from your **history** onto the left pane, or click the picture button under it to open a file.

If the picture isn't the same size as the **Resolution** setting, the **Crop Image** dialog opens so you can choose which part to use.

### 2. Mark the area to repaint

The area you mark is called the **mask**, and it's shown in red. Everything under it is repainted.

The quickest way is **Select Object** (the last of the five tools under the picture): click something in the picture, and Amuse finds its outline.

![The dog selected with one click](../images/image/inpaint-mask.png)

| Tool | What it does |
|---|---|
| **Mouse Mode** | Normal pointer, so you can't change the mask by accident. |
| **Draw Mode** | Paint the mask with a brush. **Tool Size**, or the mouse wheel, changes the size of the brush. |
| **Erase Mode** | Remove parts of the mask, whichever tool made them. |
| **Select Mode** | Drag a rectangle to mark everything in it. |
| **Select Object** | Click a part of the picture to mark it, or drag a box around an object to mark the object inside. |

Every tool adds to the mask, so you can combine them: select an object, then paint in the shadow it casts.

> **Click or drag?** One click on a person often selects only their coat. Drag a box around them to select the whole person.

**Hold Shift to do the opposite.** **Draw** erases, **Erase** draws, and the rectangle and **Select Object** take an area away from the mask instead of adding it.

The buttons on the right of the toolbar:

| Button | What it does |
|---|---|
| **Colour** | The colour the mask is shown in. Change it if red is hard to see on your picture. |
| **Invert** (half circle) | Switches what is repainted: the marked area, or everything *except* the marked area. |
| **Undo** / **Redo** | Step back and forward through your changes to the mask (**Ctrl+Z** and **Ctrl+Y**). |
| **Clear Mask** | Remove the whole mask and keep the picture. |

> **Invert** stays on when you open another picture. If a result keeps the marked area and repaints everything else, click **Invert** again to turn it off.

You can also use a mask you already have. Click the **Load Image Mask** button, or drop a file on the right-hand half of the pane. White areas are repainted; in a PNG with transparency, the parts that aren't transparent are. Right-click the picture to save or copy the mask you've made.

### 3. Choose Replace or Edit, and write the prompt

**Masked Area** decides what happens to the part you marked. It's there for edit models, which can see your picture.

| Masked Area | What it does | What to write |
|---|---|---|
| **Replace** | Paints something new in the marked area. | Describe what should be there: `a golden retriever` |
| **Replace**, with no prompt | Removes what's there and fills in the background. | Nothing |
| **Edit** | Keeps what's there and changes only what you ask for. | An instruction: `put a red bandana around the dog's neck` |

### 4. Generate

Click **Generate**. It's available once there's a picture of the right size and a mask.

![The dog replaced, the rest of the picture unchanged](../images/image/inpaint-result.png)

Drag the round handle at the left edge of the result to compare it with the original.

Only the marked area and a narrow strip around it change. Everything further out keeps its original pixels. The result is saved to your history, so you can drag it straight back in and change something else.

| Option | What it does |
|---|---|
| **Strength** | How much the marked area changes. 100% replaces it completely; lower values keep more of what was there. |
| **Mask Grow** | Makes the mask wider by this many pixels before generating (28 by default). Raise it if an outline or a bit of fur from the old object is left behind. |
| **Mask Feather** | How softly the new area blends into the original at the mask's edge (16 pixels by default). Raise it if you can see the join. |

### Examples

All of these were made with **FLUX.2 Klein 9B** at its default settings, 1024 x 1024, seed 22.

**Replace and Edit.** Click the dog with **Select Object**.

![The original, replaced with a golden retriever, and edited with a bandana](../images/image/inpaint-replace-edit.jpg)

| | Masked Area | Prompt |
|---|---|---|
| Middle | **Replace** | `A golden retriever sitting on a grey sofa, looking at the camera, soft natural window light` |
| Right | **Edit** | `put a red bandana around the dog's neck` |

**Remove something.** Drag a box around the person with **Select Object**, choose **Replace**, and leave the prompt empty.

![A person on a jetty, removed](../images/image/inpaint-remove.jpg)

**Change clothes, or the background.**

![The original, with a leather jacket, and on a beach](../images/image/inpaint-portrait.jpg)

| | Mask | Masked Area | Prompt |
|---|---|---|---|
| Middle | Click the sweater | **Edit** | `change the sweater to a brown leather jacket over a white t-shirt` |
| Right | Drag a box around him, then click **Invert** | **Replace** | `a tropical beach at sunset, palm trees and calm sea, out of focus` |

**Add something.** Drag a rectangle on the wall with **Select Mode**. Make it a little bigger than the new object, or its edges can be cut off.

![An empty wall, with a framed picture added](../images/image/inpaint-add.jpg)

```
a framed photograph of a mountain lake at sunrise, thin black frame, hanging on the wall
```

---

## Outpaint

[![Outpaint in Amuse](../images/image/video-15-thumbnail.jpg)](https://youtu.be/Y7H8L9nRoNo)

### 1. Open Image Outpaint and add a picture

1. Click **Image** at the top, then **Image Outpaint** on the left, and load a model.
2. Drag in a picture, or open a file. Any size works, and nothing is cropped.

The picture is placed on a canvas the size of the **Resolution** setting. The grey area around it is what Amuse will fill in.

### 2. Make room around the picture

![A square picture on a wide canvas](../images/image/outpaint-setup.png)

Use the buttons above **Generate**:

| Control | What it does |
|---|---|
| **Aspect Ratio** | Changes the shape of the canvas to **1:1**, **16:9** or **9:16**, using the closest resolution the model supports. |
| **Expand** | **Fit** makes the picture as large as the canvas allows. **+25%** and **+50%** shrink it to leave more room on every side. |
| **Position** | Nine positions for the picture. Choose the left edge, for example, to extend the picture only to the right. |

You can also drag the picture to move it, or drag its corners to resize it.

> **Generate** stays off while the picture covers the whole canvas, because there's nothing to fill in. Choose another **Aspect Ratio**, or click **+25%**.

### 3. Say what goes in the new space, and generate

With an edit model, you can leave the prompt empty for landscapes and other simple scenes:

![A square lighthouse photo made wide, with no prompt](../images/image/outpaint-wide.jpg)

To choose what appears, use this prompt. Replace the part in brackets, and leave the rest as it is:

```
Extend the image naturally beyond its existing boundaries.

Preserve the original image, including the subject, composition, colors, lighting, perspective, and visual style.

In the newly exposed areas, generate [WHAT SHOULD APPEAR].

Continue the existing environment seamlessly, maintaining consistent lighting, shadows, perspective, textures, and details.

The transition between the original image and the expanded areas should be completely seamless.

Do not modify, reposition, resize, or duplicate existing subjects.
```

For this picture, the brackets were replaced with `more of the wooden table, with an open book on the left and a small vase of flowers on the right`:

![A coffee on a table, with a book and flowers added at the sides](../images/image/outpaint-prompt.jpg)

Click **Generate**.

![The finished picture in Image Outpaint](../images/image/outpaint-result.png)

> **Always write a prompt when a person or an animal fills the frame.** Without one, the model can repeat the subject in the new space, such as a second head above the first. In our tests this happened in 3 of 6 pictures without a prompt, and never with the prompt above.

The original picture stays as it was, apart from a narrow strip along its edges where the old and new parts are blended. **Mask Grow** and **Mask Feather** set how wide that blend is.

### Examples

These use the same prompt, with **FLUX.2 Klein 9B** at its default settings and seed 33.

**A phone wallpaper.** Choose **9:16**. In the brackets: `tall snowy pine trees above and fresh untouched snow below`

![A fox in the snow, made into a tall picture](../images/image/outpaint-tall.jpg)

**A painting.** Choose **16:9**. In the brackets: `more waves, sunset sky and clouds in the same thick brush strokes`

![An oil painting of a boat, made wide](../images/image/outpaint-painting.jpg)

---

## Which model to use

Models that can edit images see your picture, so what they add matches it. They also give you **Masked Area**, and work without a prompt. These are the ones we tested. The times are for one 1024 x 1024 Inpaint on an NVIDIA RTX PRO 4500.

| Model | Time | Notes |
|---|---|---|
| **FLUX.2 Klein 9B** | 8 s | The best all-round choice, and the one used on this page. |
| **FLUX.2 Klein 4B** | 5 s | Nearly the same results, and needs about half the memory. |
| **FLUX.3 Klein** | 16 s | Good at everything we tried. |
| **Ideogram 4.6** | 13 s | Good at Inpaint. For Outpaint, use the prompt above: without one it can repeat things in the picture. |
| **Qwen Image 2.1** | 46 s | Follows prompts well. It can leave small marks along the edge of the mask. |

Other models still work, but they can't see the picture. Describe the whole finished scene, and expect to try a few seeds.

---

## Tips

- Describe the light in your prompt ("soft window light", "golden hour") when you replace something large, so it fits the picture.
- Every result is different. If one doesn't fit, click **Generate** again, or use **Seed Batch** on the **Automation** tab to make several and keep the best.
- To extend a picture a long way, do it in steps: expand by 25%, drag the result back in from history, and expand again.
- Tick **Upscale** in the model panel to enlarge each result as it's made (see [LoRA and inline upscale](lora-and-upscale.md#inline-upscale)).
- Not sure which tool to use? If you can say it as an instruction ("make it night", "add a hat to the dog"), try [Image Edit](image-edit.md). If you want to choose exactly what changes, use Inpaint.

## Troubleshooting

| Problem | Try this |
|---|---|
| "The MobileSAM model is not installed." | Download **MobileSAM** from the **Models** page, then click the object again. |
| **Generate** is greyed out in Inpaint | Add a picture, and mark an area. If a red message says the input doesn't match the resolution, click it to crop the picture again. |
| **Generate** is greyed out in Outpaint | The picture covers the whole canvas. Click **+25%** or choose another **Aspect Ratio**. |
| **Select Object** picks too much or too little | Drag a box around the object instead of clicking it, or fix the mask with **Draw** and **Erase**. |
| Traces of the old object are left around the edge | Raise **Mask Grow**. |
| The marked area stayed and everything else changed | **Invert** is still on. Click it again. |
| The new object is cut off | Make the mask bigger than the object. |
| Outpaint repeated the person or animal | Write a prompt, as shown in [step 3](#3-say-what-goes-in-the-new-space-and-generate). |
| You can see where the old and new parts meet | Raise **Mask Feather**, or generate again with another seed. |

---

**Related:** [Image Edit and other image tools](image-edit.md) · [Text to Image](text-to-image.md) · [Upscaling images and video](../tools/upscale.md)
