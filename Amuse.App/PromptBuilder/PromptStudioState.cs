namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// What the Prompt Studio remembers between sessions: the language model and the device it runs on, and the options prompts are written with.
    /// </summary>
    public sealed record PromptStudioState
    {
        public string Mode { get; set; }

        /// <summary>
        /// Gets or sets the art style prompts are written in, null for any style.
        /// </summary>
        public string ArtStyle { get; set; }
        public int LanguageModelId { get; set; }

        /// <summary>
        /// Gets or sets the device the language model runs on, null until one is chosen: the device of the diffusion model is used.
        /// </summary>
        public int? LanguageDeviceId { get; set; }
        public bool IsUnloadEnabled { get; set; } = true;
        public int VariationCount { get; set; } = 4;

        /// <summary>
        /// Gets or sets the structured prompt that was last chosen, it is used for a model that does not have one of its own.
        /// </summary>
        public PromptStructure Structure { get; set; }
    }
}
