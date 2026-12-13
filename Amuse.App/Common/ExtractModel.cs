using Amuse.App.Views;
using Amuse.Common;
using System.Linq;
using System.Text.Json.Serialization;
using TensorStack.Common;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    public sealed class ExtractModel : BaseModel, IDownloadModel
    {
        private ExtractorType _type;
        private BackendType _backend;
        private string _name;
        private PipelineType _pipeline;
        private View[] _viewFilter;
        private int _sampleSize;
        private Normalization _outputNormalization = Normalization.OneToOne;
        private string _inputName;
        private float _inputScale = 1f;
        private float[] _inputMean;
        private float _memorySize = 1;
        private CheckpointComponent _checkpoint;
        private ExtractInputOptions _defaultOptions;
        private ModelStatusType _status;
        private bool _isDefault;
        private string _link;
        private string[] _tags;
        private ModelMetadata _metadata;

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

        public PipelineType Pipeline
        {
            get { return _pipeline; }
            set { SetProperty(ref _pipeline, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public View[] ViewFilter
        {
            get { return _viewFilter; }
            set { SetProperty(ref _viewFilter, value); }
        }

        public ExtractorType Type
        {
            get { return _type; }
            set { SetProperty(ref _type, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int SampleSize
        {
            get { return _sampleSize; }
            set { SetProperty(ref _sampleSize, value); }
        }

        public Normalization OutputNormalization
        {
            get { return _outputNormalization; }
            set { SetProperty(ref _outputNormalization, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string InputName
        {
            get { return _inputName; }
            set { SetProperty(ref _inputName, value); }
        }

        public float InputScale
        {
            get { return _inputScale; }
            set { SetProperty(ref _inputScale, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float[] InputMean
        {
            get { return _inputMean; }
            set { SetProperty(ref _inputMean, value); }
        }

        public float MemorySize
        {
            get { return _memorySize; }
            set { SetProperty(ref _memorySize, value); }
        }

        public CheckpointComponent Checkpoint
        {
            get { return _checkpoint; }
            set { SetProperty(ref _checkpoint, value); }
        }

        public ExtractInputOptions DefaultOptions
        {
            get { return _defaultOptions; }
            set { SetProperty(ref _defaultOptions, value); }
        }

        public ModelStatusType Status
        {
            get { return _status; }
            set { SetProperty(ref _status, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsDefault
        {
            get { return _isDefault; }
            set { SetProperty(ref _isDefault, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Link
        {
            get { return _link; }
            set { SetProperty(ref _link, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[] Tags
        {
            get { return _tags; }
            set { SetProperty(ref _tags, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ModelMetadata Metadata
        {
            get { return _metadata; }
            set { SetProperty(ref _metadata, value); }
        }


        public void Initialize(Settings settings)
        {
            _metadata?.Initialize(settings);
            Status = GetModelStatus(settings);
        }


        /// <summary>
        /// Deletes the checkpoint files, from the model directory and from the model search folders.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public void Delete(Settings settings)
        {
            Checkpoint?.DeleteFiles(settings, settings.DirectoryExtract);
        }


        public string GetDirectory(Settings settings)
        {
            var resolvedCheckpoint = Checkpoint.Resolve(settings, settings.DirectoryExtract);
            if (string.IsNullOrEmpty(resolvedCheckpoint))
                return null;

            if (System.IO.Directory.Exists(resolvedCheckpoint))
                return resolvedCheckpoint;

            return System.IO.Path.GetDirectoryName(resolvedCheckpoint);
        }


        private ModelStatusType GetModelStatus(Settings settings)
        {
            if (Checkpoint == null)
                return ModelStatusType.Available;

            var isValid = Checkpoint.IsInstalled(settings, settings.DirectoryExtract);
            if ((Status == ModelStatusType.Available || Status == ModelStatusType.Unknown) && isValid)
                return ModelStatusType.Installed;
            else if (Status == ModelStatusType.Installed && !isValid)
                return ModelStatusType.Unknown;

            return Status;
        }


        public ExtractModel DeepClone(int id)
        {
            return new ExtractModel
            {
                Id = id,
                Backend = Backend,
                Name = Name,
                Pipeline = Pipeline,
                Type = Type,
                OutputNormalization = OutputNormalization,
                SampleSize = SampleSize,
                InputName = InputName,
                InputScale = InputScale,
                InputMean = InputMean?.ToArray(),
                ViewFilter = ViewFilter?.ToArray(),
                Checkpoint = Checkpoint.DeepClone(),
                DefaultOptions = DefaultOptions.DeepClone(),
                MemorySize = MemorySize,
                Link = Link,
                Tags = Tags?.ToArray(),
                Metadata = Metadata?.DeepClone()
            };
        }
    }
}
