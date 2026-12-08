using System.Runtime.CompilerServices;
using TensorStack.Common;

namespace Amuse.App.Common
{
    public sealed record TextResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TextResult"/> class.
        /// </summary>
        /// <param name="result">The result.</param>
        public TextResult(TextInput result)
        {
            Result = result;
        }

        public TextInput Result { get; }

        public bool Equals(TextResult other) => ReferenceEquals(this, other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
    }
}
