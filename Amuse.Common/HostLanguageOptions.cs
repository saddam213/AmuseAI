using System;
using System.Linq;
using TensorStack.LLM;
using LanguageCommon = TensorStack.LLM.Common;

namespace Amuse.Common
{
    /// <summary>
    /// Creates the TensorStack.LLM options of a language model request, shared by the hosts that run language models.
    /// </summary>
    public static class HostLanguageOptions
    {
        /// <summary>
        /// Creates the GenerateTextOptions.
        /// </summary>
        /// <param name="options">The options.</param>
        public static LanguageCommon.GenerateTextOptions CreateTextOptions(this GenerateTextOptions options)
        {
            return new LanguageCommon.GenerateTextOptions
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
        /// Gets the prompt template from the model template name (e.g. Qwen35_IT), falling back to the pipeline type.
        /// </summary>
        /// <param name="pipelineOptions">The pipeline options.</param>
        public static PromptTemplate GetPromptTemplate(this PipelineLoadOptions pipelineOptions)
        {
            if (LanguageCommon.PromptTemplates.TryGetTemplate(pipelineOptions.Template, out var template))
                return template;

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
                _ => throw new NotSupportedException($"Template '{pipelineOptions.Template}' is not supported.")
            };
        }


        /// <summary>
        /// Creates the conversation message.
        /// </summary>
        /// <param name="message">The message.</param>
        private static LanguageCommon.ConversationMessage CreateMessage(this ConversationMessage message)
        {
            return new LanguageCommon.ConversationMessage((TensorStack.LLM.ConversationRole)(int)message.Role, message.Content, message.ImageIndex, message.AudioIndex, message.ToolCalls);
        }
    }
}