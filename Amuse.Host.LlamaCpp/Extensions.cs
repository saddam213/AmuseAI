using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using TensorStack.Common.Hardware;
using TensorStack.LlamaCpp;
using PipelineCommon = TensorStack.LlamaCpp.Common;

namespace Amuse.Host.LlamaCpp
{
    internal static class Extensions
    {
        /// <summary>
        /// Creates the model load options.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="pipelineOptions">The pipeline options.</param>
        /// <param name="devices">The llama.cpp devices.</param>
        /// <param name="logger">The logger.</param>
        /// <returns>PipelineCommon.LlamaCppOptions.</returns>
        internal static PipelineCommon.LlamaCppOptions CreateLoadOptions(this PipelineCreateOptions options, PipelineLoadOptions pipelineOptions, IReadOnlyList<BackendDevice> devices, ILogger logger)
        {
            var backend = GetBackend(options);
            var gpuLayers = GetGpuLayers(pipelineOptions);
            var executionOptions = pipelineOptions.ExecutionOptions ?? new ExecutionOptions();
            return new PipelineCommon.LlamaCppOptions
            {
                ModelPath = GetModelPath(pipelineOptions),
                ProjectorPath = GetProjectorPath(pipelineOptions),
                Template = GetTemplate(pipelineOptions),
                Device = GetDevice(pipelineOptions, backend, devices, logger),
                GpuLayers = gpuLayers,
                Threads = GetThreads(executionOptions, gpuLayers),
                IsCacheOffloadEnabled = GetCacheOffload(pipelineOptions),
                CacheType = executionOptions.CacheType.ToCacheDataType(),
                ContextSize = executionOptions.ContextSize,
                InitialContextSize = executionOptions.InitialContextSize,
                ContextGrowthSize = executionOptions.ContextGrowthSize,
                IsFlashAttentionEnabled = GetFlashAttention(pipelineOptions.ExecutionOptions)
            };
        }


        /// <summary>
        /// Creates the GenerateTextOptions.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <returns>PipelineCommon.GenerateTextOptions.</returns>
        internal static PipelineCommon.GenerateTextOptions CreateTextOptions(this GenerateTextOptions options)
        {
            return new PipelineCommon.GenerateTextOptions
            {
                Seed = options.Seed,
                Prompt = options.Prompt,
                Conversation = options.Conversation?.Select(x => x.CreateMessage()).ToList(),
                MaxLength = options.MaxLength,
                IsSamplingEnabled = options.IsSamplingEnabled,
                Temperature = options.Temperature,
                TopK = options.TopK,
                TopP = options.TopP,
                MinP = options.MinP,
                TypicalP = options.TypicalP > 0 ? options.TypicalP : 1f,
                RepetitionPenalty = options.RepetitionPenalty > 0 ? options.RepetitionPenalty : 1f,
                PresencePenalty = options.PresencePenalty,
                IsThinkingEnabled = options.IsThinkingEnabled,
                Tools = options.Tools,
                InputImages = options.InputImages,
                InputAudios = options.InputAudios
            };
        }


        /// <summary>
        /// Creates the conversation message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <returns>PipelineCommon.ConversationMessage.</returns>
        private static PipelineCommon.ConversationMessage CreateMessage(this ConversationMessage message)
        {
            return new PipelineCommon.ConversationMessage((TensorStack.LlamaCpp.ConversationRole)(int)message.Role, message.Content, message.ImageIndex, message.AudioIndex, message.ToolCalls);
        }


        /// <summary>
        /// Gets the llama.cpp backend name.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <exception cref="System.Exception">Backend Not Found</exception>
        private static string GetBackend(PipelineCreateOptions options)
        {
            var backend = options.HostVersion?.ToLowerInvariant();
            return backend switch
            {
                "cuda" or "vulkan" => backend,
                "rocm" or "hip" => "rocm",
                _ => throw new Exception($"{options.HostVersion} Backend Not Found.")
            };
        }


        /// <summary>
        /// Gets the index of the selected device within the GPUs llama.cpp lists.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        /// <param name="backend">The backend.</param>
        /// <param name="devices">The llama.cpp devices.</param>
        /// <param name="logger">The logger.</param>
        private static int GetDevice(PipelineLoadOptions pipelineOptions, string backend, IReadOnlyList<BackendDevice> devices, ILogger logger)
        {
            return HostDeviceSelector.SelectIndex(devices, pipelineOptions, backend != "vulkan", logger);
        }


        /// <summary>
        /// Gets the model path, a single GGUF file.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        private static string GetModelPath(PipelineLoadOptions pipelineOptions)
        {
            var modelPath = pipelineOptions.CheckpointConfig?.TextEncoder;
            if (string.IsNullOrEmpty(modelPath))
                throw new Exception("Checkpoint does not contain a model path (TextModel).");

            return modelPath;
        }


