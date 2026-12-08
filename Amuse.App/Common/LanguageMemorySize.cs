using System;

namespace Amuse.App.Common
{
    /// <summary>
    /// The memory in GB a GGUF language model needs on the device: the model and the llama.cpp cache.
    /// </summary>
    /// <param name="ModelSize">The memory of the model files and the compute buffers, in GB.</param>
    /// <param name="CacheSize">The memory of the cache, in GB.</param>
    public sealed record LanguageMemorySize(float ModelSize, float CacheSize)
    {
        /// <summary>
        /// The context size the catalog and the language model wizard give the memory size of a model for.
        /// </summary>
        public const int CatalogContextSize = 8192;

        /// <summary>
        /// The compute buffers llama.cpp allocates on the device besides the weights and the cache.
        /// </summary>
        public const long ComputeSize = 512L * 1024 * 1024;

        private const float GB = 1024f * 1024f * 1024f;

        public float TotalSize => ModelSize + CacheSize;


        /// <summary>
        /// Gets the context size llama.cpp allocates when a model is loaded with the execution options.
        /// </summary>
        /// <param name="options">The execution options, null for the defaults.</param>
        /// <param name="minimumSize">The model's minimum initial context size, 0 for none.</param>
        public static int GetInitialContextSize(ExecutionOptionsModel options, int minimumSize)
        {
            var contextSize = options?.ContextSize ?? ExecutionOptionsModel.DefaultContextSize;
            var initialContextSize = Math.Max(options?.InitialContextSize ?? ExecutionOptionsModel.DefaultInitialContextSize, minimumSize);
            return contextSize > 0 ? Math.Min(contextSize, initialContextSize) : initialContextSize;
        }


        /// <summary>
        /// Creates the memory size of a model from the size of its files and the size of its cache.
        /// </summary>
        /// <param name="fileSize">The size of the model files in bytes.</param>
        /// <param name="cacheSize">The size of the cache in bytes.</param>
        public static LanguageMemorySize Create(long fileSize, long cacheSize)
        {
            return new LanguageMemorySize((fileSize + ComputeSize) / GB, cacheSize / GB);
        }
    }
}
