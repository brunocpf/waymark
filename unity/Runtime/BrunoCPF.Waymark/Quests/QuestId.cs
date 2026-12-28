using System;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>A quest's name. Saves keep it, so don't rename it once the game ships.</summary>
    public readonly struct QuestId : IEquatable<QuestId>
    {
        /// <exception cref="ArgumentException">The name is empty.</exception>
        public QuestId(string value) => Value = Names.Require(value, nameof(value));

        public string Value { get; }

        public bool Equals(QuestId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is QuestId other && Equals(other);

        public override int GetHashCode() => Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value ?? "";

        public static bool operator ==(QuestId left, QuestId right) => left.Equals(right);

        public static bool operator !=(QuestId left, QuestId right) => !left.Equals(right);

        public static implicit operator QuestId(string value) => new QuestId(value);
    }
}
