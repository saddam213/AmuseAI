using Amuse.App.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.LlamaCpp.Tools;
using TensorStack.WPF.Controls;

namespace Amuse.App.Tools
{
    public sealed class WorldNewsTool : RssFeedToolBase
    {
        private static Feed[] _newsFeeds;

        /// <summary>
        /// Initializes a new instance of the <see cref="WorldNewsTool"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="httpClient">The HTTP client.</param>
        public WorldNewsTool(Settings settings, HttpClient httpClient)
            : base(settings, httpClient)
        {
            _newsFeeds ??=
            [
                new Feed("Sky News","https://feeds.skynews.com/feeds/rss/home.xml"),
                new Feed("BBC News","https://feeds.bbci.co.uk/news/world/rss.xml"),
                new Feed("The Guardian","https://www.theguardian.com/world/rss"),
            ];
        }

        /// <summary>
        /// Gets the tool name.
        /// </summary>
        public override string Name => "world_news";

        /// <summary>
        /// Gets the tool description.
        /// </summary>
        public override string Description => "Get the latest world news from multiple news sources, including Sky News, BBC News, and The Guardian.";

        /// <summary>
        /// Gets the is default enabled.
        /// </summary>
        public override bool IsDefault => false;

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public override string DisplayName => AppDefault.ToolWorldNews;

        /// <summary>
        /// Gets the tool icon.
        /// </summary>
        public override string DisplayIcon => "f1ea";

        /// <summary>
        ///  Gets the tool icon style.
        /// </summary>
        public override FontAwesomeIconStyle DisplayIconStyle { get; } = FontAwesomeIconStyle.SharpLight;

        /// <summary>
        /// Gets the is display order.
        /// </summary>
        public override int DisplayOrder => 40;

        /// <summary>
        /// Gets the instructions on when to use the tool.
        /// </summary>
        public override string Instructions => "Use this tool for current world news and recent international developments.";

        /// <summary>
        /// Gets the parameters of the tool.
        /// </summary>
        public override IReadOnlyList<ToolParameter> Parameters { get; } =
        [
            new ToolParameter("source", ToolParameterType.String, "The news source to retrieve stories from.") { Values = ["all", "sky_news", "bbc_news", "the_guardian"], DefaultValue = "all" },
            new ToolParameter("count", ToolParameterType.Integer, "The maximum number of news stories to return from each source.") { DefaultValue = 5 }
        ];

        /// <summary>
        /// Executes the tool.
        /// </summary>
        /// <param name="call">The call with the arguments of the model.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        public override async Task<string> ExecuteAsync(ToolCall call, CancellationToken cancellationToken = default)
        {
            try
            {
                await CheckExternalAccess();
                var count = call.GetArgumentOrDefault("count", 5);
                var source = call.GetArgumentOrDefault("source", "all");
                var feeds = source switch
                {
                    "sky_news" => _newsFeeds.Where(x => x.Source == "Sky News"),
                    "bbc_news" => _newsFeeds.Where(x => x.Source == "BBC News"),
                    "the_guardian" => _newsFeeds.Where(x => x.Source == "The Guardian"),
                    _ => _newsFeeds
                };

                var results = await GetFeedsAsync(feeds, count, cancellationToken);
                return SuccessResult(results);
            }
            catch (Exception ex)
            {
                return ErrorResult(ex);
            }
        }
    }
}
