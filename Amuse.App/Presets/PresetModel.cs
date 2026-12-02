using Amuse.App.Common;
using Amuse.App.Views;
using Amuse.Common;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Amuse.App.Presets
{
    /// <summary>
    /// A saved setup of the options of a pipeline: everything that is not a prompt or a model.
    /// The upscale and extract options are saved with the pipeline of the model they were set for, and are applied to a model of that pipeline only.
    /// </summary>
    public sealed record PresetModel
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Name { get; init; }
        public PipelineType PipelineType { get; init; }
        public View View { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsLastUsed { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ModelId { get; init; }

        public GenerateInputOptions Options { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public UpscaleInputOptions UpscaleOptions { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PipelineType? UpscalePipelineType { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExtractInputOptions ExtractOptions { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PipelineType? ExtractPipelineType { get; init; }


        /// <summary>
        /// Creates a preset from the options of a view. The prompts, the seed and the conversation are left out,
        /// the upscale and extract options are taken only when the pipeline has that model.
        /// </summary>
        /// <param name="name">The name of the preset.</param>
        /// <param name="pipeline">The pipeline the options are set for.</param>
        /// <param name="view">The view the options are set in.</param>
        /// <param name="options">The generate options.</param>
        /// <param name="upscaleOptions">The upscale options.</param>
        /// <param name="extractOptions">The extract options.</param>
        /// <returns>The preset, null without a pipeline or options.</returns>
        public static PresetModel Create(string name, PipelineModel pipeline, View view, GenerateInputOptions options, UpscaleInputOptions upscaleOptions, ExtractInputOptions extractOptions)
        {
            if (pipeline?.GenerateModel is null || options is null)
                return null;

            var presetOptions = options.DeepClone();
            presetOptions.Prompt = null;
            presetOptions.Prompt2 = null;
            presetOptions.NegativePrompt = null;
            presetOptions.Seed = 0;
            presetOptions.Conversation = null;
            presetOptions.Instruction = null;
            presetOptions.ReferenceText = null;
            presetOptions.TrackName = null;
            presetOptions.RangeStart = 0;
            presetOptions.RangeEnd = 0;

            var hasUpscale = pipeline.UpscaleModel is not null && upscaleOptions is not null;
            var hasExtract = pipeline.ExtractModel is not null && extractOptions is not null;
            return new PresetModel
            {
                Name = name,
                PipelineType = pipeline.GenerateModel.Pipeline,
                View = view,
                Options = presetOptions,
                UpscaleOptions = hasUpscale ? upscaleOptions.DeepClone() : null,
                UpscalePipelineType = hasUpscale ? pipeline.UpscaleModel.Pipeline : null,
                ExtractOptions = hasExtract ? extractOptions.DeepClone() : null,
                ExtractPipelineType = hasExtract ? pipeline.ExtractModel.Pipeline : null
            };
        }


        /// <summary>
        /// Returns the name of the preset.
        /// </summary>
        /// <returns>A <see cref="System.String" /> that represents this instance.</returns>
        public override string ToString()
        {
            return Name ?? string.Empty;
        }

        public bool Equals(PresetModel other) => ReferenceEquals(this, other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
    }
}
