using TensorStack.Common;

namespace Amuse.Common
{
    /// <summary>
    /// The extract model configuration sent to a backend host when an extract pipeline loads.
    /// </summary>
    public sealed record ExtractConfig
    {
        public ExtractType Type { get; set; }
        public DeviceType DeviceType { get; set; }
        public string ModelPath { get; set; }
        public int SampleSize { get; set; }
        public Normalization OutputNormalization { get; set; } = Normalization.OneToOne;
        public string InputName { get; set; }
        public float InputScale { get; set; } = 1f;
        public float[] InputMean { get; set; }
    }
}
