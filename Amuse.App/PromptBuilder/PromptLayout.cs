using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// A structured prompt: the description of the whole image, its background and the elements that are placed in boxes.
    /// It is written as the JSON object a pipeline was trained on, and read back from one so a prompt can be edited again.
    /// </summary>
    public sealed class PromptLayout
    {
        private const double MinimumSize = 0.01;
        private const string KleinElements = "Elements: ";

        public string Caption { get; set; }
        public string Background { get; set; }

        /// <summary>
        /// Gets or sets the style of the image, null for a structured prompt that does not describe it apart.
        /// </summary>
        public PromptLayoutStyle Style { get; set; }

        /// <summary>
        /// Gets or sets the structured prompt the layout was read from.
        /// </summary>
        public PromptStructure Structure { get; set; }
        public List<PromptLayoutItem> Items { get; } = [];


        /// <summary>
        /// Writes a structured prompt for a pipeline.
        /// </summary>
        /// <param name="structure">The structured prompt the pipeline understands.</param>
        /// <param name="caption">The description of the whole image.</param>
        /// <param name="background">The description of the background.</param>
        /// <param name="style">The style of the image, null for none. It is written by the pipelines that describe it apart.</param>
        /// <param name="items">The elements.</param>
        /// <param name="width">The width of the image that is generated.</param>
        /// <param name="height">The height of the image that is generated.</param>
        /// <returns>The JSON object, or the description alone when the layout has no elements.</returns>
        public static string Compile(PromptStructure structure, string caption, string background, PromptLayoutStyle style, IReadOnlyList<PromptLayoutItem> items, int width, int height)
        {
            caption = (caption ?? string.Empty).Trim();
            background = (background ?? string.Empty).Trim();

            // A box that has not been described yet tells the model nothing, it is written once it is
            var elements = items.Where(x => !x.IsEmpty).ToList();
            return structure switch
            {
                PromptStructure.Ideogram when elements.Count > 0 => CompileIdeogram(caption, background, style, elements),
                PromptStructure.Moss when elements.Count > 0 => CompileMoss(caption, elements, width, height),
                PromptStructure.Ming when elements.Count > 0 => CompileMing(caption, style, elements, width, height),
                PromptStructure.Flux3Klein when elements.Count > 0 => CompileKlein(caption, elements),
                _ => caption
            };
        }


        /// <summary>
        /// Reads a structured prompt, the JSON object of any of the pipelines.
        /// </summary>
        /// <param name="prompt">The prompt, text around the JSON object is ignored.</param>
        /// <param name="width">The width of the image that is generated, boxes in pixels are measured against it.</param>
        /// <param name="height">The height of the image that is generated.</param>
        /// <param name="layout">The structured prompt.</param>
        /// <returns><c>true</c> when the prompt is a structured prompt.</returns>
        public static bool TryParse(string prompt, int width, int height, out PromptLayout layout)
        {
            layout = ParseKlein(prompt);
            if (layout is not null)
                return SetIndexes(layout);

            var json = GetJson(prompt);
            if (json is null)
                return false;

            try
            {
                var options = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
                using (var document = JsonDocument.Parse(json, options))
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                        return false;

                    if (root.TryGetProperty("compositional_deconstruction", out var composition) && composition.ValueKind == JsonValueKind.Object)
                        layout = ParseIdeogram(root, composition);
                    else if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                        layout = ParseMoss(root, items, width, height);
                    else if (root.TryGetProperty("layers", out var layers) && layers.ValueKind == JsonValueKind.Array)
                        layout = ParseMing(root, layers);
                }
            }
            catch (JsonException)
            {
                return false;
            }

            return layout is not null && SetIndexes(layout);
        }


        /// <summary>
        /// Numbers the elements of a structured prompt in their order.
        /// </summary>
        /// <param name="layout">The structured prompt.</param>
        /// <returns><c>true</c>, the prompt is a structured prompt.</returns>
        private static bool SetIndexes(PromptLayout layout)
        {
            for (var i = 0; i < layout.Items.Count; i++)
                layout.Items[i].Index = i + 1;

            return true;
        }


        /// <summary>
        /// Writes the layout prompt of MOSS-Image: boxes in pixels from the center of the image, top and left before bottom and right.
        /// The JSON is written on one line without spaces, as the compiler of the model writes it.
        /// </summary>
        /// <param name="caption">The description of the whole image.</param>
        /// <param name="items">The elements.</param>
        /// <param name="width">The width of the image that is generated.</param>
        /// <param name="height">The height of the image that is generated.</param>
        private static string CompileMoss(string caption, IReadOnlyList<PromptLayoutItem> items, int width, int height)
        {
            var builder = new StringBuilder();
            builder.Append("{\"summary\":{\"caption\":").Append(Quote(caption)).Append("},\"items\":[");
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var bounds = item.GetBounds();
                if (i > 0)
                    builder.Append(',');

                builder.Append("{\"label\":").Append(Quote(GetMossLabel(item.Type)));
                builder.Append(",\"caption\":").Append(Quote(item.Caption));
                if (item.IsText)
                    builder.Append(",\"text\":").Append(Quote(item.Text));

                builder.Append(",\"bbox\":[");
                builder.Append(GetPixel(bounds.Top, height)).Append(',');
                builder.Append(GetPixel(bounds.Left, width)).Append(',');
                builder.Append(GetPixel(bounds.Bottom, height)).Append(',');
                builder.Append(GetPixel(bounds.Right, width)).Append("]}");
            }
            builder.Append("],\"bbox_coord_space\":\"abs_centralized\",\"bbox_format\":\"yxyx\"}");
            return builder.ToString();
        }


        /// <summary>
        /// Writes the caption of Ideogram: boxes from 0 to 1000 from the top left of the image, top and left before bottom and right.
        /// The keys are in the order the model was trained on and the JSON is written without spaces.
        /// </summary>
        /// <param name="caption">The description of the whole image.</param>
        /// <param name="background">The description of the background.</param>
        /// <param name="style">The style of the image, null for none.</param>
        /// <param name="items">The elements.</param>
        private static string CompileIdeogram(string caption, string background, PromptLayoutStyle style, IReadOnlyList<PromptLayoutItem> items)
        {
            var builder = new StringBuilder();
            builder.Append("{\"high_level_description\":").Append(Quote(caption));
            AppendIdeogramStyle(builder, style);
            builder.Append(",\"compositional_deconstruction\":{\"background\":").Append(Quote(background)).Append(",\"elements\":[");
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var bounds = item.GetBounds();
                if (i > 0)
                    builder.Append(',');

                builder.Append("{\"type\":").Append(Quote(item.IsText ? "text" : "obj"));
                builder.Append(",\"bbox\":[");
                builder.Append(GetFraction(bounds.Top)).Append(',');
                builder.Append(GetFraction(bounds.Left)).Append(',');
                builder.Append(GetFraction(bounds.Bottom)).Append(',');
                builder.Append(GetFraction(bounds.Right)).Append(']');
                if (item.IsText)
                    builder.Append(",\"text\":").Append(Quote(item.Text));

                builder.Append(",\"desc\":").Append(Quote(item.Caption));
                var colors = GetColors(string.Join(' ', item.Colors ?? [])).Take(5).ToList();
                if (colors.Count > 0)
                    builder.Append(",\"color_palette\":[").Append(string.Join(",", colors.Select(Quote))).Append(']');

                builder.Append('}');
            }
            builder.Append("]}}");
            return builder.ToString();
        }


        /// <summary>
        /// Writes the style of the caption of Ideogram, its keys are in the order the model was trained on: the mood and the lighting,
        /// then the photography before the medium for a photograph, or the art style after the medium for anything else, and the colors last.
        /// </summary>
        /// <param name="builder">The caption.</param>
        /// <param name="style">The style of the image, null or empty for none.</param>
        private static void AppendIdeogramStyle(StringBuilder builder, PromptLayoutStyle style)
        {
            if (style is null || style.IsEmpty)
                return;

            var detail = (style.Detail ?? string.Empty).Trim();
            var medium = (style.Medium ?? string.Empty).Trim();
            builder.Append(",\"style_description\":{\"aesthetics\":").Append(Quote((style.Aesthetics ?? string.Empty).Trim()));
            builder.Append(",\"lighting\":").Append(Quote((style.Lighting ?? string.Empty).Trim()));
            if (style.IsPhoto && detail.Length > 0)
                builder.Append(",\"photo\":").Append(Quote(detail));

            builder.Append(",\"medium\":").Append(Quote(medium));
            if (!style.IsPhoto && detail.Length > 0)
                builder.Append(",\"art_style\":").Append(Quote(detail));

            var colors = GetColors(style.Palette);
            if (colors.Count > 0)
                builder.Append(",\"color_palette\":[").Append(string.Join(",", colors.Select(Quote))).Append(']');

            builder.Append('}');
        }


        /// <summary>
        /// Gets the colors of a palette as uppercase hexadecimal codes, at most the sixteen a caption of Ideogram has.
        /// </summary>
        /// <param name="palette">The colors, separated by commas or spaces.</param>
        private static List<string> GetColors(string palette)
        {
            return Regex.Matches(palette ?? string.Empty, "#[0-9A-Fa-f]{6}\\b")
                .Select(x => x.Value.ToUpperInvariant())
                .Distinct()
                .Take(16)
                .ToList();
        }


        /// <summary>
        /// Reads the layout prompt of MOSS-Image, also its draft form with boxes from the top left of an image of its own size.
        /// </summary>
        /// <param name="root">The JSON object.</param>
        /// <param name="items">The elements.</param>
        /// <param name="width">The width of the image that is generated.</param>
        /// <param name="height">The height of the image that is generated.</param>
        private static PromptLayout ParseMoss(JsonElement root, JsonElement items, int width, int height)
        {
            var hasSummary = root.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.Object;
            var layout = new PromptLayout { Caption = GetString(hasSummary ? summary : root, "caption"), Structure = PromptStructure.Moss };
            var isCentered = !string.Equals(GetString(root, "bbox_coord_space"), "abs", StringComparison.OrdinalIgnoreCase);
            var isVerticalFirst = !string.Equals(GetString(root, "bbox_format"), "xyxy", StringComparison.OrdinalIgnoreCase);
            var canvasWidth = GetNumber(root, "width") ?? width;
            var canvasHeight = GetNumber(root, "height") ?? height;
            foreach (var element in items.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                    continue;

                var item = new PromptLayoutItem
                {
                    Type = GetItemType(GetString(element, "label")),
                    Caption = GetString(element, "caption"),
                    Text = GetString(element, "text")
                };
                item.SetBounds(GetBounds(GetBox(element), isVerticalFirst, isCentered ? canvasWidth / 2 : 0, isCentered ? canvasHeight / 2 : 0, canvasWidth, canvasHeight, layout.Items.Count));
                layout.Items.Add(item);
            }
            return layout;
        }


        /// <summary>
        /// Reads the caption of Ideogram.
        /// </summary>
        /// <param name="root">The JSON object.</param>
        /// <param name="composition">The background and the elements.</param>
        private static PromptLayout ParseIdeogram(JsonElement root, JsonElement composition)
        {
            var layout = new PromptLayout
            {
                Caption = GetString(root, "high_level_description"),
                Background = GetString(composition, "background"),
                Structure = PromptStructure.Ideogram
            };
            if (root.TryGetProperty("style_description", out var style) && style.ValueKind == JsonValueKind.Object)
            {
                var colors = style.TryGetProperty("color_palette", out var palette) && palette.ValueKind == JsonValueKind.Array
                    ? palette.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString())
                    : [];
                layout.Style = new PromptLayoutStyle
                {
                    Aesthetics = GetString(style, "aesthetics"),
                    Lighting = GetString(style, "lighting"),
                    Medium = GetString(style, "medium"),
                    Detail = GetString(style, "photo") ?? GetString(style, "art_style"),
                    Palette = string.Join(", ", colors)
                };
            }
            if (!composition.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array)
                return layout;

            foreach (var element in elements.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                    continue;

                var item = new PromptLayoutItem
                {
                    Type = GetItemType(GetString(element, "type")),
                    Caption = GetString(element, "desc"),
                    Text = GetString(element, "text"),
                    Colors = GetStrings(element, "color_palette")
                };
                item.SetBounds(GetBounds(GetBox(element), true, 0, 0, 1000, 1000, layout.Items.Count));
                layout.Items.Add(item);
            }
            return layout;
        }


        /// <summary>
        /// Writes the structured prompt of Ming-Image: the canvas and its layers, the background first, each with its box as the center and the size
        /// in fractions of the canvas. The description of the whole image is the background layer. It is written on several lines, as the example of the model is.
        /// </summary>
        /// <param name="caption">The description of the whole image.</param>
        /// <param name="style">The style of the image, its lighting and its look are the lighting and the style of the canvas. Null for none.</param>
        /// <param name="items">The elements.</param>
        /// <param name="width">The width of the image that is generated.</param>
        /// <param name="height">The height of the image that is generated.</param>
        private static string CompileMing(string caption, PromptLayoutStyle style, IReadOnlyList<PromptLayoutItem> items, int width, int height)
        {
            var divisor = GetDivisor(width, height);
            var builder = new StringBuilder();
            builder.Append("{\n  \"canvas_settings\": {\n");
            builder.Append("    \"aspect_ratio\": ").Append(Quote($"{width / divisor}:{height / divisor}, {width} \u00d7 {height} px")).Append(",\n");
            builder.Append("    \"ambient_lighting\": ").Append(Quote((style?.Lighting ?? string.Empty).Trim())).Append(",\n");
            builder.Append("    \"image_style\": ").Append(Quote((style?.Detail ?? string.Empty).Trim())).Append('\n');
            builder.Append("  },\n  \"layers\": [\n");
            AppendMingLayer(builder, caption, new Rect(0, 0, 1, 1), style?.CanvasRelation, style?.CanvasColors);
            foreach (var item in items)
            {
                var description = item.IsText ? $"{item.Caption} Render the exact text \"{item.Text}\".".Trim() : item.Caption;
                builder.Append(",\n");
                AppendMingLayer(builder, description, item.GetBounds(), item.Relation, item.Colors);
            }
            builder.Append("\n  ]\n}");
            return builder.ToString();
        }


        /// <summary>
        /// Writes a layer of the structured prompt of Ming-Image.
        /// </summary>
        /// <param name="builder">The prompt.</param>
        /// <param name="description">The description of the layer.</param>
        /// <param name="bounds">The bounds of the layer as fractions of the canvas.</param>
        /// <param name="relation">How the layer relates to the other layers, null for none.</param>
        /// <param name="colors">The colors of the layer, null for none.</param>
        private static void AppendMingLayer(StringBuilder builder, string description, Rect bounds, string relation, string[] colors)
        {
            var centerX = (bounds.Left + bounds.Width / 2).ToString("0.000", CultureInfo.InvariantCulture);
            var centerY = (bounds.Top + bounds.Height / 2).ToString("0.000", CultureInfo.InvariantCulture);
            var width = bounds.Width.ToString("0.000", CultureInfo.InvariantCulture);
            var height = bounds.Height.ToString("0.000", CultureInfo.InvariantCulture);
            builder.Append("    {\n");
            builder.Append("      \"description\": ").Append(Quote(description)).Append(",\n");
            builder.Append("      \"coordinates\": ").Append(Quote($"cx: {centerX}, cy: {centerY}, w: {width}, h: {height}")).Append(",\n");
            builder.Append("      \"hierarchy_and_relation\": ").Append(Quote(relation)).Append(",\n");
            builder.Append("      \"color_specs\": [").Append(string.Join(", ", (colors ?? []).Select(Quote))).Append("]\n");
            builder.Append("    }");
        }


        /// <summary>
        /// Writes the layout prompt of FLUX.3 Klein: the description of the image, a space, and a table of its elements as a JSON array on the same line.
        /// A box is whole numbers from 0 to 1000 from the top left, top and left before bottom and right. The description names every element as its id
        /// between angle brackets, the ids it does not name are added to it.
        /// </summary>
        /// <param name="caption">The description of the whole image.</param>
        /// <param name="items">The elements.</param>
        private static string CompileKlein(string caption, IReadOnlyList<PromptLayoutItem> items)
        {
            var ids = GetKleinIds(items, caption);
            var missingIds = ids.Where(x => !caption.Contains($"<{x}>", StringComparison.Ordinal)).Select(x => $"<{x}>").ToList();
            var builder = new StringBuilder(caption);
            if (missingIds.Count > 0)
                builder.Append(caption.Length > 0 ? " " : string.Empty).Append(KleinElements).Append(string.Join(", ", missingIds)).Append('.');

            builder.Append(" [");
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var bounds = item.GetBounds();
                var description = item.IsText ? $"\"{(item.Text ?? string.Empty).Replace('"', '\'')}\" {item.Caption}".Trim() : item.Caption;
                if (i > 0)
                    builder.Append(", ");

                builder.Append("{\"id\": ").Append(Quote(ids[i]));
                builder.Append(", \"bbox\": [");
                builder.Append(GetFraction(bounds.Top)).Append(", ");
                builder.Append(GetFraction(bounds.Left)).Append(", ");
                builder.Append(GetFraction(bounds.Bottom)).Append(", ");
                builder.Append(GetFraction(bounds.Right)).Append("], \"desc\": ");
                builder.Append(Quote(description)).Append('}');
            }
            builder.Append(']');
            return builder.ToString();
        }


        /// <summary>
        /// Gets the ids of the elements in the table of FLUX.3 Klein. An element keeps the id it has, so the description goes on naming it when
        /// other elements are added or removed. An element without one, or one that became or stopped being a person, is given the kind of element
        /// and the first number that no element has and the description does not name.
        /// </summary>
        /// <param name="items">The elements, the ids they are given are set on them.</param>
        /// <param name="caption">The description of the whole image.</param>
        private static List<string> GetKleinIds(IReadOnlyList<PromptLayoutItem> items, string caption)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                if (string.IsNullOrEmpty(item.Id) || IsKleinPerson(item.Id) != (item.Type == PromptLayoutItemType.Character) || !ids.Add(item.Id))
                    item.Id = null;
            }

            foreach (var item in items.Where(x => x.Id is null))
            {
                var name = item.Type switch
                {
                    PromptLayoutItemType.Text => "En_Text",
                    PromptLayoutItemType.Character => "person",
                    _ => "object"
                };
                var number = 1;
                while (ids.Contains($"{name}_{number}") || caption.Contains($"<{name}_{number}>", StringComparison.Ordinal))
                    number++;

                item.Id = $"{name}_{number}";
                ids.Add(item.Id);
            }
            return items.Select(x => x.Id).ToList();
        }


        /// <summary>
        /// Determines whether an id of the table of FLUX.3 Klein is the id of a person.
        /// </summary>
        /// <param name="id">The id.</param>
        private static bool IsKleinPerson(string id)
        {
            return id.StartsWith("person", StringComparison.OrdinalIgnoreCase);
        }


        /// <summary>
        /// Reads the layout prompt of FLUX.3 Klein: the description before the table of elements, without the ids that were added to it.
        /// An element whose description starts with quoted words is words, one whose id is the id of a person is a character.
        /// </summary>
        /// <param name="prompt">The prompt.</param>
        /// <returns>The structured prompt, null when the prompt does not end with a table of elements.</returns>
        private static PromptLayout ParseKlein(string prompt)
        {
            var text = prompt?.Trim() ?? string.Empty;
            var start = text.IndexOf("[{", StringComparison.Ordinal);
            if (start < 0 || !text.EndsWith(']') || text.StartsWith('{') || !text.Contains("\"bbox\"", StringComparison.Ordinal))
                return null;

            try
            {
                using (var document = JsonDocument.Parse(text[start..]))
                {
                    var caption = text[..start].Trim();
                    var elements = caption.LastIndexOf(KleinElements, StringComparison.Ordinal);
                    if (elements >= 0 && Regex.IsMatch(caption[(elements + KleinElements.Length)..], @"^(<\w+>(, )?)+\.$"))
                        caption = caption[..elements].Trim();

                    var layout = new PromptLayout { Caption = caption, Structure = PromptStructure.Flux3Klein };
                    foreach (var element in document.RootElement.EnumerateArray())
                    {
                        if (element.ValueKind != JsonValueKind.Object)
                            continue;

                        var id = GetString(element, "id") ?? string.Empty;
                        var description = GetString(element, "desc") ?? string.Empty;
                        var item = new PromptLayoutItem { Id = Regex.IsMatch(id, "^[A-Za-z][A-Za-z0-9_]*$") ? id : null, Caption = description };
                        var quoted = Regex.Match(description, "^\"(.*?)\"\\s*(.*)$", RegexOptions.Singleline);
                        if (quoted.Success)
                        {
                            item.Type = PromptLayoutItemType.Text;
                            item.Text = quoted.Groups[1].Value;
                            item.Caption = quoted.Groups[2].Value;
                        }
                        else if (IsKleinPerson(id))
                        {
                            item.Type = PromptLayoutItemType.Character;
                        }

                        item.SetBounds(GetBounds(GetBox(element), true, 0, 0, 1000, 1000, layout.Items.Count));
                        layout.Items.Add(item);
                    }
                    return layout;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }


        /// <summary>
        /// Reads the structured prompt of Ming-Image: a first layer that covers the canvas is the description of the whole image, the other layers are the elements.
        /// The lighting and the look of the canvas are its style.
        /// </summary>
        /// <param name="root">The JSON object.</param>
        /// <param name="layers">The layers.</param>
        private static PromptLayout ParseMing(JsonElement root, JsonElement layers)
        {
            var layout = new PromptLayout { Structure = PromptStructure.Ming };
            var hasCanvas = root.TryGetProperty("canvas_settings", out var canvas) && canvas.ValueKind == JsonValueKind.Object;
            var style = new PromptLayoutStyle { Lighting = hasCanvas ? GetString(canvas, "ambient_lighting") : null, Detail = hasCanvas ? GetString(canvas, "image_style") : null };
            var index = 0;
            foreach (var layer in layers.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
            {
                var description = GetString(layer, "description") ?? string.Empty;
                var relation = GetString(layer, "hierarchy_and_relation");
                var colors = GetStrings(layer, "color_specs");
                var coordinates = Regex.Match(GetString(layer, "coordinates") ?? string.Empty, @"cx:\s*([\d.]+),\s*cy:\s*([\d.]+),\s*w:\s*([\d.]+),\s*h:\s*([\d.]+)");
                var values = coordinates.Success
                    ? coordinates.Groups.Values.Skip(1).Select(x => double.TryParse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0).ToArray()
                    : null;
                var box = values is null ? null : new[] { values[1] - values[3] / 2, values[0] - values[2] / 2, values[1] + values[3] / 2, values[0] + values[2] / 2 };
                if (index++ == 0 && values is not null && values[2] >= 0.99 && values[3] >= 0.99)
                {
                    layout.Caption = description;
                    style = style with { CanvasRelation = relation, CanvasColors = colors };
                    continue;
                }

                var item = new PromptLayoutItem { Caption = description, Relation = relation, Colors = colors };
                var text = Regex.Match(description, "^(.*?)\\s*Render the exact text \"(.*)\"\\.$", RegexOptions.Singleline);
                if (text.Success)
                {
                    item.Type = PromptLayoutItemType.Text;
                    item.Caption = text.Groups[1].Value;
                    item.Text = text.Groups[2].Value;
                }

                item.SetBounds(GetBounds(box, true, 0, 0, 1, 1, layout.Items.Count));
                layout.Items.Add(item);
            }

            layout.Style = style.IsEmpty && string.IsNullOrEmpty(style.CanvasRelation) && style.CanvasColors is null ? null : style;
            return layout;
        }


        /// <summary>
        /// Gets the greatest common divisor of the width and the height of an image, its aspect ratio is written with it.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        private static int GetDivisor(int width, int height)
        {
            while (height != 0)
            {
                var remainder = width % height;
                width = height;
                height = remainder;
            }
            return Math.Max(1, width);
        }


        /// <summary>
        /// Gets the bounds of a box as fractions of the image, a box that is missing or too small is placed in the middle.
        /// </summary>
        /// <param name="box">The four numbers of the box.</param>
        /// <param name="isVerticalFirst">Whether the top and bottom come before the left and right.</param>
        /// <param name="offsetX">The distance of the origin of the box from the left of the image.</param>
        /// <param name="offsetY">The distance of the origin of the box from the top of the image.</param>
        /// <param name="width">The width the box is measured against.</param>
        /// <param name="height">The height the box is measured against.</param>
        /// <param name="index">The index of the element.</param>
        private static Rect GetBounds(double[] box, bool isVerticalFirst, double offsetX, double offsetY, double width, double height, int index)
        {
            if (box is not null && width > 0 && height > 0)
            {
                var x1 = Math.Clamp(((isVerticalFirst ? box[1] : box[0]) + offsetX) / width, 0, 1);
                var y1 = Math.Clamp(((isVerticalFirst ? box[0] : box[1]) + offsetY) / height, 0, 1);
                var x2 = Math.Clamp(((isVerticalFirst ? box[3] : box[2]) + offsetX) / width, 0, 1);
                var y2 = Math.Clamp(((isVerticalFirst ? box[2] : box[3]) + offsetY) / height, 0, 1);
                var bounds = new Rect(new Point(x1, y1), new Point(x2, y2));
                if (bounds.Width >= MinimumSize && bounds.Height >= MinimumSize)
                    return bounds;
            }

            var offset = index % 5 * 0.04;
            return new Rect(0.25 + offset, 0.25 + offset, 0.4, 0.4);
        }


        /// <summary>
        /// Gets the four numbers of the box of an element, null when it has none.
        /// </summary>
        /// <param name="element">The element.</param>
        private static double[] GetBox(JsonElement element)
        {
            if (!element.TryGetProperty("bbox", out var bbox) || bbox.ValueKind != JsonValueKind.Array || bbox.GetArrayLength() != 4)
                return null;

            var box = new double[4];
            var index = 0;
            foreach (var value in bbox.EnumerateArray())
            {
                if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
                    box[index++] = number;
                else if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                    box[index++] = number;
                else
                    return null;
            }
            return box;
        }


        /// <summary>
        /// Gets the text of a property, null when the object does not have it.
        /// </summary>
        /// <param name="element">The object.</param>
        /// <param name="name">The name of the property.</param>
        private static string GetString(JsonElement element, string name)
        {
            if (!element.TryGetProperty(name, out var value))
                return null;

            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null
            };
        }


        /// <summary>
        /// Gets the texts of a list property, null when the object does not have it or it is empty.
        /// </summary>
        /// <param name="element">The object.</param>
        /// <param name="name">The name of the property.</param>
        private static string[] GetStrings(JsonElement element, string name)
        {
            if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
                return null;

            var values = value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToArray();
            return values.Length == 0 ? null : values;
        }


        /// <summary>
        /// Gets the number of a property, null when the object does not have it.
        /// </summary>
        /// <param name="element">The object.</param>
        /// <param name="name">The name of the property.</param>
        private static double? GetNumber(JsonElement element, string name)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && number > 0)
                return number;

            return null;
        }


        /// <summary>
        /// Gets the type of an element from the label a pipeline gives it.
        /// </summary>
        /// <param name="label">The label.</param>
        private static PromptLayoutItemType GetItemType(string label)
        {
            if (string.Equals(label, "text", StringComparison.OrdinalIgnoreCase))
                return PromptLayoutItemType.Text;
            if (string.Equals(label, "character", StringComparison.OrdinalIgnoreCase))
                return PromptLayoutItemType.Character;

            return PromptLayoutItemType.Object;
        }


        /// <summary>
        /// Gets the label MOSS-Image gives a type of element.
        /// </summary>
        /// <param name="type">The type of element.</param>
        private static string GetMossLabel(PromptLayoutItemType type)
        {
            return type switch
            {
                PromptLayoutItemType.Text => "text",
                PromptLayoutItemType.Character => "character",
                _ => "object"
            };
        }


        /// <summary>
        /// Gets a position as pixels from the center of the image.
        /// </summary>
        /// <param name="fraction">The position as a fraction of the image.</param>
        /// <param name="size">The size of the image.</param>
        private static string GetPixel(double fraction, int size)
        {
            var pixel = (int)Math.Round(Math.Clamp(fraction, 0, 1) * size - size / 2.0, MidpointRounding.AwayFromZero);
            return pixel.ToString(CultureInfo.InvariantCulture);
        }


        /// <summary>
        /// Gets a position as a whole number from 0 to 1000.
        /// </summary>
        /// <param name="fraction">The position as a fraction of the image.</param>
        private static string GetFraction(double fraction)
        {
            var value = (int)Math.Round(Math.Clamp(fraction, 0, 1) * 1000, MidpointRounding.AwayFromZero);
            return value.ToString(CultureInfo.InvariantCulture);
        }


        /// <summary>
        /// Writes a text as a JSON string, only the characters JSON requires are escaped.
        /// </summary>
        /// <param name="text">The text.</param>
        private static string Quote(string text)
        {
            return $"\"{JsonEncodedText.Encode(text ?? string.Empty, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
        }


        /// <summary>
        /// Gets the JSON object of a text, from its first opening brace to its last closing brace.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The JSON object, null when the text has none.</returns>
        private static string GetJson(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            return start >= 0 && end > start ? text[start..(end + 1)] : null;
        }
    }

    /// <summary>
    /// The style of a structured prompt that describes it apart from the image: the mood, the lighting, the medium, the photography or the art style and the colors.
    /// </summary>
    public sealed record PromptLayoutStyle
    {
        public string Aesthetics { get; init; }
        public string Lighting { get; init; }

        /// <summary>
        /// Gets the medium: photograph, illustration, 3d_render, painting, graphic_design and so on. A photograph is described by its photography, any other medium by its art style.
        /// </summary>
        public string Medium { get; init; }

        /// <summary>
        /// Gets the photography of a photograph, or the art style of any other medium.
        /// </summary>
        public string Detail { get; init; }

        /// <summary>
        /// Gets the colors as hexadecimal codes, separated by commas or spaces.
        /// </summary>
        public string Palette { get; init; }

        /// <summary>
        /// Gets how the layer of a canvas that describes the whole image relates to the other layers, a structured prompt that says so is written with it again.
        /// </summary>
        public string CanvasRelation { get; init; }

        /// <summary>
        /// Gets the colors of the layer of a canvas that describes the whole image, a structured prompt that has them is written with them again. Null for none.
        /// </summary>
        public string[] CanvasColors { get; init; }

        public bool IsPhoto => Medium is not null && Medium.Contains("photo", StringComparison.OrdinalIgnoreCase);

        public bool IsEmpty => string.IsNullOrWhiteSpace(Aesthetics) && string.IsNullOrWhiteSpace(Lighting) && string.IsNullOrWhiteSpace(Medium)
            && string.IsNullOrWhiteSpace(Detail) && string.IsNullOrWhiteSpace(Palette);
    }
}
