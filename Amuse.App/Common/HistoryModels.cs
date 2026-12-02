using System.Linq;
using System.Text.Json.Serialization;

namespace Amuse.App.Common
{
    /// <summary>
    /// The models a history item was made with, by id, so they can be selected again while they are installed.
    /// </summary>
    public sealed record HistoryModels
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int DiffusionModelId { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int LanguageModelId { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int[] LoraModelIds { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ControlNetModelId { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ExtractModelId { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int UpscaleModelId { get; init; }


        /// <summary>
        /// Creates the models of a history item from the pipeline it was made with.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        /// <returns>The models, null without a pipeline.</returns>
        public static HistoryModels Create(PipelineModel pipeline)
        {
            if (pipeline is null)
                return null;

            return new HistoryModels
            {
                DiffusionModelId = pipeline.DiffusionModel?.Id ?? 0,
                LanguageModelId = pipeline.LanguageModel?.Id ?? 0,
                LoraModelIds = pipeline.LoraAdapterModel?.Length > 0 ? pipeline.LoraAdapterModel.Select(x => x.Id).ToArray() : null,
                ControlNetModelId = pipeline.ControlNetModel?.Id ?? 0,
                ExtractModelId = pipeline.ExtractModel?.Id ?? 0,
                UpscaleModelId = pipeline.UpscaleModel?.Id ?? 0
            };
        }
    }
}
