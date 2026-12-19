using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TensorStack.Common;
using FastFlowLMCommon = TensorStack.FastFlowLM.Common;

namespace Amuse.Host.FastFlowLM
{
    /// <summary>
    /// Maps the host's requests to the FastFlowLM pipeline's options: the model and component folders, and the image, song,
    /// video and transcription options.
    /// </summary>
    internal static class Extensions
    {
        /// <summary>
        /// Creates the model load options. A checkpoint with a Transformer is a diffusion (or speech) model: the Transformer is
        /// the model folder and every other part of the checkpoint (its shared text encoder, VAE, ...) is a component folder the
        /// model's weight files are also looked for in. Otherwise it is a language model, loaded from its TextEncoder (TextModel).
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        internal static FastFlowLMCommon.FastFlowLMOptions CreateLoadOptions(this PipelineLoadOptions pipelineOptions)
        {
            var checkpoint = pipelineOptions.CheckpointConfig;
            var diffusionModelPath = checkpoint?.Transformer;
            var languageModelPath = string.IsNullOrEmpty(diffusionModelPath) ? checkpoint?.TextEncoder : null;
            var modelPath = string.IsNullOrEmpty(diffusionModelPath) ? languageModelPath : diffusionModelPath;
            if (string.IsNullOrEmpty(modelPath))
                throw new Exception("Checkpoint does not contain a model path (TextModel or Transformer).");

            var executionOptions = pipelineOptions.ExecutionOptions ?? new ExecutionOptions();
            var options = new FastFlowLMCommon.FastFlowLMOptions
            {
                ModelPath = modelPath,
                ComponentPaths = string.IsNullOrEmpty(diffusionModelPath) ? [] : GetComponentPaths(checkpoint, diffusionModelPath),
                IsLowMemory = pipelineOptions.MemoryMode is MemoryModeType.OffloadCPU or MemoryModeType.OffloadModel,
                ContextSize = executionOptions.ContextSize,
                InitialContextSize = executionOptions.InitialContextSize,
                ContextGrowthSize = executionOptions.ContextGrowthSize
            };
            if (!string.IsNullOrEmpty(languageModelPath))
                options.Template = pipelineOptions.GetPromptTemplate();

            return options;
        }


