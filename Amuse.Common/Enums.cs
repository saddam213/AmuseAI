using System.ComponentModel.DataAnnotations;

namespace Amuse.Common
{
    public enum ServerType
    {
        StableDiffusionCpp = 20,
        AudioCpp = 30,
        LlamaCpp = 40,
        VisionCpp = 50,
        FastFlowLM = 60
    }

    public enum PipelineType
    {
        // Image (0 - 9999)
        [Display(Name = "Anima Pipeline", ShortName = "Anima", Description = "Anima is a 2B-parameter image-generation model specialized in anime, illustration, characters, and other non-photorealistic artwork. It is trained primarily on anime and artistic imagery, providing strong style adherence and diversity, with Base, Aesthetic, and Turbo variants targeting flexibility, quality, and fast generation respectively.")]
        AnimaPipeline = 0,

        [Display(Name = "Boogu Image Pipeline", ShortName = "BooguImage", Description = "BooguImage is an AI-powered image generation and editing tool that helps users quickly turn ideas into high-quality visuals. With simple prompts, users can create, edit, enhance, and transform images for creative, personal, or professional projects.")]
        BooguImagePipeline = 10,

        [Display(Name = "Chroma Pipeline", ShortName = "Chroma", Description = "Chroma is a Flux-derived text-to-image model focused on improving prompt understanding, image quality, and detailed visual composition.")]
        ChromaPipeline = 20,

        [Display(Name = "Ernie Pipeline", ShortName = "Ernie", Description = "Baidu's ERNIE-based image-generation models, built around strong multimodal understanding and natural-language instruction following. Designed to translate complex semantic descriptions into coherent visual compositions.")]
        ErniePipeline = 30,

        [Display(Name = "Fibo2 Pipeline", ShortName = "Fibo2", Description = "Fibo 2.0 is the next generation of Bria's FIBO family. For the first time, image editing and image generation live in a single unified model. It keeps the foundation that made FIBO the most controllable open image model: training on long, structured captions through the Visual GenAI Language (VGL).")]
        Fibo2Pipeline = 40,

        [Display(Name = "FLUX.1 Pipeline", ShortName = "FLUX.1", Description = "The FLUX.1 family uses a large flow-based architecture designed for strong visual quality, prompt adherence, and complex scene composition. It is particularly notable for its ability to follow detailed prompts and produce more convincing text and typography than many earlier diffusion models.")]
        FluxPipeline = 50,

        [Display(Name = "FLUX.2 Pipeline", ShortName = "FLUX.2", Description = "The next generation of the FLUX family, targeting higher-quality image synthesis, improved instruction following, and stronger control over complex visual compositions. Designed for demanding image-generation workflows where semantic accuracy and visual fidelity are important.")]
        Flux2Pipeline = 60,

        [Display(Name = "FLUX.2 Klein Pipeline", ShortName = "FLUX.2", Description = "A compact FLUX.2 variant designed to make the capabilities of the FLUX family more accessible with substantially lower computational requirements. Best suited to applications where generation speed, memory usage, and local inference efficiency are important.")]
        Flux2KleinPipeline = 70,

        [Display(Name = "FLUX.3 Klein Pipeline", ShortName = "FLUX.3", Description = "A compact FLUX.3 variant designed to make the capabilities of the FLUX family more accessible with substantially lower computational requirements. Best suited to applications where generation speed, memory usage, and local inference efficiency are important.")]
        Flux3KleinPipeline = 80,

        [Display(Name = "HiDream Pipeline", ShortName = "HiDream", Description = "HiDream-O1 is an 8B-parameter unified image-generation model designed for text-to-image generation, instruction-based editing, long-text rendering, subject-driven personalization, and storyboard generation. It uses a Pixel-level Unified Transformer architecture with native support for complex prompts, detailed compositions.")]
        HiDreamPipeline = 90,

        [Display(Name = "Ideogram4 Pipeline", ShortName = "Ideogram4", Description = "A model family particularly strong at generating images containing readable, correctly structured text. Well suited to posters, advertisements, logos, typography-heavy designs, and other graphic-design-oriented generations where text accuracy matters.")]
        IdeogramPipeline = 100,

        [Display(Name = "Iris Pipeline", ShortName = "Iris", Description = "The Iris pipeline uses a pixel-space generative model to produce high-resolution images directly from text prompts and serves as a versatile vision foundation for tasks such as depth estimation, image restoration, and upscaling without requiring a separate decoder")]
        IrisPipeline = 110,

        [Display(Name = "Krea2 Pipeline", ShortName = "Krea2", Description = "Krea's image-generation model family, oriented toward aesthetically strong, modern image generation. Designed with creative workflows in mind, particularly polished compositions, photorealistic imagery, and visually appealing outputs.")]
        Krea2Pipeline = 120,

        [Display(Name = "Latent Consistency Pipeline", ShortName = "LCM", Description = "Latent Consistency Models are designed to generate images in very few sampling steps rather than the many steps traditionally used by diffusion models. They prioritize speed and interactive generation while retaining reasonable image quality.")]
        LatentConsistencyPipeline = 130,

        [Display(Name = "Lens Pipeline", ShortName = "Lens", Description = "Microsoft's Lens is a compact 3.8-billion parameter text-to-image model designed for high-speed generation and precise prompt adherence. Built on a dual-stream Multimodal Diffusion Transformer (MMDiT), it bridges multi-layer text features from a large language model with a high-fidelity semantic VAE.")]
        LensPipeline = 140,

        [Display(Name = "LLaDA Image Pipeline", ShortName = "LLaDA", Description = "LLaDA-Image is a 6B text-to-image and instruction-guided editing model. The denoiser is a Lumina2/Z-Image-style NextDiT conditioned by a LLaDA2-MoE diffusion-LLM text encoder, and it reuses the Flux.2 VAE. Two checkpoints are published: a 50-step base model and LLaDA-Image-Turbo, a 4-step distilled model")]
        LladaImagePipeline = 150,

