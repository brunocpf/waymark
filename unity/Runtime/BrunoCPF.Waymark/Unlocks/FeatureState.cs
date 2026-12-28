using System;

namespace BrunoCPF.Waymark.Unlocks
{
    public enum Access
    {
        /// <summary>The player doesn't have it yet: hide it.</summary>
        Locked,

        /// <summary>The player has it but can't use it now: show it, with the reason.</summary>
        Disabled,

        Unlocked,
    }

    /// <summary>How a feature stands now.</summary>
    public readonly struct FeatureState : IEquatable<FeatureState>
    {
        internal FeatureState(Access access, string? reason = null)
        {
            Access = access;
            Reason = reason;
        }

        public Access Access { get; }

        /// <summary>Why it's disabled; null unless it is.</summary>
        public string? Reason { get; }

        public bool IsShown => Access != Access.Locked;

        public bool IsUsable => Access == Access.Unlocked;

        public bool Equals(FeatureState other) =>
            Access == other.Access && string.Equals(Reason, other.Reason, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is FeatureState other && Equals(other);

        public override int GetHashCode() =>
            ((int)Access * 397) ^ (Reason is null ? 0 : StringComparer.Ordinal.GetHashCode(Reason));

        public override string ToString() => Reason is null ? Access.ToString() : $"{Access} ({Reason})";

        public static bool operator ==(FeatureState left, FeatureState right) => left.Equals(right);

        public static bool operator !=(FeatureState left, FeatureState right) => !left.Equals(right);
    }
}
