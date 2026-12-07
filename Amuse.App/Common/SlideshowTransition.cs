using Amuse.App.Resources;
using System.ComponentModel.DataAnnotations;

namespace Amuse.App.Common
{
    /// <summary>
    /// The transition between two slides.
    /// </summary>
    public enum SlideshowTransition
    {
        [Display(Name = "SlideshowTransition0", ResourceType = typeof(AppEnums))]
        None = 0,

        [Display(Name = "SlideshowTransition1", ResourceType = typeof(AppEnums))]
        Crossfade = 1,

        [Display(Name = "SlideshowTransition2", ResourceType = typeof(AppEnums))]
        FadeBlack = 2,

        [Display(Name = "SlideshowTransition3", ResourceType = typeof(AppEnums))]
        Slide = 3,

        [Display(Name = "SlideshowTransition4", ResourceType = typeof(AppEnums))]
        Zoom = 4
    }
}
