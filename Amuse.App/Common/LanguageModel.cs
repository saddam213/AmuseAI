using Amuse.App.Views;
using Amuse.Common;
using System.Linq;
using System.Text.Json.Serialization;
using TensorStack.Common;

namespace Amuse.App.Common
{
    public sealed class LanguageModel : GenerateModelBase<LanguageCheckpointModel>, IGenerateModel
    {
        private BackendType _backend;
        private string _name;
        private string _template;
        private PipelineType _pipeline;
        private string _modelType = "Base";
        private int _modelSize;
        private double _modelParams;
        private VendorType[] _vendor;
        private MediaType _mediaType;
        private ProcessType[] _processTypes;
        private View[] _viewFilter;
        private GenerateDefaultOptions _defaultOptions;
        private bool _isDefault;
        private bool _isNew;
        private bool _isRecommended;
        private string _link;
        private MemoryMode? _userMemoryMode;
        private ExecutionOptionsModel _userExecutionOptions;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Id { get; set; }

        public BackendType Backend
        {
            get { return _backend; }
            set { SetProperty(ref _backend, value); }
        }

        public string Name
        {
            get { return _name; }
            set { SetProperty(ref _name, value); }
        }

        public string Template
        {
            get { return _template; }
            set { SetProperty(ref _template, value); }
        }

        public PipelineType Pipeline
        {
            get { return _pipeline; }
            set { SetProperty(ref _pipeline, value); }
        }

        public string ModelType
        {
            get { return _modelType; }
            set { SetProperty(ref _modelType, value); }
        }

        public int ModelSize
        {
            get { return _modelSize; }
            set { SetProperty(ref _modelSize, value); }
        }

        public double ModelParams
        {
            get { return _modelParams; }
            set { SetProperty(ref _modelParams, value); }
        }


        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public VendorType[] Vendor
        {
            get { return _vendor; }
            set { SetProperty(ref _vendor, value); }
        }

        public MediaType MediaType
        {
            get { return _mediaType; }
            set { SetProperty(ref _mediaType, value); }
        }

        public ProcessType[] ProcessTypes
        {
            get { return _processTypes; }
            set { SetProperty(ref _processTypes, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public View[] ViewFilter
        {
            get { return _viewFilter; }
            set { SetProperty(ref _viewFilter, value); }
        }

        public GenerateDefaultOptions DefaultOptions
        {
            get { return _defaultOptions; }
            set { SetProperty(ref _defaultOptions, value); }
        }

        /// <summary>
        /// Gets the smallest initial context size the model loads with, the MinLength of its default options.
        /// </summary>
        [JsonIgnore]
        public int MinimumContextSize => _defaultOptions?.MinLength ?? 0;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsDefault
        {
            get { return _isDefault; }
            set { SetProperty(ref _isDefault, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether this model is new, shown on the Home view.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsNew
        {
            get { return _isNew; }
            set { SetProperty(ref _isNew, value); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether this model is recommended, shown on the Home view.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsRecommended
        {
            get { return _isRecommended; }
            set { SetProperty(ref _isRecommended, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Link
        {
            get { return _link; }
            set { SetProperty(ref _link, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public MemoryMode? UserMemoryMode
        {
            get { return _userMemoryMode; }
            set { SetProperty(ref _userMemoryMode, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExecutionOptionsModel UserExecutionOptions
        {
            get { return _userExecutionOptions; }
            set { SetProperty(ref _userExecutionOptions, value); }
        }

        /// <summary>
        /// Gets the directory the checkpoint sets are installed in.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public override string GetDirectory(Settings settings)
        {
            return settings.DirectoryLangaugeModel;
        }


        public LanguageModel DeepClone(int id)
        {
            return new LanguageModel
            {
                Id = id,
                Backend = Backend,
                Name = Name,
                Template = Template,
                Pipeline = Pipeline,
                ModelType = ModelType,
                ModelSize = ModelSize,
                ModelParams = ModelParams,
                MediaType = MediaType,
                Link = Link,
                Tags = Tags?.ToArray(),
                Metadata = Metadata?.DeepClone(),
                Vendor = Vendor?.ToArray(),
                ViewFilter = ViewFilter?.ToArray(),
                Checkpoints = [.. Checkpoints.Select(x => x.DeepClone())],
                CurrentCheckpointType = CurrentCheckpointType,
                ProcessTypes = ProcessTypes.ToArray(),
                DefaultOptions = DefaultOptions.DeepClone()
            };
        }
    }
}
