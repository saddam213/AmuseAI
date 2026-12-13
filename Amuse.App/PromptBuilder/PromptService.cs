using Amuse.App.Common;
using Amuse.App.Runtime;
using Amuse.App.Views;
using Amuse.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using TensorStack.Common;
using TensorStack.Media.Audio;
using TensorStack.WPF.Image;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// The Prompt Studio: the art styles, enhance modes and prompt profiles of the diffusion pipelines, and the language model that writes prompts.
    /// The language model is loaded next to the diffusion model, in the llama.cpp host it shares with the text views (<see cref="ILlamaCppService"/>).
    /// </summary>
    public sealed class PromptService : IPromptService
    {
        private const string ResourceName = "Amuse.App.PromptStudio.json";
        private const string SkillResourcePrefix = "Amuse.App.PromptSkills.";
        private const int PreviousPromptCount = 4;
        private readonly ILogger _logger;
        private readonly Settings _settings;
        private readonly BackendHost _languageHost;
        private readonly ProgressRelay _progressRelay = new ProgressRelay();
        private readonly Dictionary<string, string> _skills = [];
        private readonly string _stateFile;
        private PromptStudioData _data;
        private PromptStudioState _state;
        private PipelineModel _pipeline;
        private bool _isPipelineOwned;

        /// <summary>
        /// Initializes a new instance of the <see cref="PromptService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="llamaCppService">The llama.cpp service.</param>
        /// <param name="logger">The logger.</param>
        public PromptService(Settings settings, ILlamaCppService llamaCppService, ILogger<PromptService> logger)
        {
            _logger = logger;
            _settings = settings;
            _languageHost = llamaCppService.GetHost(View.TextInstruct);
            _stateFile = Path.Combine(App.DirectoryData, "Prompts", "PromptStudio.json");
        }

        public PromptStudioData Data => _data ??= LoadData();
        public PromptStudioState State => _state ??= LoadState();

        /// <summary>
        /// Gets the language model that is loaded, by a text view or by the studio, null when none is.
        /// </summary>
        public LanguageModel LoadedLanguageModel => _languageHost.IsLoaded ? _languageHost.Pipeline?.LanguageModel : null;

        /// <summary>
        /// Gets the device of the language model that is loaded, null when none is.
        /// </summary>
        public DeviceModel LoadedLanguageDevice => _languageHost.IsLoaded ? _languageHost.Pipeline?.Device : null;


        /// <summary>
        /// Gets how prompts are written for the diffusion model of a pipeline.
        /// </summary>
        /// <param name="pipeline">The pipeline.</param>
        public PromptProfile GetProfile(PipelineModel pipeline)
        {
            // The template of a model says more than its pipeline: models of one pipeline can be prompted differently
            var template = pipeline?.DiffusionModel?.Template;
            var pipelineName = pipeline?.DiffusionModel?.Pipeline.ToString();
            return Data.Profiles.FirstOrDefault(x => !string.IsNullOrEmpty(template) && x.Templates.Contains(template))
                ?? Data.Profiles.FirstOrDefault(x => pipelineName is not null && x.Pipelines.Contains(pipelineName))
                ?? Data.Profiles.FirstOrDefault(x => x.Pipelines.Length == 0 && x.Templates.Length == 0)
                ?? new PromptProfile { Key = "Natural" };
        }


        /// <summary>
        /// Saves what the studio remembers.
        /// </summary>
        public async Task SaveStateAsync()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile));
            await Json.SaveAsync(_stateFile, State);
        }


        /// <summary>
        /// Gets the installed language models that can write a prompt.
        /// </summary>
        public IReadOnlyList<LanguageModel> GetLanguageModels()
        {
            return _settings.LanguageModels
                .Where(x => x.Status == ModelStatusType.Installed && x.Backend == BackendType.LlamaCpp && x.ProcessTypes.Contains(ProcessType.TextToText))
                .OrderBy(x => x.MemorySize)
                .ThenBy(x => x.Name)
                .ToList();
        }


        /// <summary>
        /// Gets the devices a language model can run on.
        /// </summary>
        /// <param name="model">The language model.</param>
        public IReadOnlyList<DeviceModel> GetDevices(LanguageModel model)
        {
            if (model is null || _settings.Devices is null)
                return [];

            return _settings.Devices
                .Where(x => _settings.Vendors.Contains(x.Vendor) && _settings.IsCompatible(model, x))
                .ToList();
        }


        /// <summary>
        /// Gets the number of images a language model reads with a prompt, zero for a model that reads text only.
        /// </summary>
        /// <param name="model">The language model.</param>
        public int GetImageMaxCount(LanguageModel model)
        {
            return Math.Max(0, model?.DefaultOptions?.InputImageMaxCount ?? 0);
        }


        /// <summary>
        /// Gets the number of audio clips a language model listens to with a prompt, zero for a model that does not take audio.
        /// </summary>
        /// <param name="model">The language model.</param>
        public int GetAudioMaxCount(LanguageModel model)
        {
            return Math.Max(0, model?.DefaultOptions?.InputAudioMaxCount ?? 0);
        }


        /// <summary>
        /// Gets the instruction that has a language model enhance a prompt, write variations of it, or describe images as a prompt.
        /// In the view that edits images the prompt is an edit instruction: it is rewritten as one, not as the description of a scene.
        /// </summary>
        /// <param name="options">What the prompt is written from and how it is written.</param>
        public string GetEnhanceInstruction(PromptInstructionOptions options)
        {
            var isList = options.Count > 1;
            var isEdit = IsEdit(options);
            var key = options.HasPrompt
                ? options.IsVariation ? "Variation" : isList ? "Variations" : "Enhance"
                : options.IsVariation ? "DescribeVariation" : isList ? "DescribeVariations" : "Describe";
            var builder = new StringBuilder();
            builder.Append(GetInstruction(isEdit ? $"Edit{key}" : key).Replace("{0}", options.Count.ToString(CultureInfo.InvariantCulture)));
            if (options.HasPrompt && options.HasImages)
                builder.Append(' ').Append(GetInstruction(isEdit ? "EditReference" : "Reference"));
            if (options.HasAudio)
                builder.Append(' ').Append(GetInstruction("ReferenceAudio"));

            return GetInstruction(builder, options, isList);
        }


        /// <summary>
        /// Gets the instruction that has a language model make a prompt up.
        /// </summary>
        /// <param name="options">How the prompt is written, its art style is given with the request.</param>
        public string GetRandomInstruction(PromptInstructionOptions options)
        {
            var builder = new StringBuilder();
            builder.Append(GetInstruction("Random"));
            return GetInstruction(builder, options with { ArtStyle = null }, false);
        }


        /// <summary>
        /// Gets the request for a prompt the language model makes up: the art style it is written in and the prompts it has to be different from.
        /// A small model writes the same prompt every time it is asked for a random one, the art style and the earlier prompts are what make it another.
        /// </summary>
        /// <param name="artStyle">The art style, null when the mode sets the look of the image.</param>
        /// <param name="previousPrompts">The prompts that were made up before, the newest last.</param>
        public string GetRandomRequest(string artStyle, IReadOnlyList<string> previousPrompts)
        {
            var request = string.IsNullOrWhiteSpace(artStyle) ? GetInstruction("RandomRequest") : GetInstruction("RandomStyle").Replace("{0}", artStyle.Trim());
            return GetRequest(request, previousPrompts);
        }


        /// <summary>
        /// Gets the request for a variation that is written on its own: the prompt, and the variations it has to be different from.
        /// </summary>
        /// <param name="prompt">The prompt, or the request that goes with images.</param>
        /// <param name="previousPrompts">The variations that were written before, the newest last.</param>
        public string GetVariationRequest(string prompt, IReadOnlyList<string> previousPrompts)
        {
            return GetRequest(prompt, previousPrompts);
        }


        /// <summary>
        /// Gets the request that goes with images that are described as a prompt, a language model needs words with its images.
        /// </summary>
        public string GetDescribeRequest()
        {
            return GetInstruction("DescribeRequest");
        }


        /// <summary>
        /// Gets a random art style.
        /// </summary>
        /// <param name="random">The random numbers.</param>
        /// <returns>The art style, null when there are none.</returns>
        public string GetRandomArtStyle(Random random)
        {
            return Data.ArtStyles.Count == 0 ? null : Data.ArtStyles[random.Next(Data.ArtStyles.Count)];
        }


        /// <summary>
        /// Gets the instruction that has a language model plan the layout of an image as a structured prompt.
        /// </summary>
        /// <param name="width">The width of the image.</param>
        /// <param name="height">The height of the image.</param>
        public string GetLayoutInstruction(int width, int height)
        {
            return GetInstruction("Layout")
                .Replace("{0}", width.ToString(CultureInfo.InvariantCulture))
                .Replace("{1}", height.ToString(CultureInfo.InvariantCulture));
        }


        /// <summary>
        /// Has a language model write a reply to a prompt and its images. The model is loaded first: a model that is already loaded on the device of the request
        /// is used as it is, otherwise it is loaded on that device next to the diffusion model.
        /// </summary>
        /// <param name="request">The language model, the instruction, the prompt and the images.</param>
        /// <param name="progressCallback">The progress of the load and the tokens of the reply as they are written.</param>
        /// <returns>The reply of the language model.</returns>
        public async Task<string> GenerateAsync(PromptLanguageRequest request, IProgress<PipelineProgress> progressCallback)
        {
            var timestamp = Stopwatch.GetTimestamp();
            _progressRelay.Target = progressCallback;
            try
            {
                // Model
                await LoadLanguageModelAsync(request);

                // Options
                var defaultOptions = request.Model.DefaultOptions;
                var images = request.Images ?? [];
                var audios = request.Audios ?? [];
                var options = new GenerateInputOptions
                {
                    MaxLength = request.MaxLength,
                    IsSamplingEnabled = true,
                    Temperature = request.Temperature,
                    TopK = defaultOptions?.TopK ?? 40,
                    TopP = defaultOptions?.TopP > 0 ? defaultOptions.TopP : 0.95f,
                    MinP = defaultOptions?.MinP ?? 0f,
                    TypicalP = 1f,
                    RepetitionPenalty = 1f,
                    PresencePenalty = defaultOptions?.PresencePenalty ?? 0f,
                    IsThinkingEnabled = false,
                    IsToolCallsEnabled = false,
                    InputImages = images.AsImageTensors(),
                    InputAudios = audios,
                    Conversation = new ObservableCollection<ConversationModel>
                    {
                        new ConversationModel { Role = ConversationRole.System, Content = request.Instruction },
                        new ConversationModel { Role = ConversationRole.User, Content = request.Prompt, ImageIndex = images.GetIndexedInputs(), AudioIndex = audios.GetIndexedInputs() }
                    }
                };

                // Generate
                var textResult = await _languageHost.GenerateTextAsync(options, [], _progressRelay);
                var response = textResult?.Result?.Text ?? string.Empty;
                _logger.LogInformation("[PromptStudio] [Generate] Reply written, Model: {Model}, Images: {Images}, Audios: {Audios}, Length: {Length}, Elapsed: {Elapsed:c}", request.Model.Name, images.Count, audios.Count, response.Length, Stopwatch.GetElapsedTime(timestamp));
                return response;
            }
            finally
            {
                _progressRelay.Target = null;
            }
        }


        /// <summary>
        /// Cancels the load of the language model or the reply it is writing.
        /// </summary>
        public async Task CancelAsync()
        {
            if (_languageHost.CanCancel)
                await _languageHost.CancelAsync();
        }


        /// <summary>
        /// Unloads the language model the studio loaded when that is enabled, so the diffusion model has the device memory to itself again.
        /// A language model that was already loaded when the studio used it stays loaded.
        /// </summary>
        public async Task ReleaseAsync()
        {
            var isLoaded = _pipeline is not null && _languageHost.IsLoaded && ReferenceEquals(_languageHost.Pipeline, _pipeline);
            if (!isLoaded || !_isPipelineOwned || !State.IsUnloadEnabled || _languageHost.IsExecuting)
                return;

            var timestamp = Stopwatch.GetTimestamp();
            var modelName = _pipeline.LanguageModel?.Name;
            await _languageHost.UnloadAsync();
            _pipeline = null;
            _isPipelineOwned = false;
            _logger.LogInformation("[PromptStudio] [Release] Language model unloaded, Model: {Model}, Elapsed: {Elapsed:c}", modelName, Stopwatch.GetElapsedTime(timestamp));
        }


        /// <summary>
        /// Gets an instruction with how its prompt is written added to it: the mode, the art style, the form the diffusion model reads and the form of the reply.
        /// A model with prompt skills is given its guides in place of the form: they come first, so a language model that keeps
        /// the start of its last request has them ready whatever is asked next.
        /// </summary>
        /// <param name="builder">What is asked of the language model.</param>
        /// <param name="options">How the prompt is written.</param>
        /// <param name="isList">Whether the reply is a list of prompts.</param>
        private string GetInstruction(StringBuilder builder, PromptInstructionOptions options, bool isList)
        {
            var profile = options.Profile;
            if (IsEdit(options))
            {
                if (!string.IsNullOrWhiteSpace(options.ArtStyle))
                    builder.Append(' ').Append(GetInstruction("EditArtStyle").Replace("{0}", options.ArtStyle.Trim()));

                builder.Append(' ').Append(GetInstruction("EditForm"));
                builder.Append(' ').Append(GetInstruction(isList ? "OutputList" : "Output"));
                return builder.ToString();
            }

            if (!string.IsNullOrEmpty(options.Mode?.Instruction))
                builder.Append(' ').Append(options.Mode.Instruction);
            if (!string.IsNullOrWhiteSpace(options.ArtStyle))
                builder.Append(' ').Append(GetInstruction("ArtStyle").Replace("{0}", options.ArtStyle.Trim()));

            // Form
            if (profile is null || !profile.HasSkills)
            {
                builder.Append(' ').Append(profile?.Instruction ?? string.Empty);
                builder.Append(' ').Append(GetInstruction(isList ? "OutputList" : "Output"));
                return builder.ToString();
            }

            // Prompt Skills
            if (options.Task is not null && profile.Tasks.TryGetValue(options.Task, out var task))
                builder.Append(' ').Append(task);
            if (options.Duration > 0)
                builder.Append(' ').Append(GetInstruction("SkillDuration").Replace("{0}", options.Duration.ToString("0.00", CultureInfo.InvariantCulture)));

            builder.Append(' ').Append(GetInstruction("OutputSkill"));
            var guides = string.Join("\n\n", profile.Skills.Select(x => $"<guide>\n{GetSkill(x)}\n</guide>"));
            return $"{GetInstruction("Skill")}\n\n{guides}\n\n{builder}";
        }


        /// <summary>
        /// Determines whether the prompt is an edit instruction: a prompt of the view that edits images. The mode and the form of the template
        /// describe a scene, they are not used for it.
        /// </summary>
        /// <param name="options">What the prompt is written from and how it is written.</param>
        private static bool IsEdit(PromptInstructionOptions options)
        {
            return options.HasPrompt && options.Task == nameof(View.ImageEdit);
        }


        /// <summary>
        /// Gets a request with the prompts its reply has to be different from, the start of each of the newest.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="previousPrompts">The prompts that were written before, the newest last.</param>
        private string GetRequest(string request, IReadOnlyList<string> previousPrompts)
        {
            var summaries = previousPrompts
                .TakeLast(PreviousPromptCount)
                .Select(PromptText.GetSummary)
                .Where(x => x.Length > 0)
                .ToList();
            if (summaries.Count == 0)
                return request;

            var builder = new StringBuilder(request);
            builder.Append('\n').Append(GetInstruction("Previous"));
            foreach (var summary in summaries)
                builder.Append("\n- ").Append(summary);

            return builder.ToString();
        }


        /// <summary>
        /// Gets the text of a prompt skill, it is part of the application.
        /// </summary>
        /// <param name="name">The file name of the skill.</param>
        private string GetSkill(string name)
        {
            if (_skills.TryGetValue(name, out var skill))
                return skill;

            using (var stream = typeof(PromptService).Assembly.GetManifestResourceStream($"{SkillResourcePrefix}{name}"))
            {
                if (stream is null)
                    throw new FileNotFoundException(name);

                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    skill = reader.ReadToEnd().Replace("\r\n", "\n").Trim();
                }
            }

            _skills[name] = skill;
            _logger.LogInformation("[PromptStudio] [GetSkill] Prompt skill read, Name: {Name}, Length: {Length}", name, skill.Length);
            return skill;
        }


        /// <summary>
        /// Loads the language model of a request on its device, a model that is already loaded on that device is not loaded again.
        /// </summary>
        /// <param name="request">The request.</param>
        private async Task LoadLanguageModelAsync(PromptLanguageRequest request)
        {
            // Loaded by the studio
            var loadedPipeline = _languageHost.IsLoaded ? _languageHost.Pipeline : null;
            var isLoaded = loadedPipeline is not null && loadedPipeline.LanguageModel == request.Model && loadedPipeline.Device == request.Device;
            if (isLoaded && ReferenceEquals(loadedPipeline, _pipeline))
                return;

            // A text view has the model loaded on the device: it is used with the settings it was loaded with, the view loads it again in an instant
            var timestamp = Stopwatch.GetTimestamp();
            if (isLoaded)
            {
                var pipeline = CreatePipeline(request.Model, loadedPipeline.Device, loadedPipeline.CheckpointType, loadedPipeline.MemoryMode, loadedPipeline.ExecutionOptions);
                await _languageHost.LoadAsync(View.TextInstruct, pipeline, _progressRelay);
                _pipeline = pipeline;
                _isPipelineOwned = false;
                _logger.LogInformation("[PromptStudio] [LoadLanguageModel] Using loaded language model, Model: {Model}, Device: {Device}, Elapsed: {Elapsed:c}", request.Model.Name, loadedPipeline.Device?.Name, Stopwatch.GetElapsedTime(timestamp));
                return;
            }

            // Load
            var checkpointType = request.Model.Checkpoint?.Type;
            var memoryMode = request.Model.UserMemoryMode ?? MemoryMode.Auto;
            var newPipeline = CreatePipeline(request.Model, request.Device, checkpointType, memoryMode, request.Model.UserExecutionOptions ?? new ExecutionOptionsModel());
            _logger.LogInformation("[PromptStudio] [LoadLanguageModel] Loading language model, Model: {Model}, Device: {Device}, MemoryMode: {MemoryMode}", request.Model.Name, request.Device?.Name, memoryMode);
            _pipeline = null;
            await _languageHost.LoadAsync(View.TextInstruct, newPipeline, _progressRelay);
            _pipeline = newPipeline;
            _isPipelineOwned = true;
            _logger.LogInformation("[PromptStudio] [LoadLanguageModel] Language model loaded, Model: {Model}, Elapsed: {Elapsed:c}", request.Model.Name, Stopwatch.GetElapsedTime(timestamp));
        }


        /// <summary>
        /// Creates the pipeline of a language model, it belongs to the Instruct view where the model is found loaded.
        /// </summary>
        /// <param name="model">The language model.</param>
        /// <param name="device">The device.</param>
        /// <param name="checkpointType">The checkpoint set type.</param>
        /// <param name="memoryMode">The memory mode.</param>
        /// <param name="executionOptions">The execution options.</param>
        private static PipelineModel CreatePipeline(LanguageModel model, DeviceModel device, DataType? checkpointType, MemoryMode memoryMode, ExecutionOptionsModel executionOptions)
        {
            return new PipelineModel
            {
                Device = device,
                LanguageModel = model,
                CheckpointType = checkpointType,
                MemoryMode = memoryMode,
                ExecutionOptions = executionOptions,
                ProcessType = ProcessType.TextToText,
                ViewType = View.TextInstruct
            };
        }


        /// <summary>
        /// Gets an instruction for the language model.
        /// </summary>
        /// <param name="key">The key of the instruction.</param>
        private string GetInstruction(string key)
        {
            return Data.Instructions.TryGetValue(key, out var instruction) ? instruction : string.Empty;
        }


        /// <summary>
        /// Loads the data the studio is built from, it is part of the application.
        /// </summary>
        private static PromptStudioData LoadData()
        {
            using (var stream = typeof(PromptService).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream is null)
                    throw new FileNotFoundException(ResourceName);

                return JsonSerializer.Deserialize<PromptStudioData>(stream, Json.DefaultOptions);
            }
        }


        /// <summary>
        /// Loads what the studio remembers, a file that is missing or cannot be read starts it afresh.
        /// </summary>
        private PromptStudioState LoadState()
        {
            var state = File.Exists(_stateFile) ? Json.Load<PromptStudioState>(_stateFile) : null;
            return state ?? new PromptStudioState();
        }


        /// <summary>
        /// Passes the progress of the language model on to the caller of the request that is running.
        /// The language service keeps the progress it was loaded with, so the model can be used again by a later request.
        /// </summary>
        private sealed class ProgressRelay : IProgress<PipelineProgress>
        {
            public IProgress<PipelineProgress> Target { get; set; }

            /// <summary>
            /// Reports the progress to the caller of the request that is running.
            /// </summary>
            /// <param name="value">The progress.</param>
            public void Report(PipelineProgress value)
            {
                Target?.Report(value);
            }
        }
    }


    /// <summary>
    /// A request to have a language model write a reply.
    /// </summary>
    public sealed record PromptLanguageRequest
    {
        public LanguageModel Model { get; init; }
        public DeviceModel Device { get; init; }
        public string Instruction { get; init; }
        public string Prompt { get; init; }

        /// <summary>
        /// Gets the images the model reads with the prompt, null or empty for none.
        /// </summary>
        public List<ImageInput> Images { get; init; }

        /// <summary>
        /// Gets the audio the model listens to with the prompt, null or empty for none.
        /// </summary>
        public List<AudioInputStream> Audios { get; init; }
        public int MaxLength { get; init; } = 512;
        public float Temperature { get; init; } = 0.8f;
    }


    /// <summary>
    /// What a prompt is written from and how it is written, the instruction of the language model is made from it.
    /// </summary>
    public sealed record PromptInstructionOptions
    {
        public PromptMode Mode { get; init; }

        /// <summary>
        /// Gets the art style the prompt is written in, null for any style.
        /// </summary>
        public string ArtStyle { get; init; }

        /// <summary>
        /// Gets the profile prompts are written for: the template that is selected in the studio.
        /// </summary>
        public PromptProfile Profile { get; init; }

        /// <summary>
        /// Gets the number of prompts that are written, more than one for variations.
        /// </summary>
        public int Count { get; init; } = 1;

        /// <summary>
        /// Gets a value indicating whether the prompt is a variation that is written on its own, the way the long prompts of a prompt skill are.
        /// </summary>
        public bool IsVariation { get; init; }
        public bool HasPrompt { get; init; }
        public bool HasImages { get; init; }
        public bool HasAudio { get; init; }

        /// <summary>
        /// Gets the name of the view the prompt is written for, a prompt skill is told which of its tasks the view is.
        /// </summary>
        public string Task { get; init; }

        /// <summary>
        /// Gets the length of the video the prompt is written for in seconds, zero for an image.
        /// </summary>
        public float Duration { get; init; }
    }


    public interface IPromptService
    {
        PromptStudioData Data { get; }
        PromptStudioState State { get; }
        LanguageModel LoadedLanguageModel { get; }
        DeviceModel LoadedLanguageDevice { get; }

        PromptProfile GetProfile(PipelineModel pipeline);
        Task SaveStateAsync();
        IReadOnlyList<LanguageModel> GetLanguageModels();
        IReadOnlyList<DeviceModel> GetDevices(LanguageModel model);
        int GetImageMaxCount(LanguageModel model);
        int GetAudioMaxCount(LanguageModel model);
        string GetEnhanceInstruction(PromptInstructionOptions options);
        string GetRandomInstruction(PromptInstructionOptions options);
        string GetRandomRequest(string artStyle, IReadOnlyList<string> previousPrompts);
        string GetVariationRequest(string prompt, IReadOnlyList<string> previousPrompts);
        string GetDescribeRequest();
        string GetRandomArtStyle(Random random);
        string GetLayoutInstruction(int width, int height);
        Task<string> GenerateAsync(PromptLanguageRequest request, IProgress<PipelineProgress> progressCallback);
        Task CancelAsync();
        Task ReleaseAsync();
    }
}
