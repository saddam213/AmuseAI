using Amuse.App.Resources;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TensorStack.LlamaCpp.Tools;
using TensorStack.WPF.Controls;

namespace Amuse.App.Tools
{
    public sealed class FileWriteTool : ToolCallBase
    {
        private const int MaxContentLength = 4 * 1024 * 1024;
        private const int MaxFileNameLength = 100;
        private const string DefaultExtension = ".txt";

        /// <summary>
        /// Initializes a new instance of the <see cref="FileWriteTool"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="httpClient">The HTTP client.</param>
        public FileWriteTool(Settings settings, HttpClient httpClient)
            : base(settings, httpClient) { }

        /// <summary>
        /// Gets the tool name.
        /// </summary>
        public override string Name => "file_write";

        /// <summary>
        /// Gets the tool description.
        /// </summary>
        public override string Description => "Save text content as a new file for the user, such as a document, code, data (CSV, JSON, XML), a web page or an SVG image.";

        /// <summary>
        /// Gets the is default enabled.
        /// </summary>
        public override bool IsDefault => false;

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public override string DisplayName => AppDefault.ToolFileWrite;

        /// <summary>
        /// Gets the tool icon.
        /// </summary>
        public override string DisplayIcon => "f31c";

        /// <summary>
        ///  Gets the tool icon style.
        /// </summary>
        public override FontAwesomeIconStyle DisplayIconStyle { get; } = FontAwesomeIconStyle.SharpLight;

        /// <summary>
        /// Gets the is display order.
        /// </summary>
        public override int DisplayOrder => 12;

        /// <summary>
        /// Gets the instructions on when to use the tool.
        /// </summary>
        public override string Instructions => "Use this tool when the user asks for a file, or when the result is better delivered as a file than as a reply. The saved file is shown to the user with your reply, so do not repeat its content. An existing file is never replaced, the returned Path is the file that was saved.";

        /// <summary>
        /// Gets the parameters of the tool.
        /// </summary>
        public override IReadOnlyList<ToolParameter> Parameters { get; } =
        [
            new ToolParameter("filename", ToolParameterType.String, "The file name with its extension, e.g. report.md, data.csv, logo.svg. A name only, without a folder.", true),
            new ToolParameter("content", ToolParameterType.String, "The complete text content of the file.", true)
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
                var filename = GetFileName(GetText(call, "filename"));
                var content = GetText(call, "content");
                if (string.IsNullOrEmpty(content))
                    throw new ArgumentException("The content is empty.");
                if (content.Length > MaxContentLength)
                    throw new NotSupportedException("The content is too large to save as a file.");

                var directory = Settings.DirectoryFiles;
                var path = GetUniquePath(directory, filename);
                await CheckDangerousAccess(string.Format(AppDefault.ToolActionWriteFile, path));

                Directory.CreateDirectory(directory);
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    await writer.WriteAsync(content.AsMemory(), cancellationToken);
                }

                call.OutputFiles.Add(path);
                return SuccessResult(new FileWriteResult(path, new FileInfo(path).Length));
            }
            catch (Exception ex)
            {
                return ErrorResult(ex);
            }
        }


        /// <summary>
        /// Gets an argument as text, a model can pass a name that is a number or the content of a data file as JSON instead of a string.
        /// </summary>
        /// <param name="call">The call.</param>
        /// <param name="name">The argument name.</param>
        private static string GetText(ToolCall call, string name)
        {
            if (!call.Arguments.TryGetValue(name, out var argument))
                throw new ArgumentNullException(name);

            return argument.ValueKind == JsonValueKind.String
                ? argument.GetString()
                : argument.GetRawText();
        }


        /// <summary>
        /// Gets a safe file name, any folder is removed and invalid characters are replaced. A dot file (.gitignore) keeps its name.
        /// </summary>
        /// <param name="filename">The file name the model asked for.</param>
        /// <exception cref="System.ArgumentException">The file name is not valid.</exception>
        private static string GetFileName(string filename)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var name = (filename ?? string.Empty).Trim().Trim('"').Replace('/', '\\');
            name = name[(name.LastIndexOf('\\') + 1)..];
            name = new string(name.Select(x => invalidChars.Contains(x) ? '_' : x).ToArray()).Trim(' ').TrimEnd(' ', '.');
            if (name.Trim('.').Length == 0)
                throw new ArgumentException($"'{filename}' is not a valid file name.");

            if (name[0] == '.' && name.IndexOf('.', 1) < 0)
                return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;

            var extension = Path.GetExtension(name);
            if (extension.Length < 2 || extension.Length > 12)
                extension = DefaultExtension;
            else
                name = name[..^extension.Length];

            name = name.TrimEnd(' ', '.');
            if (name.Length == 0 || IsReservedName(name))
                name = "File_" + name;
            if (name.Length > MaxFileNameLength)
                name = name[..MaxFileNameLength].TrimEnd(' ', '.');

            return name + extension;
        }


        /// <summary>
        /// Determines whether the name is a Windows device name, e.g. CON or COM1.
        /// </summary>
        /// <param name="name">The file name without extension.</param>
        private static bool IsReservedName(string name)
        {
            var deviceName = name.Split('.')[0].Trim().ToUpperInvariant();
            if (deviceName is "CON" or "PRN" or "AUX" or "NUL")
                return true;

            return deviceName.Length == 4
                && (deviceName.StartsWith("COM", StringComparison.Ordinal) || deviceName.StartsWith("LPT", StringComparison.Ordinal))
                && char.IsDigit(deviceName[3]);
        }


        /// <summary>
        /// Gets a path in the directory that does not exist yet, a number is added to the name when it is taken.
        /// </summary>
        /// <param name="directory">The directory.</param>
        /// <param name="filename">The file name.</param>
        private static string GetUniquePath(string directory, string filename)
        {
            var path = Path.Combine(directory, filename);
            var name = Path.GetFileNameWithoutExtension(filename);
            var extension = Path.GetExtension(filename);
            for (int i = 2; File.Exists(path) || Directory.Exists(path); i++)
            {
                path = Path.Combine(directory, $"{name} ({i}){extension}");
            }
            return path;
        }


        /// <summary>
        /// FileWriteResult structure.
        /// </summary>
        private sealed record FileWriteResult(string Path, long Size);
    }
}
