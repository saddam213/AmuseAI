using Amuse.App.Resources;
using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.LlamaCpp.Tools;
using TensorStack.WPF.Controls;
using TensorStack.WPF.Services;

namespace Amuse.App.Tools
{
    /// <summary>
    /// A tool of the app, a <see cref="ToolBase"/> with what the app shows for it and the access the user has to give before it runs.
    /// </summary>
    public abstract class ToolCallBase : ToolBase
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ToolCallBase"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="httpClient">The HTTP client.</param>
        protected ToolCallBase(Settings settings, HttpClient httpClient)
        {
            Settings = settings;
            HttpClient = httpClient;
        }

        /// <summary>
        /// Gets the tool icon.
        /// </summary>
        public abstract string DisplayIcon { get; }

        /// <summary>
        ///  Gets the tool icon style.
        /// </summary>
        public abstract FontAwesomeIconStyle DisplayIconStyle { get; }

        /// <summary>
        /// Gets the is default enabled.
        /// </summary>
        public abstract bool IsDefault { get; }

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public abstract string DisplayName { get; }

        /// <summary>
        /// Gets the is display order.
        /// </summary>
        public abstract int DisplayOrder { get; }

        /// <summary>
        /// Gets the settings.
        /// </summary>
        protected Settings Settings { get; }

        /// <summary>
        /// Gets the HTTP client.
        /// </summary>
        protected HttpClient HttpClient { get; }


        /// <summary>
        /// Gets the url content as a string, retrying transient connection and server errors.
        /// </summary>
        /// <param name="url">The URL.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        protected async Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
        {
            const int maxAttempts = 3;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await HttpClient.GetStringAsync(url, cancellationToken);
                }
                catch (HttpRequestException ex) when (attempt < maxAttempts && IsTransient(ex))
                {
                    Debug.WriteLine($"[{Name}] Request failed (attempt {attempt}), retrying: {ex.GetBaseException().Message}");
                    await Task.Delay(500 * attempt, cancellationToken);
                }
            }
        }


        /// <summary>
        /// Determines whether the request failure is transient.
        /// </summary>
        /// <param name="exception">The exception.</param>
        private static bool IsTransient(HttpRequestException exception)
        {
            // No status code means the connection failed (reset, TLS handshake, DNS)
            if (exception.StatusCode == null)
                return true;

            var statusCode = (int)exception.StatusCode.Value;
            return statusCode == 408 || statusCode == 429 || statusCode >= 500;
        }


        /// <summary>
        /// Checks the extenal access.
        /// </summary>
        /// <exception cref="System.Exception">ToolCall external access denied.</exception>
        protected async Task CheckExternalAccess()
        {
            if (!Settings.IsExternalToolsAcknowledged)
            {
                var dialogResult = await DialogService.ShowMessageAsync(AppDefault.ToolExternalAccessTitle, string.Format(AppDefault.ToolExternalAccessMessage, DisplayName), TensorStack.WPF.Dialogs.MessageDialogType.YesNo, TensorStack.WPF.Dialogs.MessageBoxIconType.Warning, TensorStack.WPF.Dialogs.MessageBoxStyleType.Warning, true);
                Settings.IsExternalToolsEnabled = dialogResult;
                Settings.IsExternalToolsAcknowledged = dialogResult.DontAskAgain;
                await Settings.SaveAsync();
            }

            if (!Settings.IsExternalToolsEnabled)
                throw new Exception("ToolCall external access denied.");
        }


        /// <summary>
        /// Checks the dangerous access, e.g. running programs or scripts.
        /// </summary>
        /// <param name="action">The action description shown to the user.</param>
        /// <exception cref="System.Exception">ToolCall dangerous access denied.</exception>
        protected async Task CheckDangerousAccess(string action)
        {
            if (!Settings.IsDangerousToolsAcknowledged)
            {
                var dialogResult = await DialogService.ShowMessageAsync(AppDefault.ToolDangerousAccessTitle, string.Format(AppDefault.ToolDangerousAccessMessage, DisplayName, action), TensorStack.WPF.Dialogs.MessageDialogType.YesNo, TensorStack.WPF.Dialogs.MessageBoxIconType.Warning, TensorStack.WPF.Dialogs.MessageBoxStyleType.Warning, true);
                Settings.IsDangerousToolsEnabled = dialogResult;
                Settings.IsDangerousToolsAcknowledged = dialogResult.DontAskAgain;
                await Settings.SaveAsync();
            }

            if (!Settings.IsDangerousToolsEnabled)
                throw new Exception("ToolCall dangerous access denied by the user.");
        }


        /// <summary>
        /// Checks the execute access, e.g. starting applications or opening links, remembered separately from dangerous access.
        /// </summary>
        /// <param name="action">The action description shown to the user.</param>
        /// <exception cref="System.Exception">ToolCall execute access denied.</exception>
        protected async Task CheckExecuteAccess(string action)
        {
            if (!Settings.IsExecuteToolsAcknowledged)
            {
                var dialogResult = await DialogService.ShowMessageAsync(AppDefault.ToolDangerousAccessTitle, string.Format(AppDefault.ToolDangerousAccessMessage, DisplayName, action), TensorStack.WPF.Dialogs.MessageDialogType.YesNo, TensorStack.WPF.Dialogs.MessageBoxIconType.Warning, TensorStack.WPF.Dialogs.MessageBoxStyleType.Warning, true);
                Settings.IsExecuteToolsEnabled = dialogResult;
                Settings.IsExecuteToolsAcknowledged = dialogResult.DontAskAgain;
                await Settings.SaveAsync();
            }

            if (!Settings.IsExecuteToolsEnabled)
                throw new Exception("ToolCall execute access denied by the user.");
        }
    }
}