        [Display(Name = "LongCat Image Pipeline", ShortName = "LongCat", Description = "LongCat-Image, a pioneering open-source and bilingual (Chinese-English) foundation model for image generation, designed to address core challenges in multilingual text rendering, photorealism, deployment efficiency, and developer accessibility prevalent in current leading models.")]
        LongCatImagePipeline = 160,

        [Display(Name = "Mage-Flow Pipeline", ShortName = "Mage-Flow", Description = "Mage-Flow is a flow-based image-generation and editing model family with Base, Turbo and Edit variants, using a Qwen3-VL text encoder and its own VAE. The Turbo variant is distilled for 4-step generation.")]
        MageFlowPipeline = 170,

        [Display(Name = "Ming Image Pipeline", ShortName = "Ming", Description = "Ming-Image is a design-oriented text-to-image model from inclusionAI, conditioned by the Ling-mini language model and distilled for fast, few-step generation of posters, layouts and graphic-design imagery.")]
        MingImagePipeline = 180,

        [Display(Name = "MiniMax Image Pipeline", ShortName = "MiniMax", Description = "MiniMax-H3-Image is a state-of-the-art open-source model for image generation and editing from the MiniMax H3 family. It combines intelligent understanding of creative intent with the ability to build visual worlds: with precise instruction following, it develops a creative concept into concrete characters, scenes and atmosphere.")]
        MiniMaxImagePipeline = 190,

        [Display(Name = "MOSS Image Pipeline", ShortName = "MOSS", Description = "MOSS-Image is a text-to-image model family from OpenMOSS that supports natural-language prompts, tag sequences, and JSON layouts for controlling text placement and object arrangement.")]
        MossImagePipeline = 200,

        [Display(Name = "Nucleus Image Pipeline", ShortName = "Nucleus", Description = "Nucleus-Image is a 17B text-to-image diffusion transformer built on sparse mixture-of-experts layers, with only about 2B parameters active per step. It uses Qwen3-VL as its text encoder for strong prompt understanding.")]
        NucleusImagePipeline = 205,

        [Display(Name = "Ovis Image Pipeline", ShortName = "Ovis", Description = "Ovis-Image is a 7B text-to-image model built on the Ovis 2.5 multimodal backbone, designed specifically for high-quality text rendering in posters, banners, logos and UI mockups while remaining small enough for local inference.")]
        OvisImagePipeline = 210,

        [Display(Name = "P-H3 Image Pipeline", ShortName = "P-H3", Description = "P-H3-Image is Pruna's efficient image-generation and editing model built on the MiniMax H3 family, pairing a compact Qwen3-VL text encoder and connector with a few-step sampler for very high-resolution output.")]
        PH3ImagePipeline = 220,

        [Display(Name = "PixArt Pipeline", ShortName = "PixArt", Description = "PixArt-Alpha and PixArt-Sigma are efficient diffusion transformer text-to-image models that pair a T5 text encoder with a compact transformer, producing detailed high-resolution images with strong prompt adherence at a fraction of the size of later models.")]
        PixArtPipeline = 230,

        [Display(Name = "Qwen Image Pipeline", ShortName = "Qwen", Description = "Qwen's image-generation family, with particular emphasis on instruction following, complex compositions, and text rendering. It is well suited to tasks where the model needs to understand detailed natural-language instructions rather than simply reproduce a visual style.")]
        QwenImagePipeline = 240,

        [Display(Name = "SeFi Image Pipeline", ShortName = "SeFi", Description = "SeFi-Image is a family of compact 1B, 2B and 5B text-to-image models with Base, RL and Turbo variants, using a Qwen3-VL text encoder and the FLUX.2 VAE. Turbo variants generate in 4 steps.")]
        SeFiImagePipeline = 250,

        [Display(Name = "SenseNova Pipeline", ShortName = "SenseNova", Description = "SenseNova is a multimodal AI pipeline designed to improve the quality, reliability, and controllability of visual generation and editing through advances in model architecture, data, prompting, training, and post-processing.")]
        SenseNovaPipeline = 260,

        [Display(Name = "Stable-Diffusion 3 Pipeline", ShortName = "SD3", Description = "A newer Stable Diffusion architecture focused on stronger prompt comprehension, improved typography and text rendering, and better handling of complex compositions. Uses a substantially different architecture from earlier Stable Diffusion generations.")]
        StableDiffusion3Pipeline = 270,

        [Display(Name = "Stable-Diffusion Pipeline", ShortName = "SD", Description = "The original Stable Diffusion family, widely supported and highly customizable. Known for its large ecosystem of checkpoints, LoRAs, ControlNets, and community tooling, making it a versatile choice for general image generation and fine-tuned workflows.")]
        StableDiffusionPipeline = 280,

        [Display(Name = "Stable-Diffusion XL Pipeline", ShortName = "SDXL", Description = "A major evolution of Stable Diffusion with a larger architecture and improved text understanding, composition, and visual detail. Particularly well suited to high-resolution generation, realistic imagery, and complex prompts.")]
        StableDiffusionXLPipeline = 290,

        [Display(Name = "Z-Image Pipeline", ShortName = "Z-Image", Description = "Z-Image is Alibaba's efficient image-generation model built around a Scalable Single-Stream DiT architecture. It combines strong visual quality, prompt adherence, aesthetic diversity, and controllability, with Z-Image-Turbo providing an aggressively distilled 8-step variant optimized for very fast photorealistic generation and English/Chinese text rendering.")]
        ZImagePipeline = 300,


        // Video (10000 - 19999)
        [Display(Name = "HunyuanVideo Pipeline", ShortName = "HunyuanVideo", Description = "Tencent's HunyuanVideo 1.5 is a lightweight video-generation model for text-to-video and image-to-video, combining a Qwen2.5-VL text encoder with a glyph-aware ByT5 encoder for strong prompt adherence, coherent motion and in-video text rendering.")]
        HunyuanVideoPipeline = 10000,

