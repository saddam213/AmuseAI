# Choosing a language model

Amuse lists 32 language models for graphics cards, from nine publishers. They range from a 2 GB model that runs on almost anything to models that need more memory than most graphics cards have. This page helps you pick one. All of them run on the **Llama.cpp** backend, and all of them work in [Converse and Instruct](converse-and-instruct.md) and can use [tools](tool-calls.md).

> **Have a Ryzen AI PC?** There are 18 more language models made for its NPU. They're listed in [Running on a Ryzen AI NPU](../getting-started/ryzen-ai-npu.md#models-for-the-npu).

Download language models from the **Models** page (**Model Type**: **LLMs**).

---

## Quick picks by graphics memory

The memory figures are what the model needs loaded, with room for a conversation. Pick a model whose figure is at or below your card's memory and Amuse runs it entirely on the graphics card, which is the fastest way.

| Your graphics memory | Good places to start |
|---|---|
| **4 to 6 GB** | **LFM3 - 1.7B**, **Granite 4.2 - 3B**, **Gemma 4 - E2B**, **Qwen 3.5 - 4B** (Q4_0) |
| **8 GB** | **Qwen 3.5 - 4B**, **Gemma 4 - E4B**, **Granite 4.2 - 8B** (Q4_K) |
| **12 GB** | **Qwen 3.5 - 9B**, **Gemma 4 - 12B** (Q4_0), **GPT-OSS - 20B** |
| **16 GB** | **Gemma 4 - 12B**, **Qwen 3.0 - 14B**, **GPT-OSS - 20B** |
| **24 GB** | **Qwen 4 - 35B A3B** (Q4_K), **Qwen 3.8 - 27B** (Q4_0), **Gemma 4 - 26B A4B** (Q4_0), **Nemotron 3.5 Lightning** (Q4_0), **Muse Glimmer - 30B** (Q4_K), **Inkling 2 Mini** (IQ4_NL) |
| **32 GB or more** | The Q8_0 versions of the models above |

**Qwen 3.5 - 4B** is the one we use in the [language models video](converse-and-instruct.md): small, quick, and it understands images. **Qwen 4 - 35B A3B** is the one we use for [advanced tool use](advanced-tools.md).

## Reading a model's name

Names are written **Family - Size**, for example **Qwen 3.5 - 9B**.

| Part | Meaning |
|---|---|
| **B** | Billions of parameters. More parameters usually means better answers, more memory and slower replies. |
| **A3B**, **A4B**, **A6B**, **A9B** | Only that many billion parameters are active for each word, so the model answers much faster than its full size suggests. It still needs memory for its full size. |
| **E2B**, **E4B** | Gemma's small models for modest hardware. |
| **VL** | Understands images as well as text. Many newer models do this without VL in the name; see the table below. |

## Quality versions

Most models come in more than one version. Choose it in the list next to **Memory** after you select the model.

| Version | What you get |
|---|---|
| **Q8_0** | The best quality, and the most memory. |
| **Q6_K**, **Q4_K**, **Q4_0**, **IQ4_NL** | Close to full quality in about two thirds of the memory. The usual choice when Q8_0 doesn't fit. |
| **Q3_K**, **Q2_K**, **IQ2_XXS** | The smallest, with a clear drop in quality. Useful for fitting a very large model on one card. |
| **MXFP4** | The format GPT-OSS is published in. |

## Images and audio

- Models marked **Yes** under Images can describe pictures and answer questions about them, in **Image to Text** and in a conversation.
- **Gemma 4 - E2B** and **E4B** also accept audio as context.
- Every model in the list can use tools. See [Tool calls](tool-calls.md).

## When a model is bigger than your card

The **Memory** setting next to the model decides where it runs. **Auto** chooses from the model's size and your card, and shows its choice in brackets.

| Memory | What it does |
|---|---|
| **High** | Runs the whole model on the graphics card and keeps the conversation's cache there too. The fastest. |
| **Medium** | Runs the model on the graphics card and keeps the cache in system memory. Saves graphics memory in long conversations. |
| **Low** | Runs the model on the processor. The slowest, but it works without graphics memory. |
| **Balanced** | Uses the **GPU Layers** and **Cache Offload** values from the execution options (the gear button). |

If replies are slow, check what **Auto** picked. A smaller quality version that fits in **High** is usually faster than a larger one in **Medium**.

---

## All language models