        /// <summary>
        /// Gets the component folders of a diffusion checkpoint: the folder of every part that is set other than the Transformer
        /// (a file maps to its folder), in checkpoint order, without the model folder and without duplicates.
        /// </summary>
        /// <param name="checkpoint">The checkpoint.</param>
        /// <param name="modelPath">The model path, the Transformer.</param>
        private static string[] GetComponentPaths(CheckpointConfig checkpoint, string modelPath)
        {
            var parts = new[]
            {
                checkpoint.Compute,
                checkpoint.Tokenizer,
                checkpoint.TextEncoder,
                checkpoint.TextEncoder2,
                checkpoint.TextEncoder3,
                checkpoint.Unet,
                checkpoint.Transformer2,
                checkpoint.Vae,
                checkpoint.AudioVae,
                checkpoint.Vocoder,
                checkpoint.Connectors,
                checkpoint.LatentUpsampler,
                checkpoint.LatentUpsamplerTemporal,
                checkpoint.ConditionEncoder,
                checkpoint.AudioTokenizer,
                checkpoint.AudioDetokenizer
            };

            var modelDirectory = GetFolder(modelPath);
            var folders = new List<string>();
            foreach (var part in parts.Where(x => !string.IsNullOrEmpty(x)))
            {
                var folder = GetFolder(part);
                if (string.Equals(folder, modelDirectory, StringComparison.OrdinalIgnoreCase) || folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
                    continue;

                folders.Add(folder);
            }
            return [.. folders];
        }


        /// <summary>
        /// Gets the folder of a checkpoint part: the path itself when it is a folder, else the folder of the file.
        /// </summary>
        /// <param name="path">The path of the part.</param>
        private static string GetFolder(string path)
        {
            var fullPath = Path.GetFullPath(path);
            var folder = Directory.Exists(fullPath) ? fullPath : Path.GetDirectoryName(fullPath);
            return folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }


        /// <summary>
        /// Creates the image options of an image request: an edit takes the input images as its references, an image to image
        /// starts from the first input image, an inpaint from the first with the second as its mask and an outpaint from the first
        /// alone (the <see cref="ImageEditGenerator"/> makes the inpaint or outpaint of them).
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="pipelineOptions">The pipeline options.</param>
        /// <param name="logger">The logger, for samplers and schedulers StrixFlow does not have.</param>
        internal static FastFlowLMCommon.GenerateImageOptions CreateImageOptions(this GenerateImageOptions options, PipelineLoadOptions pipelineOptions, ILogger logger)
        {
            var isEdit = pipelineOptions.ProcessType == ProcessType.ImageEdit;
            var isImageToImage = pipelineOptions.ProcessType == ProcessType.ImageToImage;
            var isInpaint = pipelineOptions.ProcessType == ProcessType.ImageInpaint;
            if ((isEdit || isImageToImage || isInpaint) && options.InputImages.IsNullOrEmpty())
                throw new Exception("Input image is required to edit an image.");

            return new FastFlowLMCommon.GenerateImageOptions
            {
                Prompt = options.Prompt,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = Math.Max(0, options.GuidanceScale),
                Sampler = GetSampler(options.SamplerOptions, logger),
                Scheduler = GetScheduler(options.SamplerOptions, logger),
                Width = options.Width,
                Height = options.Height,
                Steps = options.Steps,
                Seed = options.Seed,
                InputImages = isEdit ? options.InputImages : null,
                StartImage = isImageToImage || isInpaint ? options.InputImages[0] : null,
                MaskImage = isInpaint && options.InputImages.Count > 1 ? options.InputImages[1] : null,
                Strength = options.Strength,
                Loras = GetLoraOptions(pipelineOptions.LoraAdapters, options.LoraOptions)
            };
        }


        /// <summary>
        /// Creates the audio options of a song request: the prompt is the caption, the second prompt the lyrics.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="pipelineOptions">The pipeline options.</param>
        internal static FastFlowLMCommon.GenerateAudioOptions CreateAudioOptions(this GenerateAudioOptions options, PipelineLoadOptions pipelineOptions)
        {
            return new FastFlowLMCommon.GenerateAudioOptions
            {
                Prompt = options.Prompt,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = Math.Max(0, options.GuidanceScale),
                Lyrics = options.Prompt2,
                Language = options.Language == LanguageType.None || options.Language == LanguageType.Auto ? default : options.Language.GetShortName(),
                Duration = options.Duration,
                Bpm = options.Bpm,
                Keyscale = options.Keyscale,
                TimeSignature = options.TimeSignature,
                Steps = options.Steps,
                Seed = options.Seed,
                Loras = GetLoraOptions(pipelineOptions.LoraAdapters, options.LoraOptions)
            };
        }


        /// <summary>
        /// Creates the video options of a video request.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="pipelineOptions">The pipeline options.</param>
        /// <param name="logger">The logger, for samplers and schedulers StrixFlow does not have.</param>
        internal static FastFlowLMCommon.GenerateVideoOptions CreateVideoOptions(this GenerateVideoOptions options, PipelineLoadOptions pipelineOptions, ILogger logger)
        {
            return new FastFlowLMCommon.GenerateVideoOptions
            {
                Prompt = options.Prompt,
                NegativePrompt = options.NegativePrompt,
                GuidanceScale = Math.Max(0, options.GuidanceScale),
                Sampler = GetSampler(options.SamplerOptions, logger),
                Scheduler = GetScheduler(options.SamplerOptions, logger),
                Width = options.Width,
                Height = options.Height,
                Frames = options.Frames,
                FrameRate = options.FrameRate,
                Steps = options.Steps,
                Seed = options.Seed,
                Loras = GetLoraOptions(pipelineOptions.LoraAdapters, options.LoraOptions)
            };
        }


        /// <summary>
        /// Gets the sampler: Euler is the model's own, the samplers StrixFlow does not have fall back to it.
        /// </summary>
        /// <param name="options">The sampler options, null for the model's.</param>
        /// <param name="logger">The logger.</param>
        private static FastFlowLMCommon.SamplerType GetSampler(SamplerOptions options, ILogger logger)
        {
            var sampler = options?.Sampler ?? SamplerType.Euler;
            switch (sampler)
            {
                case SamplerType.Euler:
                    return FastFlowLMCommon.SamplerType.Default;
                case SamplerType.DDIM:
                    return FastFlowLMCommon.SamplerType.Euler;
                case SamplerType.EulerAncestral:
                    return FastFlowLMCommon.SamplerType.EulerAncestral;
                case SamplerType.Heun:
                    return FastFlowLMCommon.SamplerType.Heun;
                case SamplerType.DPM2:
                    return FastFlowLMCommon.SamplerType.DPM2;
                case SamplerType.DPMPlusPlus2SAncestral:
                    return FastFlowLMCommon.SamplerType.DPMPlusPlus2SAncestral;
                case SamplerType.DPMPlusPlus2M:
                    return FastFlowLMCommon.SamplerType.DPMPlusPlus2M;
                case SamplerType.DPMPlusPlus2Mv2:
                    return FastFlowLMCommon.SamplerType.DPMPlusPlus2Mv2;
                case SamplerType.IPNDM:
                    return FastFlowLMCommon.SamplerType.IPNDM;
                case SamplerType.IPNDMV:
                    return FastFlowLMCommon.SamplerType.IPNDMV;
                case SamplerType.LCM:
                    return FastFlowLMCommon.SamplerType.LCM;
                case SamplerType.TCD:
                    return FastFlowLMCommon.SamplerType.TCD;
                case SamplerType.ResidualMultistep:
                    return FastFlowLMCommon.SamplerType.ResidualMultistep;
                case SamplerType.Residual2S:
                    return FastFlowLMCommon.SamplerType.Residual2S;
                case SamplerType.ERSDE:
                    return FastFlowLMCommon.SamplerType.ERSDE;
                case SamplerType.EulerCFGPP:
                    return FastFlowLMCommon.SamplerType.EulerCFGPP;
                case SamplerType.EulerAncestralCFGPP:
                    return FastFlowLMCommon.SamplerType.EulerAncestralCFGPP;
                case SamplerType.EulerGE:
                    return FastFlowLMCommon.SamplerType.EulerGE;
                case SamplerType.DPMPlusPlus2MSDE:
                    return FastFlowLMCommon.SamplerType.DPMPlusPlus2MSDE;
                case SamplerType.DPMPlusPlus2MSDEBT:
                    return FastFlowLMCommon.SamplerType.DPMPlusPlus2MSDEBT;
                case SamplerType.LMS:
                    return FastFlowLMCommon.SamplerType.LMS;
                default:
                    logger?.LogWarning("[AmuseHost] [FastFlowLM] The sampler {Sampler} is not supported by StrixFlow, using Euler.", sampler);
                    return FastFlowLMCommon.SamplerType.Default;
            }
        }


        /// <summary>
        /// Gets the scheduler: the schedulers StrixFlow does not have fall back to the model's own.
        /// </summary>
        /// <param name="options">The sampler options, null for the model's.</param>
        /// <param name="logger">The logger.</param>
        private static FastFlowLMCommon.SchedulerType GetScheduler(SamplerOptions options, ILogger logger)
        {
            var scheduler = options?.Scheduler ?? SchedulerType.Default;
            switch (scheduler)
            {
                case SchedulerType.Default:
                case SchedulerType.LTX2:
                case SchedulerType.LogitNormal:
                case SchedulerType.Flux:
                case SchedulerType.Flux2:
                    return FastFlowLMCommon.SchedulerType.Default;
                case SchedulerType.Discrete:
                    return FastFlowLMCommon.SchedulerType.Discrete;
                case SchedulerType.Karras:
                    return FastFlowLMCommon.SchedulerType.Karras;
                case SchedulerType.Exponential:
                    return FastFlowLMCommon.SchedulerType.Exponential;
                case SchedulerType.SGMUniform:
                    return FastFlowLMCommon.SchedulerType.SGMUniform;
                case SchedulerType.Simple:
                    return FastFlowLMCommon.SchedulerType.Simple;
                case SchedulerType.Smoothstep:
                    return FastFlowLMCommon.SchedulerType.Smoothstep;
                case SchedulerType.KLOptimal:
                    return FastFlowLMCommon.SchedulerType.KLOptimal;
                case SchedulerType.LCM:
                    return FastFlowLMCommon.SchedulerType.LCM;
                case SchedulerType.BongTangent:
                    return FastFlowLMCommon.SchedulerType.BongTangent;
                case SchedulerType.Beta:
                    return FastFlowLMCommon.SchedulerType.Beta;
                default:
                    logger?.LogWarning("[AmuseHost] [FastFlowLM] The scheduler {Scheduler} is not supported by StrixFlow, using the model's own.", scheduler);
                    return FastFlowLMCommon.SchedulerType.Default;
            }
        }


        /// <summary>
        /// Gets the LoRA files of the pipeline that the request has a strength for.
        /// </summary>
        /// <param name="loraAdapters">The LoRA adapters of the pipeline.</param>
        /// <param name="loraAdapterOptions">The LoRA options of the request.</param>
        private static FastFlowLMCommon.LoraOptions[] GetLoraOptions(List<LoraConfig> loraAdapters, List<LoraOptions> loraAdapterOptions)
        {
            if (loraAdapters.IsNullOrEmpty() || loraAdapterOptions.IsNullOrEmpty())
                return [];

            var loras = new List<FastFlowLMCommon.LoraOptions>();
            foreach (var config in loraAdapters)
            {
                var options = loraAdapterOptions.FirstOrDefault(x => x.Name == config.Name);
                if (options == null)
                    continue;

                loras.Add(new FastFlowLMCommon.LoraOptions
                {
                    Strength = options.Strength,
                    Path = Path.Combine(config.Path, config.Weights)
                });
            }
            return [.. loras];
        }


        /// <summary>
        /// Creates the transcribe options of a text request, with its first input audio unless the audio is streamed.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="isInputRequired">if set to <c>true</c> the request must have input audio.</param>
        internal static FastFlowLMCommon.TranscribeOptions CreateTranscribeOptions(this GenerateTextOptions options, bool isInputRequired)
        {
            var isInputEmpty = options.InputAudios is null || options.InputAudios.Count == 0;
            if (isInputRequired && isInputEmpty)
                throw new Exception("Input audio is required to transcribe.");

            return new FastFlowLMCommon.TranscribeOptions
            {
                InputAudio = isInputEmpty ? null : options.InputAudios[0],
                Language = options.Language == LanguageType.None || options.Language == LanguageType.Auto ? null : options.Language.GetShortName()
            };
        }
    }
}
