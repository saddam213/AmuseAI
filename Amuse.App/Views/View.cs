using Amuse.App.Common;
using Amuse.App.Resources;
using Amuse.Common;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Amuse.App.Views
{
    public enum View
    {
        Home = 0,
        SettingsGeneral = 50,
        SettingsEnvironment = 51,
        SettingsImage = 52,
        SettingsLoraAdapter = 53,
        SettingsControlNet = 54,
        SettingsExtract = 55,
        SettingsUpscale = 56,
        SettingsComponent = 58,
        SettingsLanguage = 59,
        SettingsVideo = 60,
        SettingsAudio = 61,
        SettingsTool = 62,

        [Display(Name = nameof(AppDefault.Menu_TextToImage), ResourceType = typeof(AppDefault))]
        TextToImage = 100,
        [Display(Name = nameof(AppDefault.Menu_ImageToImage), ResourceType = typeof(AppDefault))]
        ImageToImage = 101,
        [Display(Name = nameof(AppDefault.Menu_ImageEdit), ResourceType = typeof(AppDefault))]
        ImageEdit = 102,
        [Display(Name = nameof(AppDefault.Menu_ImageInpaint), ResourceType = typeof(AppDefault))]
        ImageInpaint = 103,
        [Display(Name = nameof(AppDefault.Menu_PaintToImage), ResourceType = typeof(AppDefault))]
        PaintToImage = 104,
        [Display(Name = nameof(AppDefault.Menu_ImageOutpaint), ResourceType = typeof(AppDefault))]
        ImageOutpaint = 105,

        [Display(Name = nameof(AppDefault.Menu_ImageUpscale), ResourceType = typeof(AppDefault))]
        ImageUpscale = 150,
        [Display(Name = nameof(AppDefault.Menu_ImageExtract), ResourceType = typeof(AppDefault))]
        ImageExtract = 151,
        [Display(Name = nameof(AppDefault.Menu_ImageCompose), ResourceType = typeof(AppDefault))]
        ImageCompose = 152,
        [Display(Name = nameof(AppDefault.Menu_ImageSlideshow), ResourceType = typeof(AppDefault))]
        ImageSlideshow = 153,

        [Display(Name = nameof(AppDefault.Menu_TextToVideo), ResourceType = typeof(AppDefault))]
        TextToVideo = 200,
        [Display(Name = nameof(AppDefault.Menu_ImageToVideo), ResourceType = typeof(AppDefault))]
        ImageToVideo = 201,
        [Display(Name = nameof(AppDefault.Menu_VideoToVideo), ResourceType = typeof(AppDefault))]
        VideoToVideo = 202,
        [Display(Name = nameof(AppDefault.Menu_FrameToFrame), ResourceType = typeof(AppDefault))]
        FrameToFrame = 203,
        [Display(Name = nameof(AppDefault.Menu_MediaToVideo), ResourceType = typeof(AppDefault))]
        MediaToVideo = 204,
        [Display(Name = nameof(AppDefault.Menu_VideoUpscale), ResourceType = typeof(AppDefault))]
        VideoUpscale = 250,
        [Display(Name = nameof(AppDefault.Menu_VideoExtract), ResourceType = typeof(AppDefault))]
        VideoExtract = 251,
        [Display(Name = nameof(AppDefault.Menu_VideoInterpolate), ResourceType = typeof(AppDefault))]
        VideoInterpolate = 252,
        [Display(Name = nameof(AppDefault.Menu_VideoCompose), ResourceType = typeof(AppDefault))]
        VideoCompose = 253,

        [Display(Name = nameof(AppDefault.Menu_TextToAudio), ResourceType = typeof(AppDefault))]
        TextToAudio = 300,
        [Display(Name = nameof(AppDefault.Menu_AudioToText), ResourceType = typeof(AppDefault))]
        AudioToText = 301,
        [Display(Name = nameof(AppDefault.Menu_TextToMusic), ResourceType = typeof(AppDefault))]
        TextToMusic = 302,
        [Display(Name = nameof(AppDefault.Menu_AudioToMusic), ResourceType = typeof(AppDefault))]
        AudioToMusic = 303,
        [Display(Name = nameof(AppDefault.Menu_VoiceClone), ResourceType = typeof(AppDefault))]
        VoiceClone = 304,
        [Display(Name = nameof(AppDefault.Menu_AudioCompose), ResourceType = typeof(AppDefault))]
        AudioCompose = 350,

        [Display(Name = nameof(AppDefault.Menu_TextInstruct), ResourceType = typeof(AppDefault))]
        TextInstruct = 400,
        [Display(Name = nameof(AppDefault.Menu_TextConverse), ResourceType = typeof(AppDefault))]
        TextConverse = 401,
        [Display(Name = nameof(AppDefault.Menu_ImageToText), ResourceType = typeof(AppDefault))]
        ImageToText = 410,

        [Display(Name = nameof(AppDefault.Recent), ResourceType = typeof(AppDefault))]
        Recent = 1000,
        Gallery = 1001,
        Models = 1002
    }

    public enum ViewCategory
    {
        Other = 0,
        Settings = 1,
        Image = 10,
        Video = 20,
        Audio = 30,
        Text = 40
    }

    public static class ViewManager
    {

        private static readonly Dictionary<ViewCategory, View> CurrentViewMap = new Dictionary<ViewCategory, View>
        {
            {ViewCategory.Other, View.Gallery },
            {ViewCategory.Settings, View.SettingsGeneral },
            {ViewCategory.Image, View.TextToImage },
            {ViewCategory.Video, View.TextToVideo },
            {ViewCategory.Audio, View.TextToAudio },
            {ViewCategory.Text, View.TextConverse }
        };


        private static readonly Dictionary<View, ViewCategory> ViewCategoryMap = new Dictionary<View, ViewCategory>
        {
            // General
            { View.Home, ViewCategory.Other  },
            { View.Gallery, ViewCategory.Other  },
            { View.Models, ViewCategory.Other  },

            // Settings
            { View.SettingsGeneral, ViewCategory.Settings  },
            { View.SettingsEnvironment, ViewCategory.Settings  },
            { View.SettingsImage, ViewCategory.Settings  },
            { View.SettingsVideo, ViewCategory.Settings  },
            { View.SettingsAudio, ViewCategory.Settings  },
            { View.SettingsLoraAdapter , ViewCategory.Settings  },
            { View.SettingsControlNet, ViewCategory.Settings  },
            { View.SettingsExtract , ViewCategory.Settings  },
            { View.SettingsUpscale , ViewCategory.Settings  },
            { View.SettingsComponent , ViewCategory.Settings  },
            { View.SettingsLanguage , ViewCategory.Settings  },
            { View.SettingsTool , ViewCategory.Settings  },

            // Image
            { View.TextToImage, ViewCategory.Image  },
            { View.ImageToImage, ViewCategory.Image  },
            { View.ImageEdit, ViewCategory.Image  },
            { View.ImageInpaint, ViewCategory.Image  },
            { View.ImageOutpaint, ViewCategory.Image  },
            { View.PaintToImage, ViewCategory.Image  },
            { View.ImageExtract, ViewCategory.Image  },
            { View.ImageUpscale, ViewCategory.Image  },
            { View.ImageCompose, ViewCategory.Image  },
            { View.ImageSlideshow, ViewCategory.Image  },

            // Video
            { View.TextToVideo, ViewCategory.Video  },
            { View.ImageToVideo, ViewCategory.Video  },
            { View.VideoToVideo, ViewCategory.Video  },
            { View.FrameToFrame, ViewCategory.Video  },
            { View.MediaToVideo, ViewCategory.Video  },
            { View.VideoExtract, ViewCategory.Video  },
            { View.VideoUpscale, ViewCategory.Video  },
            { View.VideoInterpolate, ViewCategory.Video },
            { View.VideoCompose, ViewCategory.Video  },

             // Audio
            { View.TextToMusic, ViewCategory.Audio  },
            { View.AudioToMusic, ViewCategory.Audio  },
            { View.TextToAudio, ViewCategory.Audio  },
            { View.VoiceClone, ViewCategory.Audio  },
            { View.AudioToText, ViewCategory.Audio  },
            { View.AudioCompose, ViewCategory.Audio  },

            // Text
            { View.TextInstruct, ViewCategory.Text  },
            { View.TextConverse, ViewCategory.Text  },
            { View.ImageToText, ViewCategory.Text  },
        };


        internal static View GetCurrentView(ViewCategory category)
        {
            return CurrentViewMap[category];
        }


        internal static ViewCategory SetCurrentView(View view)
        {
            var category = ViewCategoryMap[view];
            CurrentViewMap[category] = view;
            return category;
        }


        internal static ViewCategory GetViewCategory(View view)
        {
            return ViewCategoryMap[view];
        }


        /// <summary>
        /// Gets the view that runs the process type.
        /// </summary>
        /// <param name="processType">Type of the process.</param>
        internal static View GetView(ProcessType processType)
        {
            return processType switch
            {
                ProcessType.TextToImage => View.TextToImage,
                ProcessType.ImageToImage => View.ImageToImage,
                ProcessType.ImageEdit => View.ImageEdit,
                ProcessType.ImageInpaint => View.ImageInpaint,
                ProcessType.ImageControlNet => View.TextToImage,
                ProcessType.ImageToImageControlNet => View.ImageToImage,
                ProcessType.TextToVideo => View.TextToVideo,
                ProcessType.ImageToVideo => View.ImageToVideo,
                ProcessType.VideoToVideo => View.VideoToVideo,
                ProcessType.MediaToVideo => View.MediaToVideo,
                ProcessType.TextToAudio => View.TextToAudio,
                ProcessType.AudioToText => View.AudioToText,
                ProcessType.TextToText => View.TextInstruct,
                ProcessType.ImageToText => View.ImageToText,
                _ => View.Models
            };
        }


        /// <summary>
        /// Gets the view a model opens in, its first view filter or the view of its first process type.
        /// </summary>
        /// <param name="model">The model.</param>
        internal static View GetView(IGenerateModel model)
        {
            if (model.ViewFilter is { Length: > 0 })
                return model.ViewFilter[0];

            if (model.ProcessTypes is { Length: > 0 })
                return GetView(model.ProcessTypes[0]);

            return View.Models;
        }
    }
}