| Model | Publisher | Images | Memory, smallest to largest version | Licence |
|---|---|---|---|---|
| **LFM3 - 1.7B** | Liquid AI | No | 2 GB (Q4_K) to 3 GB (Q8_0) | LFM Open License 1.0 |
| **Granite 4.2 - 3B** | IBM Granite | No | 3 GB (Q4_K) to 4 GB (Q8_0) | Apache 2.0 |
| **LFM3 - 2B VL** | Liquid AI | Yes | 3 GB (Q4_K) to 4 GB (Q8_0) | LFM Open License 1.0 |
| **Gemma 4 - E2B** | Google | Yes | 4 GB (Q4_0) to 5 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 4B** | Qwen | No | 4 GB (Q4_K) to 5 GB (Q8_0) | Apache 2.0 |
| **Gemma 4 - E4B** | Google | Yes | 5 GB (Q4_0) to 8 GB (Q8_0) | Apache 2.0 |
| **Granite 4.2 - 8B** | IBM Granite | No | 6 GB (Q4_K) to 10 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 4B VL** | Qwen | Yes | 6 GB (Q4_K) to 8 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 8B** | Qwen | No | 6 GB (Q4_K) to 9 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.5 - 4B** | Qwen | Yes | 6 GB (Q4_0) to 7 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 8B VL** | Qwen | Yes | 8 GB (Q4_K) to 12 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.5 - 9B** | Qwen | Yes | 8 GB (Q4_0) to 12 GB (Q8_0) | Apache 2.0 |
| **Gemma 4 - 12B** | Google | Yes | 10 GB (Q4_0) to 15 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 14B** | Qwen | No | 10 GB (Q4_K) to 16 GB (Q8_0) | Apache 2.0 |
| **GPT-OSS - 20B** | OpenAI | No | 12 GB (MXFP4) | Apache 2.0 |
| **Gemma 4 - 26B A4B** | Google | Yes | 17 GB (Q4_0) to 28 GB (Q8_0) | Apache 2.0 |
| **Nemotron 3.5 Lightning - 30B A3B** | NVIDIA | No | 18 GB (Q4_0) to 32 GB (Q8_0) | OpenMDW 1.1 |
| **Qwen 3.0 - 30B A3B** | Qwen | No | 18 GB (Q4_K) to 31 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.5 - 27B** | Qwen | Yes | 18 GB (Q4_0) to 30 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.6 - 27B** | Qwen | Yes | 18 GB (Q4_0) to 30 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.8 - 27B** | Qwen | Yes | 18 GB (Q4_0) to 30 GB (Q8_0) | Apache 2.0 |
| **Granite 4.2 - 30B** | IBM Granite | No | 19 GB (Q4_K) to 31 GB (Q8_0) | Apache 2.0 |
| **Qwen 4 - 35B A3B** | Qwen | Yes | 19 GB (Q2_K) to 32 GB (Q8_0) | Apache 2.0 |
| **Inkling 2 Mini - 26B A3B** | Thinking Machines Lab | Yes | 20 GB (IQ4_NL) to 29 GB (Q8_0) | Apache 2.0 |
| **Muse Glimmer - 30B** | Meta | Yes | 20 GB (Q4_K) to 33 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.0 - 32B** | Qwen | No | 20 GB (Q4_K) to 34 GB (Q8_0) | Apache 2.0 |
| **Gemma 4 - 31B** | Google | Yes | 23 GB (Q4_0) to 36 GB (Q8_0) | Apache 2.0 |
| **Nemotron 3.5 Bolt - 74B A9B** | NVIDIA | Yes | 23 GB (IQ2_XXS) | OpenMDW 1.1 |
| **Qwen 3.5 - 35B A3B** | Qwen | Yes | 23 GB (Q4_K) to 37 GB (Q8_0) | Apache 2.0 |
| **Qwen 3.6 - 35B A3B** | Qwen | Yes | 23 GB (Q4_K) to 37 GB (Q8_0) | Apache 2.0 |
| **Mistral 4 Small - 119B A6B** | Mistral | Yes | 52 GB (Q3_K) to 71 GB (Q4_K) | Apache 2.0 |
| **GPT-OSS - 120B** | OpenAI | No | 60 GB (MXFP4) | Apache 2.0 |

Memory figures come from Amuse's model list and are a guide; long conversations and attached documents use more.

**Related:** [Converse, Instruct and Image to Text](converse-and-instruct.md) · [Tool calls](tool-calls.md) · [Advanced tool use](advanced-tools.md) · [The Models page](../models/models-page.md)