        [Display(Name = "LTX-2 Pipeline", ShortName = "LTX-2", Description = "The next generation of LTX, extending the original architecture with improved video quality, motion, temporal consistency, and multimodal generation capabilities. Designed to provide significantly stronger results while retaining the efficiency that distinguishes the LTX family.")]
        LTX20Pipeline = 10010,

        [Display(Name = "MiniMax Video Pipeline", ShortName = "MiniMax", Description = "MiniMax's video-generation models are designed for high-quality text-to-video and image-to-video generation, with particular emphasis on realistic motion, detailed scenes, and cinematic output. Suitable for longer-form creative video generation.")]
        MiniMaxVideoPipeline = 10020,

        [Display(Name = "Wan Pipeline", ShortName = "Wan", Description = "A general-purpose video-generation family designed for high-quality text-to-video and image-to-video synthesis. Known for strong visual quality, relatively coherent motion, and broad applicability across cinematic and creative video-generation tasks.")]
        WanPipeline = 10030,


        // Audio (20000 - 29999)
        [Display(Name = "AceStep Pipeline", ShortName = "AceStep", Description = "An open music-generation model designed for controllable music synthesis from natural-language descriptions. Supports structured musical generation and is particularly useful for generating songs, instrumental pieces, and genre-specific compositions.")]
        AceStepPipeline = 20000,

        [Display(Name = "Canary Pipeline", ShortName = "Canary", Description = "NVIDIA's Canary Flash is a compact, fast speech recognition and translation model for English, German, Spanish and French, producing punctuated and capitalized transcripts.")]
        CanaryPipeline = 20010,

        [Display(Name = "Chatterbox Pipeline", ShortName = "Chatterbox", Description = "Resemble AI's Chatterbox Turbo is a fast, lightweight English text-to-speech model with a built-in default voice, designed for low-latency local speech synthesis.")]
        ChatterboxPipeline = 20020,

        [Display(Name = "Cohere Transcribe Pipeline", ShortName = "Cohere", Description = "Cohere Transcribe is an open automatic speech recognition model designed for accurate, multilingual transcription of long-form audio.")]
        CohereASRPipeline = 20030,

        [Display(Name = "Cohere Transcribe 2 Pipeline", ShortName = "Cohere-2", Description = "Cohere Transcribe 2.0 and its smaller Nano variant are multilingual speech recognition models for 14 languages with automatic language detection, producing punctuated transcripts and splitting long recordings automatically.")]
        CohereASR2Pipeline = 20035,

        [Display(Name = "Confucius Pipeline", ShortName = "Confucius", Description = "Confucius4 R2T2 is a NetEase Youdao speech recognition model that transcribes audio to text, run on the NPU with FastFlowLM.")]
        ConfuciusPipeline = 20038,

        [Display(Name = "CrisperWhisper Pipeline", ShortName = "CrisperWhisper", Description = "CrisperWhisper is a Whisper Large based speech recognition model tuned for verbatim transcription, capturing every spoken word including fillers, stutters and false starts. The language is selected explicitly rather than detected.")]
        CrisperWhisperPipeline = 20040,

        [Display(Name = "Fish Audio Pipeline", ShortName = "FishAudio", Description = "Fish Audio S2 Pro is an expressive text-to-speech model covering more than 80 languages with automatic language handling and inline prosody and emotion tags, generating speech with an automatic voice when no reference is supplied.")]
        FishAudioPipeline = 20050,

        [Display(Name = "GigaAM Pipeline", ShortName = "GigaAM", Description = "GigaAM Multilingual-v2 is a Conformer RNN-T speech recognition model for 21 languages, including Russian, English and the languages of Europe and Central Asia, with automatic language detection and low latency live transcription.")]
        GigaAMPipeline = 20053,

        [Display(Name = "GigaEdge TTS Pipeline", ShortName = "GigaEdge", Description = "GigaEdge TTS is a compact Russian text-to-speech model with a female and a male voice and its own Russian text preparation for numbers, dates, stress and homographs, small enough to run on the CPU.")]
        GigaEdgeTTSPipeline = 20056,

        [Display(Name = "Granite Speech Pipeline", ShortName = "Granite", Description = "IBM's Granite Speech 5.0 TurboCTC is a compact, very fast speech recognition model for English, French, German, Spanish, Portuguese, Italian and Japanese, producing punctuated and capitalized transcripts.")]
        GraniteSpeechPipeline = 20060,

        [Display(Name = "Granite Speech 2B Pipeline", ShortName = "Granite-2B", Description = "IBM's Granite Speech 5.0 2B is a multilingual speech recognition model that pairs a Conformer speech encoder with a Granite language-model decoder, transcribing English, French, German, Spanish, Portuguese and Japanese with punctuation and capitalization.")]
        GraniteSpeech2BPipeline = 20070,

        [Display(Name = "HeartMuLa Pipeline", ShortName = "HeartMuLa", Description = "HeartMuLa is an open music foundation model that generates complete songs with vocals from lyrics and a list of style tags, with controllable song structure and multilingual lyric support.")]
        HeartMuLaPipeline = 20080,

        [Display(Name = "Higgs Audio STT Pipeline", ShortName = "Higgs-STT", Description = "Boson AI's Higgs Audio v3 STT is an English speech-to-text model that pairs a Whisper Large v3 speech encoder with a Qwen language-model decoder for robust transcription.")]
        HiggsAudioSTTPipeline = 20090,

        [Display(Name = "Higgs Audio TTS Pipeline", ShortName = "Higgs-TTS", Description = "Boson AI's Higgs Audio v3 TTS is a conversational text-to-speech model for expressive speech across 100+ languages, with inline control over emotion, style, prosody, pauses and sound effects.")]
        HiggsAudioTTSPipeline = 20100,

        [Display(Name = "Libra TTS Pipeline", ShortName = "Libra", Description = "Libra-TTS is a multilingual text-to-speech model with eight built-in voices across 16 languages and a set of speaking styles such as calm, cheerful, whispering or documentary.")]
        LibraTTSPipeline = 20105,

