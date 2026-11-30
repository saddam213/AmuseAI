using System.Collections.Generic;


namespace Amuse.Common
{
    public sealed record PipelineLoadOptions
    {
        public string Template { get; set; }
        public string ModelType { get; set; }
        public PipelineType Pipeline { get; set; }
        public ProcessType ProcessType { get; set; }
        public string DeviceName { get; set; }
        public long DeviceLuid { get; set; }
        public bool IsLegacyDeviceDetection { get; set; }
        public string LoraAdapterPath { get; set; }
        public List<LoraConfig> LoraAdapters { get; set; }
        public ControlNetConfig ControlNet { get; set; }
        public MemoryModeType MemoryMode { get; set; }
        public CheckpointConfig CheckpointConfig { get; set; }
        public ExecutionOptions ExecutionOptions { get; set; }
        public UpscaleConfig UpscaleConfig { get; set; }
        public ExtractConfig ExtractConfig { get; set; }
    }
}
