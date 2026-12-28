using System;

namespace BrunoCPF.Waymark
{
    /// <summary>Something that happened and stays true. Set once, never cleared. Saves keep its name.</summary>
    public readonly struct Flag : IEquatable<Flag>
    {
        /// <exception cref="ArgumentException">The name is empty.</exception>
        public Flag(string value) => Value = Names.Require(value, nameof(value));

        public string Value { get; }

        public bool Equals(Flag other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is Flag other && Equals(other);

        public override int GetHashCode() => Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value ?? "";

        public static bool operator ==(Flag left, Flag right) => left.Equals(right);

        public static bool operator !=(Flag left, Flag right) => !left.Equals(right);

        public static implicit operator Flag(string value) => new Flag(value);
    }
}
