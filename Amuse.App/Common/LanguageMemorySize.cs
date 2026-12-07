namespace Amuse.App.Common
{
    /// <summary>
    /// The memory in GB a GGUF language model needs on the device: the model, its files and the compute buffers, and the llama.cpp cache.
    /// The catalog memory sizes come from <see cref="Create"/> too, for the <see cref="CatalogContextSize"/>.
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
        /// The compute buffers llama.cpp allocates on the device besides the weights and the cache, 300 to 600 MB in llama-fit-params.
        /// </summary>
        public const long ComputeSize = 512L * 1024 * 1024;

        private const float GB = 1024f * 1024f * 1024f;

        public float TotalSize => ModelSize + CacheSize;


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
