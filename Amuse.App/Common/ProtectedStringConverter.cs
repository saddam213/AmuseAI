using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Amuse.App.Common
{
    /// <summary>
    /// Saves a string encrypted with Windows data protection for the current user, so the settings file does not hold it in plain text and a
    /// copy of the file is no use to another user or on another computer. A value saved before encryption reads as it is and is encrypted at
    /// the next save. A value that can not be decrypted, saved by another user or on another computer, reads as empty.
    /// </summary>
    public sealed class ProtectedStringConverter : JsonConverter<string>
    {
        private const string Prefix = "protected:";


        /// <summary>
        /// Reads the string, decrypting an encrypted value.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="typeToConvert">The type to convert.</param>
        /// <param name="options">The serializer options.</param>
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var value = reader.GetString();
            if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal))
                return value;

            try
            {
                var data = ProtectedData.Unprotect(Convert.FromBase64String(value.Substring(Prefix.Length)), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
            catch (FormatException)
            {
                return string.Empty;
            }
        }


        /// <summary>
        /// Writes the string encrypted, an empty string as it is.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="value">The value.</param>
        /// <param name="options">The serializer options.</param>
        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            if (string.IsNullOrEmpty(value))
            {
                writer.WriteStringValue(value);
                return;
            }

            var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
            writer.WriteStringValue($"{Prefix}{Convert.ToBase64String(data)}");
        }
    }
}