        [Display(Name = "MagpieTTS Pipeline", ShortName = "Magpie", Description = "NVIDIA's MagpieTTS Multilingual is a compact text-to-speech model with a set of built-in speakers that can each speak any of the supported languages.")]
        MagpieTTSPipeline = 20110,

        [Display(Name = "MiniMax Audio Pipeline", ShortName = "MiniMax", Description = "MiniMax's audio-generation models cover expressive generative audio and music tasks, with an emphasis on high-quality output and natural musical structure. Suitable for creating music and other complex audio content from prompts.")]
        MiniMaxAudioPipeline = 20120,

        [Display(Name = "MOSS SoundEffect Pipeline", ShortName = "MOSS-SFX", Description = "MOSS-SoundEffect is an open text-to-sound-effect model that generates short, high-fidelity sound effects, ambiences and foley from natural-language descriptions.")]
        MossSoundEffectPipeline = 20130,

        [Display(Name = "MOSS Transcribe Pipeline", ShortName = "MOSS-TD", Description = "MOSS-Transcribe-Diarize jointly transcribes speech, labels who is speaking and timestamps each segment across 50+ languages, without requiring a language hint.")]
        MossTranscribePipeline = 20140,

        [Display(Name = "NeuTTS Pipeline", ShortName = "NeuTTS", Description = "Neuphonic's NeuTTS is an English text-to-speech model with a set of built-in speakers, built on a compact language-model backbone and designed for natural, expressive on-device speech.")]
        NeuTTSPipeline = 20150,

        [Display(Name = "OmniVoice Pipeline", ShortName = "OmniVoice", Description = "OmniVoice is a massively multilingual text-to-speech model covering hundreds of languages, generating speech with an automatic voice when no reference is supplied.")]
        OmniVoicePipeline = 20160,

        [Display(Name = "Parakeet Pipeline", ShortName = "Parakeet", Description = "NVIDIA's Parakeet-TDT is a fast, accurate automatic speech recognition model covering 25 European languages with automatic language detection. It transcribes spoken audio into punctuated text and is well suited to quick local speech-to-text workflows.")]
        ParakeetPipeline = 20170,

        [Display(Name = "Qwen3 ASR Pipeline", ShortName = "Qwen3-ASR", Description = "Alibaba's Qwen3-ASR is a multilingual automatic speech recognition model with automatic language detection, robust to noise, accents and singing, producing punctuated transcripts.")]
        Qwen3ASRPipeline = 20180,

        [Display(Name = "Qwen3 TTS Pipeline", ShortName = "Qwen3-TTS", Description = "Alibaba's Qwen3-TTS is a multilingual text-to-speech model family. The CustomVoice variant provides a set of packaged speakers with natural prosody across Chinese, English and other major languages.")]
        Qwen3TTSPipeline = 20190,

        [Display(Name = "Reverb TTS Pipeline", ShortName = "Reverb", Description = "Software Mansion's Reverb-TTS is a compact voice cloning text-to-speech model for English, German, French, Spanish, Italian, Polish and Portuguese, with 16 built-in voices that each speak their own language most naturally.")]
        ReverbTTSPipeline = 20195,

        [Display(Name = "SenseVoice Pipeline", ShortName = "SenseVoice", Description = "SenseVoice Small is a very fast multilingual speech recognition model with automatic language detection, strong on Chinese, Cantonese, English, Japanese and Korean and covering many other major languages.")]
        SenseVoicePipeline = 20200,

        [Display(Name = "Stable Audio Pipeline", ShortName = "StableAudio", Description = "Stability AI's Stable Audio family generates music and sound effects from text prompts, with variable-length output and audio-to-audio editing. Suitable for instrumental music, ambient soundscapes and short sound effects.")]
        StableAudioPipeline = 20210,

        [Display(Name = "Supertonic Pipeline", ShortName = "Supertonic", Description = "A lightweight text-to-speech model designed to convert text into natural-sounding speech efficiently. Focuses on practical local inference while providing expressive synthesized voices without requiring a large cloud-based speech service.")]
        SupertonicPipeline = 20220,

        [Display(Name = "Tiny Voca Pipeline", ShortName = "TinyVoca", Description = "tiny-voca is a 4.5M parameter English text-to-speech model with a male and a female voice and its own built-in phonemizer, small enough to run instantly on the CPU.")]
        TinyVocaPipeline = 20230,

        [Display(Name = "VibeVoice ASR Pipeline", ShortName = "VibeVoice-ASR", Description = "Microsoft's VibeVoice ASR is a long-form speech-to-text model that processes up to an hour of audio in a single pass, producing a structured transcript with speakers and timestamps across 50+ languages.")]
        VibeVoiceASRPipeline = 20240,

        [Display(Name = "VoxCPM Pipeline", ShortName = "VoxCPM", Description = "OpenBMB's VoxCPM2 is a tokenizer-free text-to-speech model with 48 kHz output covering 30 languages. A voice can be designed by starting the text with a description in parentheses, for example (A young woman, gentle and clear voice).")]
        VoxCPMPipeline = 20250,

        [Display(Name = "VoxMel Pipeline", ShortName = "VoxMel", Description = "VoxMel is a 0.6B English and Mandarin text-to-speech model that generates speech as a continuous autoregressive mel spectrogram, with the language following the input text.")]
        VoxMelPipeline = 20260,

        [Display(Name = "Voxtral Realtime Pipeline", ShortName = "Voxtral-Realtime", Description = "Mistral's Voxtral Mini 4B Realtime is a 13-language speech recognition model with a natively streaming audio encoder. It transcribes a live microphone word by word with low latency, and also transcribes audio files.")]
        VoxtralRealtimePipeline = 20265,

        [Display(Name = "Voxtral TTS Pipeline", ShortName = "Voxtral", Description = "Mistral's Voxtral TTS is a multilingual text-to-speech model with a set of built-in preset voices covering English and several European, Arabic and Hindi voices, producing natural, expressive speech.")]
        VoxtralTTSPipeline = 20270,

