using Amuse.App.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.LlamaCpp.Tools;
using TensorStack.WPF.Controls;
using WebLookup;

namespace Amuse.App.Tools
{
    public sealed class WebSearchTool : ToolCallBase
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WebSearchTool"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="httpClient">The HTTP client.</param>
        public WebSearchTool(Settings settings, HttpClient httpClient)
            : base(settings, httpClient) { }

        /// <summary>
        /// Gets the tool name.
        /// </summary>
        public override string Name => "web_search";

        /// <summary>
        /// Gets the tool description.
        /// </summary>
        public override string Description => "Search the public web for relevant, authoritative, and up-to-date information.";

        /// <summary>
        /// Gets the is default enabled.
        /// </summary>
        public override bool IsDefault => false;

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public override string DisplayName => AppDefault.ToolWebSearch;

        /// <summary>
        /// Gets the tool icon.
        /// </summary>
        public override string DisplayIcon => "e8a6";

        /// <summary>
        ///  Gets the tool icon style.
        /// </summary>
        public override FontAwesomeIconStyle DisplayIconStyle { get; } = FontAwesomeIconStyle.SharpLight;

        /// <summary>
        /// Gets the is display order.
        /// </summary>
        public override int DisplayOrder => 30;

        /// <summary>
        /// Gets the instructions on when to use the tool.
        /// </summary>
        public override string Instructions => "Use this tool when an answer requires current, or externally verifiable information, or when you need to find a specific website or page. Results contain short snippets; use the web_page tool with a result url to read the full page. Do not use it when existing knowledge is sufficient.";

        /// <summary>
        /// Gets the parameters of the tool.
        /// </summary>
        public override IReadOnlyList<ToolParameter> Parameters { get; } =
        [
            new ToolParameter("query", ToolParameterType.String, "The search query", true),
            new ToolParameter("count", ToolParameterType.Integer, "The maximum number of search results to return.") { DefaultValue = 5 }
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
                var query = call.GetArgument<string>("query");
                var count = call.GetArgumentOrDefault("count", 5);
                var providers = GetProviders();
                using (var provider = new WebSearchClient(providers))
                {
                    var results = await provider.SearchAsync(query, new WebSearchOptions { MaxResultsPerProvider = count }, cancellationToken);
                    return SuccessResult(results);
                }
            }
            catch (Exception ex)
            {
                return ErrorResult(ex);
            }
        }


        /// <summary>
        /// Gets the search provider, using the first configured provider by priority.
        /// </summary>
        private ISearchProvider[] GetProviders()
        {
            // Tavily
            var tavilyToken = GetToken("Tavily");
            if (!string.IsNullOrEmpty(tavilyToken))
                return [new TavilySearchProvider(new TavilySearchOptions { ApiKey = tavilyToken })];

            // SearchApi
            var searchApiToken = GetToken("SearchApi");
            if (!string.IsNullOrEmpty(searchApiToken))
                return [new SearchApiProvider(new SearchApiOptions { ApiKey = searchApiToken })];

            // Fallback to DuckDuckGo (no API key required, but results are poor)
            return [new DuckDuckGoSearchProvider(new DuckDuckGoSearchOptions())];
        }


        /// <summary>
        /// Gets the access token value.
        /// </summary>
        /// <param name="name">The token name.</param>
        private string GetToken(string name)
        {
            return Settings.AccessTokens?.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(x.Token))?.Token;
        }
    }
}
