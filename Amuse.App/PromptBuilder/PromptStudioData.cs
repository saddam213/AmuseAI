using Amuse.App.Resources;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// The data the Prompt Studio is built from, read from PromptStudio.json: the art styles, the enhance modes,
    /// the prompt profiles of the diffusion pipelines and the instructions given to the language model.
    /// </summary>
    public sealed record PromptStudioData
    {
        public List<string> ArtStyles { get; init; } = [];
        public List<PromptMode> Modes { get; init; } = [];
        public List<PromptProfile> Profiles { get; init; } = [];
        public Dictionary<string, string> Instructions { get; init; } = [];
    }


    /// <summary>
    /// A mode the language model writes a prompt in, the instruction is added to its system prompt.
    /// </summary>
    public sealed record PromptMode
    {
        public string Key { get; init; }
        public string Instruction { get; init; }

        /// <summary>
        /// Gets a value indicating whether the mode leaves the art style of the image open, a random prompt is then given a random art style.
        /// </summary>
        public bool IsStyleOpen { get; init; }

        [JsonIgnore]
        public string Name => AppDefault.ResourceManager.GetString($"PromptMode_{Key}", AppDefault.Culture) ?? Key;


        /// <summary>
        /// Gets the name of the mode, it is what a screen reader reads for the mode in a list.
        /// </summary>
        public override string ToString()
        {
            return Name;
        }
    }


    /// <summary>
    /// How prompts are written for a family of diffusion models: the models of its templates, otherwise of its pipelines.
    /// The profile without templates and pipelines is used for every other model.
    /// </summary>
    public sealed record PromptProfile
    {
        public string Key { get; init; }
        public PromptStructure Structure { get; init; }
        public int MaxWords { get; init; }
        public string Instruction { get; init; }
        public string[] Pipelines { get; init; } = [];
        public string[] Templates { get; init; } = [];

        /// <summary>
        /// Gets the prompt skills of the models: the guides to the prompts they were trained on, files in the Skills folder.
        /// The language model is given them in place of the instruction.
        /// </summary>
        public string[] Skills { get; init; } = [];

        /// <summary>
        /// Gets what a view asks of the prompt skills, by the name of the view: the task of the guide the view is, and what its images are.
        /// </summary>
        public Dictionary<string, string> Tasks { get; init; } = [];

        /// <summary>
        /// Gets the most tokens a prompt is written with, zero for the length of an ordinary prompt.
        /// </summary>
        public int MaxLength { get; init; }

        [JsonIgnore]
        public bool HasSkills => Skills.Length > 0;

        [JsonIgnore]
        public string Name => AppDefault.ResourceManager.GetString($"PromptProfile_{Key}", AppDefault.Culture) ?? Key;


        /// <summary>
        /// Gets the name of the profile, it is what a screen reader reads for the profile in a list.
        /// </summary>
        public override string ToString()
        {
            return Name;
        }
    }


    /// <summary>
    /// The structured prompt a pipeline understands, a JSON object that places the elements of the image in boxes.
    /// </summary>
    public enum PromptStructure
    {
        None = 0,

        [Display(Name = "PromptStructure1", ResourceType = typeof(AppEnums))]
        Moss = 1,

        [Display(Name = "PromptStructure2", ResourceType = typeof(AppEnums))]
        Ideogram = 2,

        [Display(Name = "PromptStructure3", ResourceType = typeof(AppEnums))]
        Ming = 3,

        [Display(Name = "PromptStructure4", ResourceType = typeof(AppEnums))]
        Flux3Klein = 4
    }
}
