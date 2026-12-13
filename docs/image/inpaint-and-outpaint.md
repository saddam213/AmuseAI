# Inpaint and Outpaint

Two tools change part of a picture and leave the rest alone:

| Tool | Use it to |
|---|---|
| **Image Inpaint** | Replace, remove or add something *inside* a picture. You mark the area, and only that area is repainted. |
| **Image Outpaint** | Extend a picture *beyond its edges*: make a square photo wide, or add room around the subject. |

**Before you start:**

- Load a model that supports inpainting. **FLUX.2 Klein 4B** is small and fast, and it's the one used here. Both tools list only the models that work with them.
- To select objects with one click, download **MobileSAM** from the **Models** page (**Model Type**: **Extractors**). It's a small download, under 50 MB.

---

## Inpaint

### 1. Open Image Inpaint and add a picture

1. Click **Image** at the top, then **Image Inpaint** on the left.
2. Choose the **Device** and **Model**, and click **Load**.
3. Drag an image from your **history** onto the left pane, or click the picture button under it to open a file.

If the picture isn't the same size as the **Resolution** setting, the **Crop Image** dialog opens so you can choose which part to use.

### 2. Mark the area to repaint

The area you mark is called the **mask**, and it's shown in red. Everything under it is repainted.

The quickest way is **Select Object** (the last of the five tools under the picture): click something in the picture, and Amuse finds its outline.

![The cat selected with one click](../images/image/inpaint-mask.png)

| Tool | What it does |
|---|---|
| **Mouse Mode** | Normal pointer, so you can't change the mask by accident. |
| **Draw Mode** | Paint the mask with a brush. **Tool Size**, or the mouse wheel, changes the size of the brush. |
| **Erase Mode** | Remove parts of the mask, whichever tool made them. |
| **Select Mode** | Drag a rectangle to mark everything in it. |
| **Select Object** | Click a part of the picture to mark it, or drag a box around an object to mark the object inside. |

Every tool adds to the mask, so you can combine them: select an object, then paint in the shadow it casts.

**Hold Shift to do the opposite.** **Draw** erases, **Erase** draws, and the rectangle and **Select Object** take an area away from the mask instead of adding it.

The buttons on the right of the toolbar:

| Button | What it does |
|---|---|
| **Colour** | The colour the mask is shown in. Change it if red is hard to see on your picture. |
| **Invert** (half circle) | Switches what is repainted: the marked area, or everything *except* the marked area. |
| **Undo** / **Redo** | Step back and forward through your changes to the mask (**Ctrl+Z** and **Ctrl+Y**). |
| **Clear Mask** | Remove the whole mask and keep the picture. |

> To replace the background, select the subject with **Select Object**, then click **Invert**.

You can also use a mask you already have. Click the **Load Image Mask** button, or drop a file on the right-hand half of the pane. White areas are repainted; in a PNG with transparency, the parts that aren't transparent are. Right-click the picture to save or copy the mask you've made.

### 3. Describe what should be there

Write what you want to see *in the marked area*, and mention the light or surroundings so it fits in:

```
A golden retriever puppy curled up asleep on the patchwork quilt, warm lantern light
```

To remove something, describe what should be there instead, for example "an empty wooden table".

### 4. Generate

Click **Generate**. It's available once there's a picture of the right size and a mask.

![The cat replaced with a puppy, the rest of the picture unchanged](../images/image/inpaint-result.png)

Only the marked area changes: everything outside the mask keeps its original pixels. The result is saved to your history, so you can drag it straight back in and change something else.

| Option | What it does |
|---|---|
| **Strength** | How much the marked area changes. 100% replaces it completely; lower values keep more of what was there. |
| **Mask Grow** | Makes the mask wider by this many pixels before generating (8 by default). Raise it if an outline or a bit of fur from the old object is left behind. |
| **Mask Feather** | How softly the new area blends into the original at the mask's edge (8 pixels by default). Raise it if you can see the join. |

---

## Outpaint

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

### 3. Describe the whole scene and generate

Describe the finished picture, including what should appear in the new areas:

```
A cozy reading nook inside a treehouse at golden hour, a round window, a sleeping ginger cat
on a patchwork quilt, wide wooden shelves of old books on both sides, warm lantern light
```

Click **Generate**.

![The picture extended on every side](../images/image/outpaint-result.png)

The original picture stays as it was, apart from a narrow strip along its edges where the old and new parts are blended. **Mask Grow** and **Mask Feather** set how wide that blend is.

---

## Tips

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
| You can see where the old and new parts meet | Raise **Mask Feather**, or generate again with another seed. |

---

**Related:** [Image Edit and other image tools](image-edit.md) · [Text to Image](text-to-image.md) · [Upscaling images and video](../tools/upscale.md)
