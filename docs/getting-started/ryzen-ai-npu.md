# Running on a Ryzen AI NPU

Newer AMD Ryzen AI processors have an **NPU**, a part of the chip built for running AI models with little power. Amuse can use it to **chat**, to **transcribe speech**, and to make **images, music and video**, which leaves your graphics card free.

The NPU uses your PC's normal memory, so you can chat with a model on the NPU while an image generates on the graphics card, or the other way round.

| | On the NPU | On the graphics card |
|---|---|---|
| **Converse**, **Instruct**, **Image → Text** | Yes | Yes |
| **Audio → Text** | Yes | Yes |
| **Text → Image**, **Image → Image**, **Image Inpaint**, **Image Outpaint** | Yes | Yes |
| **Image Edit** | Some models | Yes |
| **Text → Music** | Yes | Yes |
| **Text → Video** | Yes, without sound | Yes |
| Other video and music tools, speech, upscaling and extractors | No | Yes |

---

## What you need

| | |
|---|---|
| **Processor** | An AMD Ryzen AI processor with an **XDNA 2** NPU, such as the Ryzen AI 300 and Ryzen AI Max series. |
| **NPU driver** | Version **32.0.203.311** or newer. |
| **Memory** | Enough free RAM for the model (see the [tables below](#models-for-the-npu)), plus what Windows and your other apps use. Image and video models need the most, from 8 GB to 44 GB. |

**To check your driver,** open **Task Manager**, go to **Performance** and choose **NPU**. The driver version is shown there. If it's older, run **Windows Update** or get the latest driver from [AMD's support site](https://www.amd.com/en/support).

> Image, music and video generation has only been tested on the **Ryzen AI Max+ 395** so far.

> The first Ryzen AI processors, such as the Ryzen 7040 and 8040 series, have an older NPU that isn't supported. Amuse runs on their graphics instead.

If your PC doesn't have a supported NPU, Amuse doesn't show any of the NPU options or models.

---

## 1. Install the NPU backend

On a PC with a supported NPU, **Amuse Setup** includes **Chat, transcription and images on the NPU**. **Quick Install** installs it along with everything else (see [First run](first-run.md)).

If you used the NPU in an earlier version of Amuse, there's nothing to install. Amuse updates its NPU support by itself.

Otherwise, go to **Home → Manage Environments**, switch on **AMD** next to **FastFlowLM**, and click **Apply**. It's a small download, about 50 MB.

On the **Home** page, the NPU then has its own row under **Devices and Backends**.

## 2. Download a model

NPU models are made specially for the NPU. On the **Models** page they have a blue **NPU** tag.

1. Click **Models** at the top.
2. Set **Backend Type** to **FastFlowLM**, or type `NPU` in **Search**.
3. Choose a model and click **Download**. Good first ones are **Qwen 3.5 - 4B** for chat, which is small and understands images, and **FLUX.2 Klein 4B** for images, which can also edit them.

> Many models come in two versions with the same name, one for the graphics card and one for the NPU. Look for the **NPU** tag. They're separate downloads, and you can have both.

## 3. Load it

1. Open the tool you want, such as **Converse** in the **Text** section or **Text → Image** in the **Image** section.
2. Choose your NPU under **Device**. The **Model** list then shows only NPU models.
3. Choose a model and click **Load**.

From there everything works the same as on a graphics card, including thinking and [tool calls](../text/tool-calls.md) in chat, and your history.

---

## Create images, music and video

### Images

- **Size:** square, portrait or landscape, from 256 x 256 up to about 2 megapixels. MiniMax H3 Image goes up to about 4 megapixels.
- **Start from a picture:** every image model works in **Image → Image**, **Image Inpaint** and **Image Outpaint** (see [Inpaint and Outpaint](../image/inpaint-and-outpaint.md)).
- **Image Edit:** FLUX.2 Klein 4B, FLUX.3 Klein 6B and Ideogram 4.6 can edit pictures. The [table below](#image-models) shows how many reference images each one takes. Larger sizes leave room for fewer, for example three instead of seven at 2 megapixels with FLUX.2 Klein 4B, and each one makes the edit slower.
- **Samplers and schedulers:** most models have the same choices as on a graphics card. MiniMax H3 Image always uses six steps, so it has fewer samplers and no choice of scheduler.
- **Step previews:** the picture appears while it's being made, so you can cancel early if it isn't what you want.

### Music

Write a description of the song and, if you like, its lyrics (see [Text to Music](../audio/text-to-music.md)). Songs can be up to about five minutes long. With **Duration** on **Auto** you get one minute.

### Video

Both models make video from a prompt, **without sound** for now.

| Model | Default | Longest clip |
|---|---|---|
| **LTX-2.5 Distilled** | 768 x 512, 5 seconds | 10 seconds at 768 x 512, about 5 seconds at 1280 x 704 |
| **MiniMax H3 Video ClipProj 4B** | 512 x 288, 5 seconds | 12 seconds at 512 x 288, 5 seconds at 768 x 448 |

### LoRAs

LoRAs work with the image, music and video models, and you use them the same way as on a graphics card (see [LoRA adapters](../image/lora-and-upscale.md#lora-adapters)). The NPU builds the LoRA into the model, so the first picture after you change one takes 5 to 20 seconds longer.

### Saving memory

Set **Memory** to **Low** in the model panel. Each part of the model is then loaded only while it's needed. Results are the same, and each one takes about 5 to 12 seconds longer. The models with a large text encoder, such as MOSS and Ideogram 4.6, save the most.

### Doing two things at once

The NPU runs one job at a time. If you chat and make an image on it together, they take turns, and both are slower until one finishes.

---

## Models for the NPU

Each model comes in one version, so there's no quality to choose. **Download** includes everything the model needs. Some models share parts, so a second one can be a smaller download.

### Chat

| Model | Images | Audio | Memory | Download |
|---|---|---|---|---|
| **Qwen 3.0 - 4B** | No | No | 3.1 GB | 3.3 GB |
| **Qwen 3.0 - 4B Instruct 2507** | No | No | 3.1 GB | 3.3 GB |
| **Qwen 3.0 - 4B Thinking 2507** | No | No | 3.1 GB | 3.3 GB |
| **Qwen 3.5 - 4B** | Yes | No | 3.2 GB | 3.4 GB |
| **Qwen 3.0 - 4B VL** | Yes | No | 3.9 GB | 4.1 GB |
| **Gemma 4 - E2B** | Yes | Yes | 5.6 GB | 6.0 GB |
| **Qwen 3.0 - 8B** | No | No | 5.6 GB | 6.0 GB |
| **Qwen 3.5 - 9B** | Yes | No | 7.6 GB | 8.2 GB |
| **Gemma 4 - E4B** | Yes | Yes | 8.5 GB | 9.1 GB |
| **Nemotron 3.5 Bolt - E4B** | Yes | Yes | 8.5 GB | 9.1 GB |
| **Gemma 4 - 12B** | Yes | Yes | 8.7 GB | 9.4 GB |
| **GPT-OSS - 20B** | No | No | 13.5 GB | 14.5 GB |
| **GPT-OSS Safeguard - 20B** | No | No | 13.5 GB | 14.5 GB |
| **Qwen 4 - 35B A3B Low Memory** | Yes | No | 16 GB | 38.4 GB |
| **Qwen 3.8 - 27B** | Yes | No | 16.8 GB | 18.1 GB |
| **Inkling 2 Mini - 26B A3B** | Yes | No | 20 GB | 17.3 GB |
| **Qwen 3.6 - 35B A3B** | Yes | No | 20.6 GB | 22.1 GB |
| **Qwen 4 - 35B A3B** | Yes | No | 25 GB | 45.0 GB |

All of them can use tools, except the two **GPT-OSS** models.

**GPT-OSS Safeguard** is made for checking text against a set of rules you give it, rather than for general chat.

### Speech to text

| Model | Memory | Download |
|---|---|---|
| **Whisper V3 Turbo** | 1 GB | 0.7 GB |
| **Confucius4 R2T2** | 4 GB | 3.9 GB |

Both can transcribe files, and both can transcribe **live** from a microphone (see [Speech to Text](../audio/speech-to-text.md#live-transcription)).

### Image models

All of these work in **Text → Image**, **Image → Image**, **Image Inpaint** and **Image Outpaint**. **Image Edit** shows the most reference images at 1024 x 1024.

| Model | Steps | Image Edit | Memory | Download |
|---|---|---|---|---|
| **Anima Turbo** | 8 | No | 8 GB | 4.3 GB |
| **Anima** | 30 | No | 8 GB | 4.3 GB |
| **FLUX.3 Klein 6B** | 16 | 4 images | 12 GB | 11.6 GB |
| **FLUX.3 Klein Base 6B** | 28 | No | 12 GB | 10.8 GB |
| **FLUX.2 Klein 4B** | 4 | 7 images | 14 GB | 9.1 GB |
| **FLUX.2 Klein 4B Base** | 28 | 7 images | 14 GB | 9.1 GB |
| **Z-Image Turbo** | 8 | No | 16 GB | 13.7 GB |
| **Z-Image** | 28 | No | 16 GB | 13.7 GB |
| **Qwen Image 2.1 Turbo** | 8 | No | 20 GB | 17.7 GB |
| **Qwen Image 2.1** | 30 | No | 20 GB | 17.7 GB |
| **Krea2 Turbo** | 8 | No | 22 GB | 19.9 GB |
| **Krea2 Raw** | 28 | No | 22 GB | 19.9 GB |
| **MOSS Turbo** | 4 | No | 22 GB | 22.1 GB |
| **MOSS SFT** | 30 | No | 22 GB | 22.1 GB |
| **Ideogram 4.6 Turbo** | 4 | 1 image | 28 GB | 26.7 GB |
| **Ideogram 4.6 Dev** | 12 | 1 image | 28 GB | 26.7 GB |
| **MiniMax H3 Image ClipProj 4B** | 6 | No | 34 GB | 32.3 GB |

Fewer steps means a faster picture, so start with a **Turbo** model or **FLUX.2 Klein 4B**. Setting **Guidance** above 1 turns on the negative prompt, and makes each picture take about twice as long. Editing needs more memory, for example 18 GB instead of 14 GB with FLUX.2 Klein 4B.

### Music models

| Model | Steps | Memory | Download |
|---|---|---|---|
| **ACE-Step v1.5 Turbo** | 8 | 6 GB | 4.4 GB |
| **ACE-Step v1.5 SFT** | 50 | 6 GB | 4.4 GB |
| **ACE-Step v1.5 XL Turbo** | 8 | 11 GB | 8.5 GB |
| **ACE-Step v1.5 XL SFT** | 50 | 11 GB | 8.5 GB |

### Video models

| Model | Steps | Memory | Download |
|---|---|---|---|
| **LTX-2.5 Distilled** | 8 | 26 GB | 46.0 GB |
| **MiniMax H3 Video ClipProj 4B** | 4 | 44 GB | 42.0 GB |

> **Check the licence before you use a model for paid work.** Anima, FLUX.3 Klein, Ideogram 4.6 and Qwen Image 2.1 have non-commercial or research licences, and some of the others have conditions too. Every model's licence is linked on the **Models** page.

> The chat and speech models come from [FastFlowLM on Hugging Face](https://huggingface.co/FastFlowLM). The image, music and video models were converted for Amuse, and are [here on Hugging Face](https://huggingface.co/saddam213).

---

## Options

For chat models, the gear next to **Memory** opens the execution options. There is one for the NPU: **Context Size**, the most tokens the conversation can hold. **0** uses the model's maximum. Memory is taken as the conversation grows, not all at once (see [Context and memory](../text/context-and-memory.md)).

The other options on that page, such as **GPU Layers** and **Cache Type**, are for graphics cards and don't appear.

Image, music and video models have no gear. Use **Memory** to choose between speed and memory (see [Saving memory](#saving-memory)).

---

## Troubleshooting

| Problem | Try this |
|---|---|
| The NPU isn't listed on the Home page | Check that your processor has an XDNA 2 NPU, and that **NPU** appears in Task Manager under **Performance**. If it doesn't, install the NPU driver and restart your PC. |
| A model fails to load | Update the NPU driver to 32.0.203.311 or newer. Then check that you have enough free memory, set **Memory** to **Low** for an image, music or video model, or try a smaller model. |
| The first picture is slower than the next ones | The model gets ready for each new size, and reads each new prompt. Pictures with the same size and prompt are quicker after that. |
| A video has no sound | The NPU video models don't make sound yet. Use a graphics card for video with sound. |
| There are no models to choose from | NPU models are separate downloads. On the **Models** page, look for the **NPU** tag. |
| A cancelled transcription doesn't stop straight away | On the NPU, a transcription runs to the end of the clip before it stops. The text isn't kept. |
| The NPU model isn't offered in Prompt Studio | Prompt Studio uses language models on the graphics card (**Llama.cpp**). |

---

NPU support is powered by [FastFlowLM](https://github.com/ROCm/FastFlowLM). Image, music and video generation is powered by [OpenFlowLM-Next](https://github.com/Atomic-Germ/OpenFlowLM-Next).

**Related:** [First run](first-run.md) · [Choosing a language model](../text/choosing-a-language-model.md) · [Converse, Instruct and Image to Text](../text/converse-and-instruct.md) · [Speech to Text](../audio/speech-to-text.md) · [Text to Image](../image/text-to-image.md) · [Text to Music](../audio/text-to-music.md)