        /// <summary>
        /// Gets the multimodal projector path (mmproj GGUF), null for text only models.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        private static string GetProjectorPath(PipelineLoadOptions pipelineOptions)
        {
            var projectorPath = pipelineOptions.CheckpointConfig?.TextEncoder2;
            return string.IsNullOrEmpty(projectorPath) ? null : projectorPath;
        }


        /// <summary>
        /// Gets the prompt template from the model template name (e.g. Qwen35_IT), falling back to the pipeline type.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        private static PromptTemplate GetTemplate(PipelineLoadOptions pipelineOptions)
        {
            var template = pipelineOptions.Template ?? string.Empty;
            if (template.StartsWith("Qwen30", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Qwen30;
            if (template.StartsWith("Qwen35", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Qwen35;
            if (template.StartsWith("Qwen36", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Qwen36;
            if (template.StartsWith("Qwen38", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Qwen38;
            if (template.StartsWith("Qwen4", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Qwen4;
            if (template.StartsWith("Gemma4", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Gemma4;
            if (template.StartsWith("Granite42", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Granite42;
            if (template.StartsWith("Nemotron35", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Nemotron35;
            if (template.StartsWith("LFM3", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.LFM3;
            if (template.StartsWith("GptOss", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.GptOss;
            if (template.StartsWith("MuseGlimmer", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.MuseGlimmer;
            if (template.StartsWith("Inkling2", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Inkling2;
            if (template.StartsWith("Mistral4", StringComparison.OrdinalIgnoreCase))
                return PromptTemplate.Mistral4;

            return pipelineOptions.Pipeline switch
            {
                PipelineType.Gemma4Pipeline => PromptTemplate.Gemma4,
                PipelineType.GptOssPipeline => PromptTemplate.GptOss,
                PipelineType.Granite4Pipeline => PromptTemplate.Granite42,
                PipelineType.Inkling2Pipeline => PromptTemplate.Inkling2,
                PipelineType.LFM3Pipeline => PromptTemplate.LFM3,
                PipelineType.Mistral4Pipeline => PromptTemplate.Mistral4,
                PipelineType.MusePipeline => PromptTemplate.MuseGlimmer,
                PipelineType.Nemotron3Pipeline => PromptTemplate.Nemotron35,
                PipelineType.Qwen3Pipeline => PromptTemplate.Qwen35,
                PipelineType.Qwen4Pipeline => PromptTemplate.Qwen4,
                _ => throw new NotSupportedException($"Template '{template}' is not supported by llama.cpp.")
            };
        }


        /// <summary>
        /// Gets the number of layers to place on the GPU for the memory mode.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        private static int GetGpuLayers(PipelineLoadOptions pipelineOptions)
        {
            return pipelineOptions.MemoryMode switch
            {
                MemoryModeType.Device => -1,
                MemoryModeType.OffloadModel => -1,
                MemoryModeType.OffloadCPU => 0,
                _ => pipelineOptions.ExecutionOptions?.GpuLayers ?? -1
            };
        }


        /// <summary>
        /// Gets the CPU threads, one per core when layers run on the CPU and Threads is 0.
        /// </summary>
        /// <param name="executionOptions">The execution options.</param>
        /// <param name="gpuLayers">The number of layers on the GPU, -1 for all layers.</param>
        private static int GetThreads(ExecutionOptions executionOptions, int gpuLayers)
        {
            if (executionOptions.Threads > 0 || gpuLayers < 0)
                return executionOptions.Threads;

            return Math.Max(Environment.ProcessorCount / 2, 4);
        }


        /// <summary>
        /// Gets whether the KV cache is kept on the GPU for the memory mode.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        private static bool GetCacheOffload(PipelineLoadOptions pipelineOptions)
        {
            return pipelineOptions.MemoryMode switch
            {
                MemoryModeType.Device => true,
                MemoryModeType.OffloadModel => false,
                MemoryModeType.OffloadCPU => false,
                _ => pipelineOptions.ExecutionOptions?.IsCacheOffloadEnabled ?? true
            };
        }


        /// <summary>
        /// Gets the flash attention setting, null lets llama.cpp decide.
        /// </summary>
        /// <param name="executionOptions">The execution options.</param>
        private static bool? GetFlashAttention(ExecutionOptions executionOptions)
        {
            return executionOptions?.TextEncoderFlashAttention switch
            {
                AutoOption.Enabled => true,
                AutoOption.Disabled => false,
                _ => null
            };
        }


        /// <summary>
        /// Translates the data type to the llama.cpp KV cache type, unsupported types fall back to F16.
        /// </summary>
        /// <param name="dataType">The data type.</param>
        internal static CacheDataType ToCacheDataType(this TensorStack.Common.DataType dataType)
        {
            return dataType switch
            {
                TensorStack.Common.DataType.Q8_0 => CacheDataType.Q8_0,
                TensorStack.Common.DataType.Q4_0 => CacheDataType.Q4_0,
                _ => CacheDataType.F16
            };
        }
    }
}