        [Display(Name = "Whisper Pipeline", ShortName = "Whisper", Description = "OpenAI's Whisper large-v3-turbo is a fast multilingual speech recognition model for 99 languages, robust to accents and background noise. The language of the audio is chosen, it is not detected automatically.")]
        WhisperPipeline = 20280,

        [Display(Name = "YuE Pipeline", ShortName = "YuE", Description = "YuE is an open lyrics-to-song model family that generates full songs with vocals and accompaniment from lyrics and a style prompt, using symbolic score planning followed by acoustic rendering.")]
        YuEPipeline = 20290,


        // Text (30000 - 39999)
        [Display(Name = "AutoText Pipeline", ShortName = "AutoText", Description = "A general-purpose text-processing pipeline that automatically selects or orchestrates the appropriate text-generation capabilities for a requested operation. Intended as a higher-level abstraction for applications that should not need to know which underlying language model performs the task.")]
        AutoTextPipeline = 30000,

        [Display(Name = "Gemma4 Pipeline", ShortName = "Gemma4", Description = "Gemma 4 is Google's latest open model family designed for efficient, high-quality text and multimodal generation. It provides strong instruction following, reasoning, coding, and general-purpose language capabilities while offering model sizes suitable for both local and resource-constrained inference.")]
        Gemma4Pipeline = 30010,

        [Display(Name = "gpt-oss Pipeline", ShortName = "gpt-oss", Description = "gpt-oss is OpenAI's open-weight reasoning model family, built for agentic tasks with adjustable reasoning effort and tool calling. The 20B model runs on a single consumer GPU, while the 120B model targets high-memory systems.")]
        GptOssPipeline = 30011,

        [Display(Name = "Granite4 Pipeline", ShortName = "Granite4", Description = "Granite 4 is IBM's open enterprise language model family, with built-in step-by-step reasoning that can be switched off, tool calling and a long context window, in sizes from small on-device models to larger general-purpose ones.")]
        Granite4Pipeline = 30012,

        [Display(Name = "Inkling2 Pipeline", ShortName = "Inkling2", Description = "Inkling 2 is Thinking Machines' multimodal model family. Inkling 2 Mini is a mixture-of-experts model whose middle layers run several times per token, with image input, adjustable thinking effort, tool calling and a very long native context window.")]
        Inkling2Pipeline = 30013,

        [Display(Name = "LFM3 Pipeline", ShortName = "LFM3", Description = "LFM3 is Liquid AI's third-generation family of small, fast language models designed for on-device use, with reasoning, tool calling and a vision-language variant that accepts image input.")]
        LFM3Pipeline = 30014,

        [Display(Name = "Mistral4 Pipeline", ShortName = "Mistral4", Description = "Mistral Small 4 is Mistral AI's large mixture-of-experts model with image input, optional step-by-step reasoning, tool calling and a long context window, suited to conversational AI, analysis and agentic applications on high-memory systems.")]
        Mistral4Pipeline = 30015,

        [Display(Name = "Muse Pipeline", ShortName = "Muse", Description = "Muse Glimmer is Meta's open model distilled from Muse Spark for agentic tasks on consumer hardware, combining multi-step reasoning with adjustable strength, tool calling and image understanding.")]
        MusePipeline = 30016,

        [Display(Name = "Nemotron3 Pipeline", ShortName = "Nemotron3", Description = "Nemotron 3.5 is NVIDIA's open family of hybrid Mamba-Transformer mixture-of-experts models for reasoning and agentic work, with switchable thinking and tool calling. The Bolt models add image input.")]
        Nemotron3Pipeline = 30017,

        [Display(Name = "Qwen3 Pipeline", ShortName = "Qwen3", Description = "Qwen3 is Alibaba's next-generation open-weight language model family, designed for strong reasoning, instruction following, coding, multilingual understanding, and general-purpose text generation. It supports both efficient everyday tasks and more complex reasoning workflows, making it suitable for conversational AI, analysis, coding, and agentic applications.")]
        Qwen3Pipeline = 30020,

        [Display(Name = "Qwen4 Pipeline", ShortName = "Qwen4", Description = "Qwen4 is Alibaba's fourth-generation open-weight language model family, a hybrid mixture-of-experts design with image input, adjustable reasoning effort, tool calling and a very long native context window. It is suited to conversational AI, analysis, coding and agentic applications.")]
        Qwen4Pipeline = 30030,


        // Other (40000 - 49999)
        [Display(Name = "Extract Pipeline", ShortName = "Extract", Description = "General-purpose feature extraction pipeline for extracting useful representations, embeddings, metadata, or other features from supported inputs.")]
        ExtractPipeline = 40000,

        [Display(Name = "Interpolation Pipeline", ShortName = "Interpolation", Description = "Video frame interpolation pipeline that generates in-between frames to raise the frame rate of a video for smoother motion.")]
        InterpolationPipeline = 40010,

        [Display(Name = "Kandinsky ImageSR Pipeline", ShortName = "KandinskyImageSR", Description = "Kandinsky ImageSR is a one-step diffusion image super-resolution model that upscales an image by 2x or 4x, restoring fine detail and texture tile by tile.")]
        KandinskyImageSRPipeline = 40015,

        [Display(Name = "RelayVSR Pipeline", ShortName = "RelayVSR", Description = "RelayVSR is a diffusion video super-resolution model that upscales a whole video by 2x or 4x, using a window of reference frames to keep detail consistent across the video.")]
        RelayVSRPipeline = 40020,

        [Display(Name = "SeedVR2 Pipeline", ShortName = "SeedVR2", Description = "SeedVR2 is a one-step diffusion video restoration and upscaling model that increases the resolution of a whole video while keeping detail consistent from frame to frame, processing frames in temporal chunks.")]
        SeedVR2Pipeline = 40030,

        [Display(Name = "Upscale Pipeline", ShortName = "Upscale", Description = "General-purpose image upscaling pipeline designed to increase resolution and enhance visual detail while preserving the original image content.")]
        UpscalePipeline = 40040,
    }

