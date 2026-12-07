using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Amuse.App.Common
{
    /// <summary>
    /// The integer metadata of a GGUF file header, read without the tensor data, and the size of the llama.cpp cache it gives for a context size.
    /// The cache is sized the way Amuse creates the llama.cpp context: F16 keys and values that hold the full context on every attention layer,
    /// sliding window layers included, and the F32 recurrent state of hybrid models. The sizes match llama-fit-params for every catalog model.
    /// </summary>
    public sealed partial class GgufMetadata
    {
        private const uint Magic = 0x46554747;
        private const int MaxStringLength = 64 * 1024 * 1024;
        private const int MaxArrayLength = 65536;
        private const uint TypeString = 8;
        private const uint TypeArray = 9;
        private readonly string _architecture;
        private readonly Dictionary<string, long> _values;
        private readonly Dictionary<string, long[]> _arrays;

        /// <summary>
        /// Initializes a new instance of the <see cref="GgufMetadata"/> class.
        /// </summary>
        /// <param name="architecture">The architecture.</param>
        /// <param name="values">The integer values by key.</param>
        /// <param name="arrays">The integer and boolean arrays by key.</param>
        private GgufMetadata(string architecture, Dictionary<string, long> values, Dictionary<string, long[]> arrays)
        {
            _architecture = architecture;
            _values = values;
            _arrays = arrays;
        }

        public string Architecture => _architecture;
        public int ContextLength => (int)GetValue("context_length");

        [GeneratedRegex(@"^(?<name>.+)-(?<index>\d{5})-of-(?<count>\d{5})\.gguf$", RegexOptions.IgnoreCase)]
        private static partial Regex SplitFileRegex { get; }


        /// <summary>
        /// Reads the metadata of a GGUF file, <c>null</c> when the file does not exist or is not a GGUF file.
        /// </summary>
        /// <param name="path">The file path.</param>
        public static GgufMetadata Read(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;

            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan))
                {
                    return Read(stream);
                }
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }


        /// <summary>
        /// Reads the metadata from a stream at the start of a GGUF file, <c>null</c> when it is not a GGUF file or ends inside the metadata.
        /// Reading stops at the tokenizer keys once the architecture keys are read, the tokenizer keys follow them and hold most of the header.
        /// </summary>
        /// <param name="stream">The stream.</param>
        public static GgufMetadata Read(Stream stream)
        {
            try
            {
                using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    if (reader.ReadUInt32() != Magic)
                        return null;

                    var version = reader.ReadUInt32();
                    if (version < 2 || version > 3)
                        return null;

                    reader.ReadUInt64();
                    var keyCount = reader.ReadUInt64();
                    var architecture = string.Empty;
                    var values = new Dictionary<string, long>(StringComparer.Ordinal);
                    var arrays = new Dictionary<string, long[]>(StringComparer.Ordinal);
                    for (ulong i = 0; i < keyCount; i++)
                    {
                        var key = ReadString(reader);
                        if (key.StartsWith("tokenizer.", StringComparison.Ordinal) && values.ContainsKey($"{architecture}.block_count"))
                            break;

                        var type = reader.ReadUInt32();
                        if (key == "general.architecture" && type == TypeString)
                            architecture = ReadString(reader);
                        else if (IsInteger(type))
                            values[key] = ReadInteger(reader, type);
                        else if (type == TypeArray)
                            ReadArray(reader, key, arrays);
                        else
                            SkipValue(reader, type);
                    }

                    if (string.IsNullOrEmpty(architecture))
                        return null;

                    return new GgufMetadata(architecture, values, arrays);
                }
            }
            catch (EndOfStreamException)
            {
                return null;
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }


        /// <summary>
        /// Gets the size in bytes of a GGUF file, the size of every file of the set when it is a file of a split model.
        /// </summary>
        /// <param name="path">The file path.</param>
        public static long GetFileSize(string path)
        {
            if (string.IsNullOrEmpty(path))
                return 0;

            var file = new FileInfo(path);
            if (!file.Exists)
                return 0;

            var match = SplitFileRegex.Match(file.Name);
            if (!match.Success)
                return file.Length;

            var size = 0L;
            var count = int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture);
            for (int index = 1; index <= count; index++)
            {
                var splitFile = new FileInfo(Path.Combine(file.DirectoryName, $"{match.Groups["name"].Value}-{index:D5}-of-{count:D5}.gguf"));
                if (splitFile.Exists)
                    size += splitFile.Length;
            }
            return size;
        }


        /// <summary>
        /// Gets the size in bytes of the llama.cpp cache for a context size: the F16 keys and values of each attention layer, leaving out the layers
        /// that reuse the cache of an earlier layer, and the F32 recurrent state of the other layers of a hybrid model. A layer of a looped model has
        /// a cache for each time it runs, and a latent attention model caches its keys only. A context size of 0, or one larger than the trained
        /// context, uses the trained context as llama.cpp does.
        /// </summary>
        /// <param name="contextSize">The context size in tokens.</param>
        public long GetCacheSize(int contextSize)
        {
            var trainedSize = GetValue("context_length");
            var tokens = contextSize <= 0 || (trainedSize > 0 && contextSize > trainedSize) ? trainedSize : contextSize;
            var layerCount = GetValue("block_count") - GetValue("nextn_predict_layers");
            var cacheLayerCount = layerCount - GetValue("attention.shared_kv_layers");
            var attentionInterval = GetValue("full_attention_interval");
            var isLatentAttention = GetValue("attention.key_length_mla") > 0 && GetValue("attention.value_length_mla") > 0;
            var relativeSize = GetValue("attention.relative_extent") * GetValue("attention.relative_length") * 4;
            var tokenSize = 0L;
            var fixedSize = 0L;
            var recurrentLayerCount = 0L;
            for (int layer = 0; layer < cacheLayerCount; layer++)
            {
                if (attentionInterval > 0 && (layer + 1) % attentionInterval != 0)
                {
                    recurrentLayerCount++;
                    continue;
                }

                var headCount = GetLayerValue("attention.head_count_kv", layer);
                if (headCount == 0)
                {
                    if (IsRecurrentLayer(layer))
                        recurrentLayerCount++;

                    continue;
                }

                var isSliding = IsSlidingLayer(layer);
                var keyLength = GetKeyLength(layer, isSliding);
                var valueLength = isLatentAttention ? 0 : GetValueLength(layer, isSliding);
                var runCount = GetLayerRunCount(layer);
                tokenSize += runCount * headCount * (keyLength + valueLength) * 2;
                tokenSize += runCount * GetValue("attention.indexer.key_length") * 4;
                fixedSize += runCount * relativeSize;
            }
            return tokenSize * tokens + fixedSize + recurrentLayerCount * GetRecurrentStateSize();
        }


        /// <summary>
        /// Determines whether a layer without attention heads is a recurrent layer of a hybrid model that lists its layers one by one: a layer
        /// that is neither an attention layer nor a feed forward layer.
        /// </summary>
        /// <param name="layer">The layer index.</param>
        private bool IsRecurrentLayer(int layer)
        {
            return _arrays.TryGetValue($"{_architecture}.feed_forward_length", out var sizes) && layer < sizes.Length && sizes[layer] == 0;
        }


        /// <summary>
        /// Gets the number of times a layer runs for each token, more than once for the layers inside the loop of a looped model.
        /// </summary>
        /// <param name="layer">The layer index.</param>
        private long GetLayerRunCount(int layer)
        {
            var loopCount = GetValue("loop.count");
            return loopCount > 1 && layer >= GetValue("loop.start") && layer < GetValue("loop.end") ? loopCount : 1;
        }


        /// <summary>
        /// Gets an integer value of the architecture, 0 when the file does not have it.
        /// </summary>
        /// <param name="name">The key name without the architecture prefix.</param>
        private long GetValue(string name)
        {
            return _values.TryGetValue($"{_architecture}.{name}", out var value) ? value : 0;
        }


        /// <summary>
        /// Gets the value of a layer from a per layer array, or the single value when the file has one value for every layer.
        /// </summary>
        /// <param name="name">The key name without the architecture prefix.</param>
        /// <param name="layer">The layer index.</param>
        private long GetLayerValue(string name, int layer)
        {
            if (!_arrays.TryGetValue($"{_architecture}.{name}", out var values))
                return GetValue(name);

            return layer < values.Length ? values[layer] : 0;
        }


        /// <summary>
        /// Determines whether a layer is a sliding window layer, from the per layer pattern or the pattern period.
        /// </summary>
        /// <param name="layer">The layer index.</param>
        private bool IsSlidingLayer(int layer)
        {
            if (_arrays.ContainsKey($"{_architecture}.attention.sliding_window_pattern"))
                return GetLayerValue("attention.sliding_window_pattern", layer) != 0;

            var period = GetValue("attention.sliding_window_pattern");
            return period > 1 && layer % period < period - 1;
        }


        /// <summary>
        /// Gets the key length of the attention heads of a layer.
        /// </summary>
        /// <param name="layer">The layer index.</param>
        /// <param name="isSliding">if set to <c>true</c> the layer is a sliding window layer.</param>
        private long GetKeyLength(int layer, bool isSliding)
        {
            var keyLength = isSliding ? GetValue("attention.key_length_swa") : 0;
            if (keyLength <= 0)
                keyLength = GetValue("attention.key_length");

            var headCount = GetLayerValue("attention.head_count", layer);
            if (keyLength <= 0 && headCount > 0)
                keyLength = GetValue("embedding_length") / headCount;

            return keyLength;
        }


        /// <summary>
        /// Gets the value length of the attention heads of a layer, the key length when the file does not have one.
        /// </summary>
        /// <param name="layer">The layer index.</param>
        /// <param name="isSliding">if set to <c>true</c> the layer is a sliding window layer.</param>
        private long GetValueLength(int layer, bool isSliding)
        {
            var valueLength = isSliding ? GetValue("attention.value_length_swa") : 0;
            if (valueLength <= 0)
                valueLength = GetValue("attention.value_length");

            return valueLength > 0 ? valueLength : GetKeyLength(layer, isSliding);
        }


        /// <summary>
        /// Gets the size in bytes of the recurrent state of a layer of a hybrid model, its F32 convolution and state values.
        /// </summary>
        private long GetRecurrentStateSize()
        {
            var kernelSize = GetValue("ssm.conv_kernel");
            var innerSize = GetValue("ssm.inner_size");
            var stateSize = GetValue("ssm.state_size");
            if (kernelSize <= 0 || innerSize <= 0)
                return 0;

            var convolutionSize = (kernelSize - 1) * (innerSize + 2 * GetValue("ssm.group_count") * stateSize);
            return (convolutionSize + stateSize * innerSize) * 4;
        }


        /// <summary>
        /// Reads a string.
        /// </summary>
        /// <param name="reader">The reader.</param>
        private static string ReadString(BinaryReader reader)
        {
            var length = reader.ReadUInt64();
            if (length > MaxStringLength)
                throw new InvalidDataException();

            var bytes = reader.ReadBytes((int)length);
            if (bytes.Length != (int)length)
                throw new EndOfStreamException();

            return Encoding.UTF8.GetString(bytes);
        }


        /// <summary>
        /// Reads an array, keeping integer and boolean arrays up to <see cref="MaxArrayLength"/> values.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="key">The key.</param>
        /// <param name="arrays">The arrays by key.</param>
        private static void ReadArray(BinaryReader reader, string key, Dictionary<string, long[]> arrays)
        {
            var type = reader.ReadUInt32();
            var count = reader.ReadUInt64();
            if (IsInteger(type) && count <= MaxArrayLength)
            {
                var values = new long[count];
                for (int i = 0; i < values.Length; i++)
                    values[i] = ReadInteger(reader, type);

                arrays[key] = values;
                return;
            }
            SkipArray(reader, type, count);
        }


        /// <summary>
        /// Skips a value.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="type">The value type.</param>
        private static void SkipValue(BinaryReader reader, uint type)
        {
            if (type == TypeString)
            {
                SkipBytes(reader, (long)reader.ReadUInt64());
                return;
            }

            if (type == TypeArray)
            {
                var elementType = reader.ReadUInt32();
                SkipArray(reader, elementType, reader.ReadUInt64());
                return;
            }

            SkipBytes(reader, GetValueSize(type));
        }


        /// <summary>
        /// Skips the values of an array.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="type">The value type.</param>
        /// <param name="count">The value count.</param>
        private static void SkipArray(BinaryReader reader, uint type, ulong count)
        {
            if (type == TypeString || type == TypeArray)
            {
                for (ulong i = 0; i < count; i++)
                    SkipValue(reader, type);

                return;
            }

            var valueSize = GetValueSize(type);
            if (count > (ulong)(long.MaxValue / valueSize))
                throw new InvalidDataException();

            SkipBytes(reader, (long)count * valueSize);
        }


        /// <summary>
        /// Skips bytes, an <see cref="EndOfStreamException"/> when the stream ends first.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="count">The byte count.</param>
        private static void SkipBytes(BinaryReader reader, long count)
        {
            var stream = reader.BaseStream;
            if (count < 0 || count > MaxStringLength * 16L)
                throw new InvalidDataException();

            if (stream.CanSeek)
            {
                if (stream.Length - stream.Position < count)
                    throw new EndOfStreamException();

                stream.Seek(count, SeekOrigin.Current);
                return;
            }

            var buffer = new byte[Math.Min(count, 65536)];
            while (count > 0)
            {
                var read = stream.Read(buffer, 0, (int)Math.Min(count, buffer.Length));
                if (read == 0)
                    throw new EndOfStreamException();

                count -= read;
            }
        }


        /// <summary>
        /// Determines whether a value type is an integer or boolean type.
        /// </summary>
        /// <param name="type">The value type.</param>
        private static bool IsInteger(uint type)
        {
            return type <= 5 || type == 7 || type == 10 || type == 11;
        }


        /// <summary>
        /// Reads an integer or boolean value.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="type">The value type.</param>
        private static long ReadInteger(BinaryReader reader, uint type)
        {
            return type switch
            {
                0 => reader.ReadByte(),
                1 => reader.ReadSByte(),
                2 => reader.ReadUInt16(),
                3 => reader.ReadInt16(),
                4 => reader.ReadUInt32(),
                5 => reader.ReadInt32(),
                7 => reader.ReadByte(),
                10 => (long)reader.ReadUInt64(),
                11 => reader.ReadInt64(),
                _ => throw new InvalidDataException()
            };
        }


        /// <summary>
        /// Gets the size in bytes of a fixed size value type.
        /// </summary>
        /// <param name="type">The value type.</param>
        private static long GetValueSize(uint type)
        {
            return type switch
            {
                0 or 1 or 7 => 1,
                2 or 3 => 2,
                4 or 5 or 6 => 4,
                10 or 11 or 12 => 8,
                _ => throw new InvalidDataException()
            };
        }
    }
}
