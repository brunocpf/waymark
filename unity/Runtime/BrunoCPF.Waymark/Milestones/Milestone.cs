using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Quests;

namespace BrunoCPF.Waymark.Milestones
{
    /// <summary>What the player sees of a milestone before it's revealed. The game's UI decides how.</summary>
    public enum MilestoneVisibility
    {
        /// <summary>Everything, from the start.</summary>
        Open,

        /// <summary>Nothing.</summary>
        Hidden,

        /// <summary>That there is one, but not what it asks.</summary>
        Teased,
    }

    /// <summary>A long-running goal with one or more tiers, like an achievement series.</summary>
    public sealed class Milestone
    {
        /// <param name="id">Its id, unique among the milestones. Saves keep it.</param>
        /// <param name="measure">What it follows. A tier once reached stays reached, even if this goes down.</param>
        /// <param name="tiers">Its tiers, each asking more than the last; at least one.</param>
        /// <param name="visibility">What shows before it's revealed.</param>
        /// <param name="revealedWhen">What reveals it, for good. It counts before that too.</param>
        /// <param name="rewardTiming">When a tier's reward is given.</param>
        /// <param name="data">Anything the game wants to find on it again (a category, an icon).</param>
        public Milestone(
            string id,
            Measure measure,
            IEnumerable<MilestoneTier> tiers,
            MilestoneVisibility visibility = MilestoneVisibility.Open,
            Condition? revealedWhen = null,
            RewardTiming rewardTiming = RewardTiming.OnClaim,
            object? data = null)
        {
            Id = Names.Require(id, nameof(id));
            Measure = measure ?? throw new ArgumentNullException(nameof(measure));
            Tiers = (tiers ?? throw new ArgumentNullException(nameof(tiers))).ToList().AsReadOnly();
            if (Tiers.Count == 0 || Tiers.Contains(null!))
            {
                throw new ArgumentException($"{id} needs at least one tier, none of them null.", nameof(tiers));
            }

            for (int i = 0; i < Tiers.Count; i++)
            {
                if (measure.RefuseTarget(Tiers[i].Target) is { } refusal)
                {
                    throw new ArgumentException($"{id}: {refusal}", nameof(tiers));
                }

                if (i > 0 && Tiers[i].Target <= Tiers[i - 1].Target)
                {
                    throw new ArgumentException($"{id}: each tier must ask more than the last.", nameof(tiers));
                }
            }

            if (visibility == MilestoneVisibility.Hidden && revealedWhen is null)
            {
                throw new ArgumentException($"{id} is hidden, so it needs something that reveals it.", nameof(revealedWhen));
            }

            if (visibility == MilestoneVisibility.Open && revealedWhen != null)
            {
                throw new ArgumentException($"{id} is open from the start, so nothing can reveal it.", nameof(revealedWhen));
            }

            Visibility = visibility;
            RevealedWhen = revealedWhen;
            RewardTiming = rewardTiming;
            Data = data;
        }

        public string Id { get; }

        public Measure Measure { get; }

        public IReadOnlyList<MilestoneTier> Tiers { get; }

        public MilestoneVisibility Visibility { get; }

        public Condition? RevealedWhen { get; }

        public RewardTiming RewardTiming { get; }

        public object? Data { get; }

        public override string ToString() => Id;
    }

    public sealed class MilestoneTier
    {
        /// <param name="target">What the measure must reach; at least 1.</param>
        /// <param name="reward">Any object of the game's, given through its <see cref="IRewards"/>.</param>
        public MilestoneTier(long target, object? reward = null)
        {
            Target = target < 1
                ? throw new ArgumentOutOfRangeException(nameof(target), target, "A target is at least 1.")
                : target;
            Reward = reward;
        }

        public long Target { get; }

        public object? Reward { get; }
    }

    /// <summary>A milestone as it stood after the last report. It doesn't change: ask the board for a new one.</summary>
    public sealed class MilestoneView
    {
        internal MilestoneView(Milestone milestone, bool isRevealed, long value, int reached, int claimed)
        {
            Milestone = milestone;
            IsRevealed = isRevealed;
            Value = value;
            Reached = reached;
            Claimed = claimed;
        }

        public Milestone Milestone { get; }

        public bool IsRevealed { get; }

        /// <summary>What the measure reads.</summary>
        public long Value { get; }

        /// <summary>How many tiers are reached.</summary>
        public int Reached { get; }

        /// <summary>How many tiers' rewards are given.</summary>
        public int Claimed { get; }

        /// <summary>How many tiers can be claimed now; none before it's revealed.</summary>
        public int Claimable => IsRevealed ? Reached - Claimed : 0;
    }

    /// <summary>Something changed in one milestone.</summary>
    public abstract class MilestoneChange : Change
    {
        private protected MilestoneChange(Milestone milestone) => Milestone = milestone;

        public Milestone Milestone { get; }
    }

    /// <summary>A hidden or teased milestone shows itself.</summary>
    public sealed class MilestoneRevealed : MilestoneChange
    {
        internal MilestoneRevealed(Milestone milestone)
            : base(milestone)
        {
        }
    }

    /// <summary>A tier was reached; for one reached before the milestone was revealed, said when it is.</summary>
    public sealed class MilestoneReached : MilestoneChange
    {
        internal MilestoneReached(Milestone milestone, int tier)
            : base(milestone) =>
            Tier = tier;

        /// <summary>Its place in <see cref="Milestone.Tiers"/>.</summary>
        public int Tier { get; }
    }

    /// <summary>A tier's reward was given.</summary>
    public sealed class MilestoneClaimed : MilestoneChange
    {
        internal MilestoneClaimed(Milestone milestone, int tier, object? receipt)
            : base(milestone)
        {
            Tier = tier;
            Receipt = receipt;
        }

        /// <summary>Its place in <see cref="Milestone.Tiers"/>.</summary>
        public int Tier { get; }

        /// <summary>What <see cref="IRewards.Give"/> returned.</summary>
        public object? Receipt { get; }
    }

    /// <summary>What <see cref="MilestoneBoard"/> saves: plain data for any serializer, JsonUtility included.</summary>
    [Serializable]
    public sealed class MilestonesState
    {
        internal const int CurrentVersion = 1;

        public int version;
        public List<MilestoneState> milestones = new List<MilestoneState>();
    }

    /// <summary>One milestone's progress.</summary>
    [Serializable]
    public sealed class MilestoneState
    {
        public string id = "";
        public bool revealed;
        public int reached;
        public int claimed;
    }
}