    public enum ProcessType
    {
        // Image
        [Display(Name = "TextToImage", ShortName = "T2I", Description = "Generates a brand new synthetic image completely from scratch based on a text prompt.")]
        TextToImage = 0,

        [Display(Name = "ImageToImage", ShortName = "I2I", Description = "Alters a source image changing its style, textures, or composition based on a guiding text prompt.")]
        ImageToImage = 1,

        [Display(Name = "ImageEdit", ShortName = "IE", Description = "Applies localized or structural modifications to an existing image using instruction-based editing commands.")]
        ImageEdit = 2,

        [Display(Name = "ImageInpaint", ShortName = "INP", Description = "Modifies or restores specific, masked areas within an image while preserving the surrounding context.")]
        ImageInpaint = 3,

        [Display(Name = "ControlNet Image", ShortName = "CN", Description = "Applies rigid spatial conditioning (like edge maps, poses, or depth) onto a text-to-image generation process.")]
        ImageControlNet = 4,

        [Display(Name = "ControlNet ImageToImage", ShortName = "I2I+CN", Description = "Combines a source image with an explicit spatial guide map to tightly control composition and style concurrently.")]
        ImageToImageControlNet = 5,


        // Video
        [Display(Name = "TextToVideo", ShortName = "T2V", Description = "Synthesizes fluid, moving video frames from scratch using a conceptual text prompt.")]
        TextToVideo = 300,

        [Display(Name = "ImageToVideo", ShortName = "I2V", Description = "Animates a single, static source image into a moving video clip while maintaining character or object consistency.")]
        ImageToVideo = 301,

        [Display(Name = "VideoToVideo", ShortName = "V2V", Description = "Translates a source video into a different style or texture while tracking the underlying motion structures.")]
        VideoToVideo = 302,

        [Display(Name = "MediaToVideo", ShortName = "M2V", Description = "Generates a video guided by multiple reference images, videos and audio clips.")]
        MediaToVideo = 303,


        // Audio
        [Display(Name = "TextToAudio", ShortName = "T2A", Description = "Converts written text into spoken voice synthesis, realistic sound effects, or continuous music tracks.")]
        TextToAudio = 400,

        [Display(Name = "AudioToText", ShortName = "A2T", Description = "Transcribes incoming spoken speech or environmental audio signals into formatted, written text.")]
        AudioToText = 500,


        // Text
        [Display(Name = "TextToText", ShortName = "T2T", Description = "")]
        TextToText = 800,

        [Display(Name = "ImageToText", ShortName = "I2T", Description = "")]
        ImageToText = 801
    }

    public enum MemoryModeType
    {
        Device = 0,
        OffloadCPU = 1,
        OffloadModel = 2,
        Balanced = 3
    }

    public enum SamplerType
    {
        [Display(Name = "Euler")]
        Euler = 0,

        [Display(Name = "Euler Ancestral")]
        EulerAncestral = 1,

        [Display(Name = "Heun")]
        Heun = 2,

        [Display(Name = "DPM2")]
        DPM2 = 3,

        [Display(Name = "DPM++ 2S Ancestral")]
        DPMPlusPlus2SAncestral = 4,

        [Display(Name = "DPM++ 2M")]
        DPMPlusPlus2M = 5,

        [Display(Name = "DPM++ 2M v2")]
        DPMPlusPlus2Mv2 = 6,

        [Display(Name = "IPNDM")]
        IPNDM = 7,

        [Display(Name = "IPNDM-V")]
        IPNDMV = 8,

        [Display(Name = "LCM")]
        LCM = 9,

        [Display(Name = "DDIM")]
        DDIM = 10,

        [Display(Name = "TCD")]
        TCD = 11,

        [Display(Name = "Residual Multistep")]
        ResidualMultistep = 12,

        [Display(Name = "Residual 2S")]
        Residual2S = 13,

        [Display(Name = "ER-SDE")]
        ERSDE = 14,

        [Display(Name = "Euler CFG++")]
        EulerCFGPP = 15,

        [Display(Name = "Euler Ancestral CFG++")]
        EulerAncestralCFGPP = 16,

        [Display(Name = "Euler GE")]
        EulerGE = 17,

        [Display(Name = "DPM++ 2M SDE")]
        DPMPlusPlus2MSDE = 18,

        [Display(Name = "DPM++ 2M SDE BT")]
        DPMPlusPlus2MSDEBT = 19,

        [Display(Name = "LMS")]
        LMS = 20,
    }


    public enum SchedulerType
    {
        [Display(Name = "Default")]
        Default = 0,

        [Display(Name = "Discrete")]
        Discrete = 1,

        [Display(Name = "Karras")]
        Karras = 3,

        [Display(Name = "Exponential")]
        Exponential = 4,

        [Display(Name = "AYS")]
        AYS = 5,

        [Display(Name = "GITS")]
        GITS = 6,

        [Display(Name = "SGMUniform")]
        SGMUniform = 7,

        [Display(Name = "Simple")]
        Simple = 8,

        [Display(Name = "Smoothstep")]
        Smoothstep = 9,

        [Display(Name = "KLOptimal")]
        KLOptimal = 10,

        [Display(Name = "LCM")]
        LCM = 11,

        [Display(Name = "BongTangent")]
        BongTangent = 12,

        [Display(Name = "LTX2")]
        LTX2 = 13,

        [Display(Name = "LogitNormal")]
        LogitNormal = 14,

        [Display(Name = "Flux")]
        Flux = 15,

        [Display(Name = "Flux2")]
        Flux2 = 16,

        [Display(Name = "Beta")]
        Beta = 17,

        [Display(Name = "LLADA")]
        LLADA = 18,
    }


    public enum LanguageType
    {
        [Display(Name = "None", ShortName = "")]
        None = 0,

        [Display(Name = "Auto", ShortName = "en")]
        Auto = 1,

