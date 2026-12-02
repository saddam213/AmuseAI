using Amuse.App.Views;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Amuse.App.Common
{
    /// <summary>
    /// Reads and writes a <see cref="View"/> by name. A name this version does not have, written by a newer version,
    /// is read as <see cref="View.Home"/> so the file it is in still loads.
    /// </summary>
    public sealed class ViewJsonConverter : JsonConverter<View>
    {
        /// <summary>
        /// Reads a view from its name or its number.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="typeToConvert">The type to convert.</param>
        /// <param name="options">The serializer options.</param>
        /// <returns>The view.</returns>
        public override View Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number))
                return Enum.IsDefined(typeof(View), number) ? (View)number : View.Home;

            if (reader.TokenType == JsonTokenType.String && Enum.TryParse<View>(reader.GetString(), true, out var view) && Enum.IsDefined(typeof(View), view))
                return view;

            reader.Skip();
            return View.Home;
        }


        /// <summary>
        /// Writes a view as its name.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="value">The view.</param>
        /// <param name="options">The serializer options.</param>
        public override void Write(Utf8JsonWriter writer, View value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }
    }
}
