using System;

namespace BrunoCPF.Waymark.Unlocks
{
    /// <summary>A feature's name. Saves keep it, so don't rename it once the game ships.</summary>
    public readonly struct FeatureId : IEquatable<FeatureId>
    {
        /// <exception cref="ArgumentException">The name is empty.</exception>
        public FeatureId(string value) => Value = Names.Require(value, nameof(value));

        public string Value { get; }

        public bool Equals(FeatureId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is FeatureId other && Equals(other);

        public override int GetHashCode() => Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value ?? "";

        public static bool operator ==(FeatureId left, FeatureId right) => left.Equals(right);

        public static bool operator !=(FeatureId left, FeatureId right) => !left.Equals(right);

        public static implicit operator FeatureId(string value) => new FeatureId(value);
    }
}
