using System.Text.Json.Serialization;
using TensorStack.WPF;

namespace Amuse.App.Common
{
    public sealed class AccessTokenModel : BaseModel
    {
        public string Name { get; set; }

        [JsonConverter(typeof(ProtectedStringConverter))]
        public string Token { get; set; }

        public string Domain { get; set; }
    }
}
