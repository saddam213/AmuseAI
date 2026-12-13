namespace Amuse.App.Common
{
    /// <summary>
    /// The kind of pipeline that loaded a model, one per backend host. A diffusion pipeline loads its upscaler and extractor in the services the upscale and extract views use.
    /// </summary>
    public enum ModelOwnerType
    {
        None = 0,
        Diffusion = 1,
        Language = 2,
        Upscale = 3,
        Extract = 4,
        Audio = 6,
        Speech = 7,
        Transcribe = 8,
        Assistant = 9,
        Interpolate = 10,
        Segment = 11
    }
}
