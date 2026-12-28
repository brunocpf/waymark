using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Unlocks
{
    /// <summary>A part of the game the player gains along the way.</summary>
    public sealed class Feature
    {
        /// <param name="id">Its id, unique among the features.</param>
        /// <param name="unlockedBy">What unlocks it; null when it only needs <paramref name="requires"/>.</param>
        /// <param name="requires">
        /// Features it can't do without: it's locked while one is locked, and disabled while one is disabled.
        /// </param>
        /// <param name="disabledBy">When it's known but unusable, and why; the first that applies wins.</param>
        /// <param name="staysUnlocked">
        /// Keep it unlocked even if <paramref name="unlockedBy"/> stops being true; false to follow the condition.
        /// </param>
        public Feature(
            FeatureId id,
            Condition? unlockedBy = null,
            IEnumerable<FeatureId>? requires = null,
            IEnumerable<Restriction>? disabledBy = null,
            bool staysUnlocked = true)
        {
            _ = Names.Require(id.Value, nameof(id));
            Id = id;
            UnlockedBy = unlockedBy;
            Requires = (requires ?? Array.Empty<FeatureId>()).ToList().AsReadOnly();
            DisabledBy = (disabledBy ?? Array.Empty<Restriction>()).ToList().AsReadOnly();
            StaysUnlocked = staysUnlocked;
            if (DisabledBy.Contains(null!))
            {
                throw new ArgumentException("A restriction is null.", nameof(disabledBy));
            }
        }

        public FeatureId Id { get; }

        public Condition? UnlockedBy { get; }

        public IReadOnlyList<FeatureId> Requires { get; }

        public IReadOnlyList<Restriction> DisabledBy { get; }

        public bool StaysUnlocked { get; }
    }

    /// <summary>Disables a feature while a condition holds.</summary>
    public sealed class Restriction
    {
        /// <param name="when">When it applies.</param>
        /// <param name="reason">Why, for the UI: a text key or text of the game's own.</param>
        public Restriction(Condition when, string reason)
        {
            When = when ?? throw new ArgumentNullException(nameof(when));
            Reason = Names.Require(reason, nameof(reason));
        }

        public Condition When { get; }

        public string Reason { get; }
    }
}
