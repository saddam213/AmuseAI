# Amuse Documentation

Amuse creates images, video, music, speech and text with AI, entirely on your own Windows PC. Nothing is uploaded, and there are no accounts or subscriptions.

This documentation covers every part of Amuse v4. Each guide has step-by-step instructions, screenshots and a reference for every option, and most start with a short video.

> New to Amuse? Start with [Installing Amuse](getting-started/installation.md), then follow [First run](getting-started/first-run.md) and [Your first image](getting-started/your-first-image.md).

---

## Video guides

| # | Video | Length | Guides |
|---|---|---|---|
| 1 | [Getting started](https://youtu.be/coa8E5XWKUg) | 4:35 | [First run](getting-started/first-run.md), [Your first image](getting-started/your-first-image.md) |
| 2 | [Creating images](https://youtu.be/VLkXDETr0EE) | 4:45 | [Text to Image](image/text-to-image.md), [Image Edit](image/image-edit.md), [LoRA and inline upscale](image/lora-and-upscale.md) |
| 3 | [Music, speech and transcription](https://youtu.be/iKQMo2gLIuo) | 4:06 | [Text to Music](audio/text-to-music.md), [Text to Speech](audio/text-to-speech.md), [Speech to Text](audio/speech-to-text.md) |
| 4 | [Creating videos](https://youtu.be/FsD5kBkixjc) | 4:01 | [Text to Video](video/text-to-video.md), [Chunking](video/chunking.md) |
| 5 | [Upscale, extract and interpolate](https://youtu.be/_tvCAu2dHfg) | 4:16 | [Upscaling](tools/upscale.md), [Interpolation](tools/interpolate.md), [Extractors](tools/extract.md) |
| 6 | [Language models](https://youtu.be/KmGVuBM21j4) | 3:31 | [Converse, Instruct and Image to Text](text/converse-and-instruct.md), [Tool calls](text/tool-calls.md) |
| 7 | [Gallery, history and models](https://youtu.be/pNuyo2gnu_Q) | 3:39 | [Gallery and history](library/gallery-and-history.md), [The Models page](models/models-page.md) |
| 8 | [Installing your own models](https://youtu.be/oGj73hxVDNY) | 4:44 | [Installing your own models](models/local-models.md) |
| 9 | [A tour of Settings](https://youtu.be/XGgJm9Uc2vk) | 3:18 | [Settings](settings.md) |
| 10 | [Media to Video](https://youtu.be/Dr6RmL1c8rU) | 2:03 | [Media to Video](video/media-to-video.md) |
| 11 | [Long videos with chunking](https://youtu.be/thEiabMAupY) | 4:24 | [Long videos: a short film with scenes and dialogue](video/long-videos.md) |
| 12 | [Advanced tool use](https://youtu.be/Yd83RBbv8Zc) | 4:38 | [Advanced tool use: files and the web](text/advanced-tools.md) |
| 13 | [Slideshow](https://youtu.be/_gwO_5WaKfw) | 2:57 | [Slideshow](image/slideshow.md) |
| 14 | [Inpaint](https://youtu.be/G9RXbuE5r3Q) | 4:25 | [Inpaint](image/inpaint-and-outpaint.md#inpaint) |
| 15 | [Outpaint](https://youtu.be/Y7H8L9nRoNo) | 3:08 | [Outpaint](image/inpaint-and-outpaint.md#outpaint) |

---

## Getting started
| Guide | What you'll learn |
|---|---|
| [Installing Amuse](getting-started/installation.md) | System requirements, downloading and installing Amuse |
| [First run](getting-started/first-run.md) | The disclaimer, the setup window (model folder, language, UI scale, Quick Install and Custom) and a tour of the Home page |
| [Your first image](getting-started/your-first-image.md) | Download a model from the Models page and generate your first image |
| [Running on a Ryzen AI NPU](getting-started/ryzen-ai-npu.md) | Chat, transcribe speech and make images, music and video on the NPU of an AMD Ryzen AI PC: what you need, setup and models |

## Models
| Guide | What you'll learn |
|---|---|
| [The Models page](models/models-page.md) | Browse, search and filter models, pick a quality, manage the download queue |
| [Installing your own models](models/local-models.md) | Add your own Safetensors and GGUF files for image, video, language and audio models |
| [Model search folders](models/local-models.md#use-your-comfyui-models-model-search-folders) | Use models you already have, including ComfyUI folders, without copying them |

## Image
| Guide | What you'll learn |
|---|---|
| [Text to Image](image/text-to-image.md) | Prompts, resolution, steps, guidance, seeds, samplers and batches |
| [Image Edit and other image tools](image/image-edit.md) | Edit an image with an instruction; Image to Image and Paint to Image |
| [Inpaint and Outpaint](image/inpaint-and-outpaint.md) | Select an object with one click to replace, edit or remove it, or extend a picture beyond its edges |
| [LoRA and inline upscale](image/lora-and-upscale.md) | Add styles with LoRA adapters and upscale as you generate |
| [Slideshow](image/slideshow.md) | Turn images into a video with music, transitions and text overlays |

## Video
| Guide | What you'll learn |
|---|---|
| [Text to Video and Image to Video](video/text-to-video.md) | Create video from a prompt or bring an image to life |
| [Long videos with chunking](video/chunking.md) | Generate longer videos in chunks and change the prompt per chunk with `[ChunkN]` |
| [Long videos: a short film with scenes and dialogue](video/long-videos.md) | A one minute film with a cast, spoken lines and cuts between scenes, with every prompt and setting listed |
| [Media to Video](video/media-to-video.md) | Guide a video with image, video and audio references |

## Upscale, interpolate and extract
| Guide | What you'll learn |
|---|---|
| [Upscaling images and video](tools/upscale.md) | Increase resolution and restore detail |
| [Video interpolation](tools/interpolate.md) | Smoother motion and slow motion |
| [Extractors](tools/extract.md) | Depth, edges, pose and background removal |

## Text
| Guide | What you'll learn |
|---|---|
| [Converse, Instruct and Image to Text](text/converse-and-instruct.md) | Ask questions, chat, and describe images with language models |
| [Context and attachments](text/converse-and-instruct.md#context-documents-images-and-audio) | Give a model documents, images and audio to work with |
| [Choosing a language model](text/choosing-a-language-model.md) | Pick a model for your graphics card: sizes, memory, images and quality versions |
| [Context and memory](text/context-and-memory.md) | How a conversation's context grows, where its cache is kept, and the settings that control it |
| [Tool calls](text/tool-calls.md) | Let a model use the calculator, weather, Wikipedia, news and your files |
| [Advanced tool use](text/advanced-tools.md) | Find and read files, create a brand kit and a web page, research the web and save a report |

## Audio
| Guide | What you'll learn |
|---|---|
| [Text to Music](audio/text-to-music.md) | Make songs from lyrics and a style description |
| [Text to Speech](audio/text-to-speech.md) | Natural speech in many voices and languages |
| [Speech to Text](audio/speech-to-text.md) | Transcribe audio files |

## Library and tools
| Guide | What you'll learn |
|---|---|
| [Gallery and history](library/gallery-and-history.md) | Find, filter and reuse everything you have made |
| [Drag and drop](library/gallery-and-history.md#drag-and-drop) | Move results between tools and out to Windows |
| [Compose and automation](compose.md) | Layer images, edit video and audio on a timeline, and run batches |
| [Settings](settings.md) | Folders, the Workspace, appearance, access tokens, environments, model pages and LLM tools |
