using Amuse.Common;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Amuse.App.Common
{
    public sealed record GenerateDefaultOptions
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float GuidanceScale { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float GuidanceScale2 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Steps { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Steps2 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Height { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Width { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Frames { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float FrameRate { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsFrameRateEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int FrameChunk { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int FrameChunkOverlap { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int NoiseCondition { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float Strength { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ClipSkip { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float MoeBoundary { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public SamplerType Sampler { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SamplerInputOptions[] Samplers { get; set; }

        /// <summary>
        /// The schedulers the model takes, null for every scheduler.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SchedulerType[] Schedulers { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Channels { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int SampleRate { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int MaxFrames { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsVaeTilingEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsVaeSlicingEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsFirstFrameLastFrameEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int MinLength { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int MaxLength { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int MaxLength2 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float Duration { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int BPM { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Lyrics { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float Speed { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float SilenceDuration { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int NoRepeatNgramSize { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsSamplingEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsThinkingEnabled { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Beams { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int TopK { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float TopP { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float Temperature { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float LengthPenalty { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public EarlyStopping EarlyStopping { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float TopH { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float MinP { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float TypicalP { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float RepetitionPenalty { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float PresencePenalty { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ChunkSize { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Task { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[] Tasks { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public LanguageType Language { get; set; } = LanguageType.English;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LanguageType[] Languages { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public CacheType CacheType { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int InputImageMaxCount { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int InputAudioMaxCount { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int InputVideoMaxCount { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int LatentUpscaleSteps { get; set; } = 4;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float LatentUpscaleStrength { get; set; } = 0.7f;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int LatentUpscaleTileSize { get; set; } = 128;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsToolCallsSupported { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsLiveSupported { get; set; }

        public GenerateDefaultOptions DeepClone()
        {
            return new GenerateDefaultOptions
            {
                Width = Width,
                Height = Height,
                Steps = Steps,
                Steps2 = Steps2,
                GuidanceScale = GuidanceScale,
                GuidanceScale2 = GuidanceScale2,
                Frames = Frames,
                FrameRate = FrameRate,
                IsFrameRateEnabled = IsFrameRateEnabled,
                SampleRate = SampleRate,
                FrameChunk = FrameChunk,
                FrameChunkOverlap = FrameChunkOverlap,
                MaxFrames = MaxFrames,
                NoiseCondition = NoiseCondition,
                ClipSkip = ClipSkip,
                MoeBoundary = MoeBoundary,
                Sampler = Sampler,
                Samplers = Samplers.Copy(),
                Schedulers = Schedulers?.ToArray(),
                Strength = Strength,
                IsVaeSlicingEnabled = IsVaeSlicingEnabled,
                IsVaeTilingEnabled = IsVaeTilingEnabled,
                IsFirstFrameLastFrameEnabled = IsFirstFrameLastFrameEnabled,
                MaxLength = MaxLength,
                MaxLength2 = MaxLength2,
                Channels = Channels,
                Beams = Beams,
                BPM = BPM,
                Lyrics = Lyrics,
                ChunkSize = ChunkSize,
                Duration = Duration,
                EarlyStopping = EarlyStopping,
                LengthPenalty = LengthPenalty,
                MinLength = MinLength,
                NoRepeatNgramSize = NoRepeatNgramSize,
                SilenceDuration = SilenceDuration,
                Speed = Speed,
                Task = Task,
                Tasks = Tasks?.ToArray(),
                Temperature = Temperature,
                TopK = TopK,
                TopP = TopP,
                Language = Language,
                Languages = Languages?.ToArray(),
                IsSamplingEnabled = IsSamplingEnabled,
                IsThinkingEnabled = IsThinkingEnabled,
                RepetitionPenalty = RepetitionPenalty,
                PresencePenalty = PresencePenalty,
                TopH = TopH,
                MinP = MinP,
                TypicalP = TypicalP,
                CacheType = CacheType,
                InputAudioMaxCount = InputAudioMaxCount,
                InputImageMaxCount = InputImageMaxCount,
                InputVideoMaxCount = InputVideoMaxCount,
                IsToolCallsSupported = IsToolCallsSupported,
                IsLiveSupported = IsLiveSupported,
                LatentUpscaleSteps = LatentUpscaleSteps,
                LatentUpscaleStrength = LatentUpscaleStrength,
                LatentUpscaleTileSize = LatentUpscaleTileSize
            };
        }

        public bool Equals(GenerateDefaultOptions other) => ReferenceEquals(this, other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
    }
}
