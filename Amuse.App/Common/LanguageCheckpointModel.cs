using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using TensorStack.Common;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    public sealed class LanguageCheckpointModel : BaseModel, ICheckpointModel
    {
        private DataType _type;
        private float _memorySize;
        private bool _isInstalled;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public DataType Type
        {
            get { return _type; }
            set { SetProperty(ref _type, value); NotifyPropertyChanged(nameof(QualityDescription)); }
        }

        [JsonIgnore]
        public string QualityDescription => _type.GetQualityDescription();

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float MemorySize
        {
            get { return _memorySize; }
            set { SetProperty(ref _memorySize, value); }
        }

        [JsonIgnore]
        public bool IsInstalled
        {
            get { return _isInstalled; }
            private set { SetProperty(ref _isInstalled, value); }
        }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CheckpointComponent TextModel { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CheckpointComponent TextModel2 { get; set; }


        public bool IsValid()
        {
            foreach (var component in GetComponents())
            {
                if (!component.IsValid())
                    return false;
            }
            return true;
        }


        /// <summary>
        /// Checks the files of every component are installed and updates <see cref="IsInstalled"/>.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="modelDirectory">The model directory.</param>
        public bool CheckInstall(Settings settings, string modelDirectory)
        {
            IsInstalled = GetComponents().All(x => x.IsInstalled(settings, modelDirectory));
            return _isInstalled;
        }


        public IEnumerable<CheckpointComponent> GetComponents()
        {
            if (TextModel != null) yield return TextModel;
            if (TextModel2 != null) yield return TextModel2;
        }


        public LanguageCheckpointModel DeepClone()
        {
            return new LanguageCheckpointModel
            {
                Type = Type,
                MemorySize = MemorySize,
                TextModel = TextModel?.DeepClone(),
                TextModel2 = TextModel2?.DeepClone()
            };
        }


        /// <summary>
        /// Gets the memory the checkpoint needs on the device, <c>null</c> when its GGUF file is not installed.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="modelDirectory">The model directory.</param>
        /// <param name="contextSize">The context size in tokens, 0 for the trained context.</param>
        /// <param name="cacheType">The type the llama.cpp cache is stored in.</param>
        public LanguageMemorySize GetMemorySize(Settings settings, string modelDirectory, int contextSize, DataType cacheType)
        {
            var modelFile = GetInstalledFile(TextModel, settings, modelDirectory);
            var metadata = GgufMetadata.Read(modelFile);
            if (metadata is null)
                return null;

            var fileSize = GgufMetadata.GetFileSize(modelFile) + GgufMetadata.GetFileSize(GetInstalledFile(TextModel2, settings, modelDirectory));
            return LanguageMemorySize.Create(fileSize, metadata.GetCacheSize(contextSize, cacheType));
        }


        /// <summary>
        /// Gets the context size the checkpoint was trained with, 0 when its GGUF file is not installed.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="modelDirectory">The model directory.</param>
        public int GetContextSize(Settings settings, string modelDirectory)
        {
            var metadata = GgufMetadata.Read(GetInstalledFile(TextModel, settings, modelDirectory));
            return metadata?.ContextLength ?? 0;
        }


        /// <summary>
        /// Gets the main file of an installed component, <c>null</c> when the component is not installed.
        /// </summary>
        /// <param name="component">The component.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="modelDirectory">The model directory.</param>
        private static string GetInstalledFile(CheckpointComponent component, Settings settings, string modelDirectory)
        {
            if (component is null || !component.IsInstalled(settings, modelDirectory))
                return null;

            return component.Resolve(settings, modelDirectory, true);
        }
    }
}
