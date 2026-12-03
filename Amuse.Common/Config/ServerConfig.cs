using System;

namespace Amuse.Common.Config
{
    public sealed record ServerConfig
    {
        public int ChunkSize { get; } = 32 * 1024 * 1024; // 32 MB
        public string Name { get; init; }
        public string InstanceId { get; init; }
        public string InstanceName { get; init; }
        public string Executable { get; init; }
        public string[] Arguments { get; set; }
        public string ChannelCommand { get; init; }
        public string ChannelPipeName { get; init; }
        public string ChannelProgress { get; init; }
        public string ChannelTensor { get; init; }
        public string ChannelStream { get; init; }


        /// <summary>
        /// Gets the configuration of a host instance, every channel name includes the instance id so hosts of the same type can run side by side.
        /// </summary>
        /// <param name="serverType">The server type.</param>
        /// <param name="instanceId">The instance id.</param>
        /// <exception cref="ArgumentException">The instance id is empty.</exception>
        public static ServerConfig GetConfig(ServerType serverType, string instanceId)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
                throw new ArgumentException("An instance id is required.", nameof(instanceId));

            var name = serverType.ToString();
            var instanceName = $"AmuseHost.{name}.{instanceId}";
            return new ServerConfig
            {
                Name = name,
                InstanceId = instanceId,
                InstanceName = instanceName,
                Executable = $"AmuseHost.{name}.exe",
                Arguments = [name, instanceId],
                ChannelCommand = $"{instanceName}.Command",
                ChannelPipeName = $"{instanceName}.PipeName",
                ChannelProgress = $"{instanceName}.Progress",
                ChannelTensor = $"{instanceName}.Tensor",
                ChannelStream = $"{instanceName}.Stream"
            };
        }


        /// <summary>
        /// Creates a new instance id, short so the channel and log names stay readable.
        /// </summary>
        /// <param name="prefix">The prefix, e.g. the role of the host, or null.</param>
        public static string CreateInstanceId(string prefix = null)
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            return string.IsNullOrEmpty(prefix) ? id : $"{prefix}-{id}";
        }
    }
}