        [Display(Name = "Afrikaans", ShortName = "af")]
        Afrikaans = 2,

        [Display(Name = "Albanian", ShortName = "sq")]
        Albanian = 3,

        [Display(Name = "Amharic", ShortName = "am")]
        Amharic = 4,

        [Display(Name = "Arabic", ShortName = "ar")]
        Arabic = 5,

        [Display(Name = "Armenian", ShortName = "hy")]
        Armenian = 6,

        [Display(Name = "Assamese", ShortName = "as")]
        Assamese = 7,

        [Display(Name = "Azerbaijani", ShortName = "az")]
        Azerbaijani = 8,

        [Display(Name = "Bashkir", ShortName = "ba")]
        Bashkir = 9,

        [Display(Name = "Basque", ShortName = "eu")]
        Basque = 10,

        [Display(Name = "Belarusian", ShortName = "be")]
        Belarusian = 11,

        [Display(Name = "Bengali", ShortName = "bn")]
        Bengali = 12,

        [Display(Name = "Bosnian", ShortName = "bs")]
        Bosnian = 13,

        [Display(Name = "Breton", ShortName = "br")]
        Breton = 14,

        [Display(Name = "Bulgarian", ShortName = "bg")]
        Bulgarian = 15,

        [Display(Name = "Burmese", ShortName = "my")]
        Burmese = 16,

        [Display(Name = "Catalan", ShortName = "ca")]
        Catalan = 17,

        [Display(Name = "Chinese", ShortName = "zh")]
        Chinese = 18,

        [Display(Name = "Croatian", ShortName = "hr")]
        Croatian = 19,

        [Display(Name = "Czech", ShortName = "cs")]
        Czech = 20,

        [Display(Name = "Danish", ShortName = "da")]
        Danish = 21,

        [Display(Name = "Dutch", ShortName = "nl")]
        Dutch = 22,

        [Display(Name = "English", ShortName = "en")]
        English = 23,

        [Display(Name = "Estonian", ShortName = "et")]
        Estonian = 24,

        [Display(Name = "Faroese", ShortName = "fo")]
        Faroese = 25,

        [Display(Name = "Finnish", ShortName = "fi")]
        Finnish = 26,

        [Display(Name = "French", ShortName = "fr")]
        French = 27,

        [Display(Name = "Galician", ShortName = "gl")]
        Galician = 28,

        [Display(Name = "Georgian", ShortName = "ka")]
        Georgian = 29,

        [Display(Name = "German", ShortName = "de")]
        German = 30,

        [Display(Name = "Greek", ShortName = "el")]
        Greek = 31,

        [Display(Name = "Gujarati", ShortName = "gu")]
        Gujarati = 32,

        [Display(Name = "Haitian", ShortName = "ht")]
        Haitian = 33,

        [Display(Name = "Hausa", ShortName = "ha")]
        Hausa = 34,

        [Display(Name = "Hawaiian", ShortName = "haw")]
        Hawaiian = 35,

        [Display(Name = "Hebrew", ShortName = "he")]
        Hebrew = 36,

        [Display(Name = "Hindi", ShortName = "hi")]
        Hindi = 37,

        [Display(Name = "Hungarian", ShortName = "hu")]
        Hungarian = 38,

        [Display(Name = "Icelandic", ShortName = "is")]
        Icelandic = 39,

        [Display(Name = "Indonesian", ShortName = "id")]
        Indonesian = 40,

        [Display(Name = "Italian", ShortName = "it")]
        Italian = 41,

        [Display(Name = "Japanese", ShortName = "ja")]
        Japanese = 42,

        [Display(Name = "Javanese", ShortName = "jw")]
        Javanese = 43,

        [Display(Name = "Kannada", ShortName = "kn")]
        Kannada = 44,

        [Display(Name = "Kazakh", ShortName = "kk")]
        Kazakh = 45,

        [Display(Name = "Khmer", ShortName = "km")]
        Khmer = 46,

        [Display(Name = "Korean", ShortName = "ko")]
        Korean = 47,

        [Display(Name = "Lao", ShortName = "lo")]
        Lao = 48,

        [Display(Name = "Latin", ShortName = "la")]
        Latin = 49,

        [Display(Name = "Latvian", ShortName = "lv")]
        Latvian = 50,

        [Display(Name = "Lingala", ShortName = "ln")]
        Lingala = 51,

        [Display(Name = "Lithuanian", ShortName = "lt")]
        Lithuanian = 52,

        [Display(Name = "Luxembourgish", ShortName = "lb")]
        Luxembourgish = 53,

        [Display(Name = "Macedonian", ShortName = "mk")]
        Macedonian = 54,

        [Display(Name = "Malagasy", ShortName = "mg")]
        Malagasy = 55,

        [Display(Name = "Malay", ShortName = "ms")]
        Malay = 56,

        [Display(Name = "Malayalam", ShortName = "ml")]
        Malayalam = 57,

        [Display(Name = "Maltese", ShortName = "mt")]
        Maltese = 58,

        [Display(Name = "Maori", ShortName = "mi")]
        Maori = 59,

        [Display(Name = "Marathi", ShortName = "mr")]
        Marathi = 60,

        [Display(Name = "Mongolian", ShortName = "mn")]
        Mongolian = 61,

        [Display(Name = "Nepali", ShortName = "ne")]
        Nepali = 62,

        [Display(Name = "Norwegian", ShortName = "no")]
        Norwegian = 63,

        [Display(Name = "Norwegian Nynorsk", ShortName = "nn")]
        NorwegianNynorsk = 64,

        [Display(Name = "Occitan", ShortName = "oc")]
        Occitan = 65,

        [Display(Name = "Persian", ShortName = "fa")]
        Persian = 66,

        [Display(Name = "Polish", ShortName = "pl")]
        Polish = 67,

        [Display(Name = "Portuguese", ShortName = "pt")]
        Portuguese = 68,

        [Display(Name = "Punjabi", ShortName = "pa")]
        Punjabi = 69,

