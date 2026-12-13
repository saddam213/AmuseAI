using Amuse.Common;
using System;
using TensorStack.Common;
using FastFlowLMCommon = TensorStack.FastFlowLM.Common;

namespace Amuse.Host.FastFlowLM
{
    internal static class Extensions
    {
        /// <summary>
        /// Creates the model load options.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        internal static FastFlowLMCommon.FastFlowLMOptions CreateLoadOptions(this PipelineLoadOptions pipelineOptions)
        {
            var languageModelPath = pipelineOptions.CheckpointConfig?.TextEncoder;
            var modelPath = languageModelPath ?? pipelineOptions.CheckpointConfig?.Transformer;
            if (string.IsNullOrEmpty(modelPath))
                throw new Exception("Checkpoint does not contain a model path (TextModel or Transformer).");

            var executionOptions = pipelineOptions.ExecutionOptions ?? new ExecutionOptions();
            var options = new FastFlowLMCommon.FastFlowLMOptions
            {
                ModelPath = modelPath,
                ContextSize = executionOptions.ContextSize,
                InitialContextSize = executionOptions.InitialContextSize,
                ContextGrowthSize = executionOptions.ContextGrowthSize
            };
            if (!string.IsNullOrEmpty(languageModelPath))
                options.Template = pipelineOptions.GetPromptTemplate();

            return options;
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
