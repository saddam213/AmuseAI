# Running on a Ryzen AI NPU

Newer AMD Ryzen AI processors have an **NPU**, a part of the chip built for running AI models with little power. Amuse can use it for **chat** and for **transcribing speech**, which leaves your graphics card free for images, video and music.

The NPU uses your PC's normal memory, so you can chat with a model while an image generates on the graphics card.

| | On the NPU | On the graphics card |
|---|---|---|
| **Converse**, **Instruct**, **Image → Text** | Yes | Yes |
| **Audio → Text** | Yes | Yes |
| Images, video, music, speech, upscaling and extractors | No | Yes |

---

## What you need

| | |
|---|---|
| **Processor** | An AMD Ryzen AI processor with an **XDNA 2** NPU, such as the Ryzen AI 300 and Ryzen AI Max series. |
| **NPU driver** | Version **32.0.203.311** or newer. |
| **Memory** | Enough free RAM for the model (see the [table below](#models-for-the-npu)), plus what Windows and your other apps use. |

**To check your driver,** open **Task Manager**, go to **Performance** and choose **NPU**. The driver version is shown there. If it's older, run **Windows Update** or get the latest driver from [AMD's support site](https://www.amd.com/en/support).

> The first Ryzen AI processors, such as the Ryzen 7040 and 8040 series, have an older NPU that isn't supported. Amuse runs on their graphics instead.

If your PC doesn't have a supported NPU, Amuse doesn't show any of the NPU options or models.

---

## 1. Install the NPU backend

On a PC with a supported NPU, **Amuse Setup** includes **Chat and transcription on the NPU**. **Quick Install** installs it along with everything else (see [First run](first-run.md)).

If you already use Amuse, go to **Home → Manage Environments**, switch on **AMD** next to **FastFlowLM**, and click **Apply**. It's a small download, about 50 MB.

On the **Home** page, the NPU then has its own row under **Devices and Backends**.

## 2. Download a model

NPU models are made specially for the NPU. On the **Models** page they have a blue **NPU** tag.

1. Click **Models** at the top.
2. Set **Backend Type** to **FastFlowLM**, or type `NPU` in **Search**.
3. Choose a model and click **Download**. **Qwen 3.5 - 4B** is a good first one: it's small, and it understands images.

> Many models come in two versions with the same name, one for the graphics card and one for the NPU. Look for the **NPU** tag. They're separate downloads, and you can have both.

## 3. Load it

1. Open **Text → Converse** (or **Instruct**, **Image → Text**, or **Audio → Text**).
2. Choose your NPU under **Device**. The **Model** list then shows only NPU models.
3. Choose a model and click **Load**.

From there everything works the same as on a graphics card: thinking, images, [tool calls](../text/tool-calls.md) and your history.

---

## Models for the NPU

Each model comes in one version, so there's no quality to choose.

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

> NPU models come from [FastFlowLM on Hugging Face](https://huggingface.co/FastFlowLM). Each model keeps its own licence, which is linked on the **Models** page.

---

## Options

The gear next to **Memory** opens the execution options. NPU models have one: **Context Size**, the most tokens the conversation can hold. **0** uses the model's maximum. Memory is taken as the conversation grows, not all at once (see [Context and memory](../text/context-and-memory.md)).

The other options on that page, such as **GPU Layers** and **Cache Type**, are for graphics cards and don't appear.

---

## Troubleshooting

| Problem | Try this |
|---|---|
| The NPU isn't listed on the Home page | Check that your processor has an XDNA 2 NPU, and that **NPU** appears in Task Manager under **Performance**. If it doesn't, install the NPU driver and restart your PC. |
| A model fails to load | Update the NPU driver to 32.0.203.311 or newer. Then check that you have enough free memory, or try a smaller model. |
| There are no models to choose from | NPU models are separate downloads. On the **Models** page, look for the **NPU** tag. |
| A cancelled transcription doesn't stop straight away | On the NPU, a transcription runs to the end of the clip before it stops. The text isn't kept. |
| The NPU model isn't offered in Prompt Studio | Prompt Studio uses language models on the graphics card (**Llama.cpp**). |

---

NPU support is powered by [FastFlowLM](https://github.com/ROCm/FastFlowLM).

**Related:** [First run](first-run.md) · [Choosing a language model](../text/choosing-a-language-model.md) · [Converse, Instruct and Image to Text](../text/converse-and-instruct.md) · [Speech to Text](../audio/speech-to-text.md)