        [Display(Name = "Romanian", ShortName = "ro")]
        Romanian = 70,

        [Display(Name = "Russian", ShortName = "ru")]
        Russian = 71,

        [Display(Name = "Sanskrit", ShortName = "sa")]
        Sanskrit = 72,

        [Display(Name = "Serbian", ShortName = "sr")]
        Serbian = 73,

        [Display(Name = "Shona", ShortName = "sn")]
        Shona = 74,

        [Display(Name = "Sindhi", ShortName = "sd")]
        Sindhi = 75,

        [Display(Name = "Sinhala", ShortName = "si")]
        Sinhala = 76,

        [Display(Name = "Slovak", ShortName = "sk")]
        Slovak = 77,

        [Display(Name = "Slovenian", ShortName = "sl")]
        Slovenian = 78,

        [Display(Name = "Somali", ShortName = "so")]
        Somali = 79,

        [Display(Name = "Spanish", ShortName = "es")]
        Spanish = 80,

        [Display(Name = "Sundanese", ShortName = "su")]
        Sundanese = 81,

        [Display(Name = "Swahili", ShortName = "sw")]
        Swahili = 82,

        [Display(Name = "Swedish", ShortName = "sv")]
        Swedish = 83,

        [Display(Name = "Tagalog", ShortName = "tl")]
        Tagalog = 84,

        [Display(Name = "Tajik", ShortName = "tg")]
        Tajik = 85,

        [Display(Name = "Tamil", ShortName = "ta")]
        Tamil = 86,

        [Display(Name = "Tatar", ShortName = "tt")]
        Tatar = 87,

        [Display(Name = "Telugu", ShortName = "te")]
        Telugu = 88,

        [Display(Name = "Thai", ShortName = "th")]
        Thai = 89,

        [Display(Name = "Tibetan", ShortName = "bo")]
        Tibetan = 90,

        [Display(Name = "Turkish", ShortName = "tr")]
        Turkish = 91,

        [Display(Name = "Turkmen", ShortName = "tk")]
        Turkmen = 92,

        [Display(Name = "Ukrainian", ShortName = "uk")]
        Ukrainian = 93,

        [Display(Name = "Urdu", ShortName = "ur")]
        Urdu = 94,

        [Display(Name = "Uzbek", ShortName = "uz")]
        Uzbek = 95,

        [Display(Name = "Vietnamese", ShortName = "vi")]
        Vietnamese = 96,

        [Display(Name = "Welsh", ShortName = "cy")]
        Welsh = 97,

        [Display(Name = "Yiddish", ShortName = "yi")]
        Yiddish = 98,

        [Display(Name = "Yoruba", ShortName = "yo")]
        Yoruba = 99
    }


    public enum ConversationRole
    {
        User = 0,
        System = 1,
        Assistant = 2,
        Tool = 3
    }


    public enum CacheType
    {
        Dynamic = 0,
        DynamicOffload = 1,
        Static = 2,
        StaticOffload = 3,
        Quantized = 4,
        Disabled = 100,
    }


    public enum LatentUpscale
    {
        [Display(Name = "None")]
        None,

        [Display(Name = "Model")]
        Model,

        [Display(Name = "Latent")]
        Latent,

        [Display(Name = "Latent (nearest)")]
        LatentNearest,

        [Display(Name = "Latent (nearest-exact)")]
        LatentNearestExact,

        [Display(Name = "Latent (antialiased)")]
        LatentAntialiased,

        [Display(Name = "Latent (bicubic)")]
        LatentBicubic,

        [Display(Name = "Latent (bicubic antialiased)")]
        LatentBicubicAntialiased,

        [Display(Name = "Lanczos")]
        Lanczos,

        [Display(Name = "Nearest")]
        Nearest
    }


    public enum DiffusionCacheType
    {
        [Display(Name = "Disabled")]
        Disabled = 0,

        [Display(Name = "EasyCache (DiT)")]
        EasyCache = 1,

        [Display(Name = "UCache (UNet)")]
        UCache = 2,

        [Display(Name = "DBCache (DiT)")]
        DBCache = 3,

        [Display(Name = "TaylorSeer (DiT)")]
        TaylorSeer = 4,

        [Display(Name = "Cache-DiT (DiT)")]
        CacheDit = 5,

        [Display(Name = "Spectrum")]
        Spectrum = 6
    }


    public enum AutoOption
    {
        [Display(Name = "Auto", ShortName = "auto")]
        Auto = 0,

        [Display(Name = "Enabled", ShortName = "on")]
        Enabled = 1,

        [Display(Name = "Disabled", ShortName = "off")]
        Disabled = 2
    }

    public enum ExtractType
    {
        Default = 0,
        Background = 1,
        Pose = 2,
        Interpolation = 3,
        Segment = 4
    }

    public enum ControlNetType
    {
        [Display(Name = "None", Description = "No control type, for ControlNets trained on a single kind of control image.")]
        None = 0,

        [Display(Name = "OpenPose", Description = "Pose skeleton images.")]
        OpenPose = 1,

        [Display(Name = "Depth", Description = "Depth maps.")]
        Depth = 2,

        [Display(Name = "Scribble / SoftEdge", Description = "Scribbles and soft edge maps such as HED, PiDi and TEED.")]
        Scribble = 3,

        [Display(Name = "Canny / Lineart", Description = "Canny edges, line art and MLSD line maps.")]
        Canny = 4,

        [Display(Name = "Normal", Description = "Surface normal maps.")]
        Normal = 5,

        [Display(Name = "Segment", Description = "Segmentation maps.")]
        Segment = 6,

        [Display(Name = "Tile", Description = "Blurred or low resolution images to add detail to.")]
        Tile = 7,

        [Display(Name = "Repaint", Description = "Images with a blacked out area to repaint or outpaint.")]
        Repaint = 8
    }

    public enum BackgroundMode
    {
        MaskBackground = 0,
        MaskForeground = 1,
        RemoveBackground = 10,
        RemoveForeground = 11
    }
}
