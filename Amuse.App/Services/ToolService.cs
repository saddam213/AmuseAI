using Amuse.App.Common;
using Amuse.App.Tools;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.WPF.Services;

namespace Amuse.App.Services
{
    public class ToolService : IToolService
    {
        private readonly Dictionary<string, ToolCallBase> _toolDefinitions;
        private readonly HttpClient _httpClient;
        private readonly IMcpService _mcpService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ToolService"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="mcpService">The MCP service.</param>
        /// <param name="hardwareService">The hardware service.</param>
        /// <param name="historyService">The history service.</param>
        public ToolService(Settings settings, IMcpService mcpService, IHardwareService hardwareService, IHistoryService historyService)
        {
            _mcpService = mcpService;
            _httpClient = ToolHelper.CreateHttpClient(settings.UserAgent);
            _toolDefinitions = RegisterTools(settings, _httpClient, hardwareService, historyService);
            MarkdownConverter.ToolNameResolver = GetDisplayName;
        }

        /// <summary>
        /// Occurs when the tools of the MCP servers change.
        /// </summary>
        public event EventHandler ToolsChanged
        {
            add { _mcpService.ToolsChanged += value; }
            remove { _mcpService.ToolsChanged -= value; }
        }

        /// <summary>
        /// Gets the tool names.
        /// </summary>
        public IReadOnlyCollection<ToolCallBase> ToolDefinitions => _toolDefinitions.Values;

        /// <summary>
        /// Gets the MCP servers, the tools of a connected server are enabled together.
        /// </summary>
        public ObservableCollection<McpServerModel> McpServers => _mcpService.Servers;


        /// <summary>
        /// Gets the tools the user enabled, the built-in tools and the tools of the connected MCP servers.
        /// </summary>
        /// <param name="options">The options.</param>
        public ToolCallBase[] GetTools(GenerateInputOptions options)
        {
            if (options.SelectedTools is null)
                return [];

            return _toolDefinitions.Values
                  .Concat(GetMcpTools())
                  .Where(x => options.SelectedTools.Contains(x.Name))
                  .ToArray();
        }


        /// <summary>
        /// Connects the MCP servers that are enabled and not connected yet.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            return _mcpService.ConnectAsync(cancellationToken);
        }


        /// <summary>
        /// Gets the display name of a tool for the label of a tool call in a conversation, <c>null</c> for a tool that is not known.
        /// </summary>
        /// <param name="name">The tool name.</param>
        private string GetDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            if (_toolDefinitions.TryGetValue(name, out var toolDefinition))
                return toolDefinition.DisplayName;

            return GetMcpTools().FirstOrDefault(x => x.Name == name)?.DisplayName;
        }


        /// <summary>
        /// Gets the tools of the connected MCP servers, a tool with the name of a built-in tool is left out.
        /// </summary>
        private IEnumerable<McpToolCall> GetMcpTools()
        {
            return _mcpService.GetTools().Where(x => !_toolDefinitions.ContainsKey(x.Name));
        }


        /// <summary>
        /// Registers the tools.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="httpClient">The HTTP client.</param>
        /// <param name="hardwareService">The hardware service.</param>
        /// <param name="historyService">The history service.</param>
        private static Dictionary<string, ToolCallBase> RegisterTools(Settings settings, HttpClient httpClient, IHardwareService hardwareService, IHistoryService historyService)
        {
            ToolCallBase[] tools =
            [
                new ApplicationTool(settings, httpClient),
                new CalculatorTool(settings, httpClient),
                new DateTimeTool(settings, httpClient),
                new FileReadTool(settings, httpClient),
                new FileSearchTool(settings, httpClient),
                new FileWriteTool(settings, httpClient),
                new ScreenshotTool(settings, httpClient, historyService),
                new SystemInfoTool(settings, httpClient, hardwareService),
                new WeatherTool(settings, httpClient),
                new WebPageTool(settings, httpClient),
                new WebSearchTool(settings, httpClient),
                new WikipediaTool(settings, httpClient),
                new WorldNewsTool(settings, httpClient)
            ];
            return tools.ToDictionary(k => k.Name, v => v);
        }
    }


    public interface IToolService
    {
        event EventHandler ToolsChanged;
        IReadOnlyCollection<ToolCallBase> ToolDefinitions { get; }
        ObservableCollection<McpServerModel> McpServers { get; }
        ToolCallBase[] GetTools(GenerateInputOptions options);
        Task ConnectAsync(CancellationToken cancellationToken = default);
    }
}
