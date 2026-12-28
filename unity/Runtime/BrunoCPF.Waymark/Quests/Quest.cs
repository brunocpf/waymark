using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>When a reward is given.</summary>
    public enum RewardTiming
    {
        /// <summary>At once.</summary>
        OnCompletion,

        /// <summary>When the player claims it.</summary>
        OnClaim,
    }

    /// <summary>A quest as written. The player's progress on it is in <see cref="QuestJournal"/>.</summary>
    public sealed class Quest
    {
        /// <param name="id">Its id, unique among the quests.</param>
        /// <param name="steps">What to do, one step after another; at least one.</param>
        /// <param name="category">The game's own grouping ("main", "side"), for rules and totals.</param>
        /// <param name="reward">Any object of the game's, given through its <see cref="IRewards"/>.</param>
        /// <param name="rewardTiming">When the reward is given.</param>
        /// <param name="next">
        /// The story: when this completes, the first of these whose condition holds is accepted, whatever its own
        /// <paramref name="offeredWhen"/> or the journal's policies say.
        /// </param>
        /// <param name="offeredWhen">What must hold for it to be offered or accepted.</param>
        /// <param name="closedWhen">Ends it unfinished, without its reward, whether offered or active.</param>
        /// <param name="repeatable">Can be offered again once completed or failed.</param>
        /// <param name="data">Anything the game wants to find on it again (a giver, a map marker, an asset).</param>
        public Quest(
            QuestId id,
            IEnumerable<QuestStep> steps,
            string category = "",
            object? reward = null,
            RewardTiming rewardTiming = RewardTiming.OnCompletion,
            IEnumerable<NextQuest>? next = null,
            Condition? offeredWhen = null,
            Condition? closedWhen = null,
            bool repeatable = false,
            object? data = null)
        {
            _ = Names.Require(id.Value, nameof(id));
            Id = id;
            Steps = (steps ?? throw new ArgumentNullException(nameof(steps))).ToList().AsReadOnly();
            Next = (next ?? Array.Empty<NextQuest>()).ToList().AsReadOnly();
            if (Steps.Count == 0 || Steps.Contains(null!))
            {
                throw new ArgumentException($"{id} needs at least one step, none of them null.", nameof(steps));
            }

            if (Steps.Select(static step => step.Id).Distinct(StringComparer.Ordinal).Count() != Steps.Count)
            {
                throw new ArgumentException($"Two steps of {id} have the same id.", nameof(steps));
            }

            if (Next.Contains(null!))
            {
                throw new ArgumentException($"{id} has a next quest that is null.", nameof(next));
            }

            Category = category ?? throw new ArgumentNullException(nameof(category));
            Reward = reward;
            RewardTiming = rewardTiming;
            OfferedWhen = offeredWhen;
            ClosedWhen = closedWhen;
            IsRepeatable = repeatable;
            Data = data;
        }

        public QuestId Id { get; }

        public string Category { get; }

        public IReadOnlyList<QuestStep> Steps { get; }

        public object? Reward { get; }

        public RewardTiming RewardTiming { get; }

        public IReadOnlyList<NextQuest> Next { get; }

        public Condition? OfferedWhen { get; }

        public Condition? ClosedWhen { get; }

        public bool IsRepeatable { get; }

        public object? Data { get; }

        public override string ToString() => Id.ToString();
    }

    /// <summary>A part of a quest. Only the current one counts.</summary>
    public sealed class QuestStep
    {
        /// <param name="id">
        /// Unique in the quest. Saves keep it, so steps can be added or moved in an update. Add goals to a shipped step
        /// at the end: their progress is saved in order.
        /// </param>
        /// <param name="goals">What to do; at least one.</param>
        /// <param name="needed">How many goals complete it; null for all.</param>
        public QuestStep(string id, IEnumerable<Goal> goals, int? needed = null)
        {
            Id = Names.Require(id, nameof(id));
            Goals = (goals ?? throw new ArgumentNullException(nameof(goals))).ToList().AsReadOnly();
            if (Goals.Count == 0 || Goals.Contains(null!))
            {
                throw new ArgumentException($"The step {id} needs at least one goal, none of them null.", nameof(goals));
            }

            Needed = needed ?? Goals.Count;
            if (Needed < 1 || Needed > Goals.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(needed), needed, $"The step {id} can't need {needed} of its {Goals.Count}.");
            }
        }

        public QuestStep(string id, params Goal[] goals)
            : this(id, goals, null)
        {
        }

        public string Id { get; }

        public IReadOnlyList<Goal> Goals { get; }

        public int Needed { get; }
    }

    /// <summary>A quest another one leads to.</summary>
    public sealed class NextQuest
    {
        /// <param name="quest">The quest to accept.</param>
        /// <param name="when">When to choose it; null for always, which suits the last of several.</param>
        public NextQuest(QuestId quest, Condition? when = null)
        {
            _ = Names.Require(quest.Value, nameof(quest));
            Quest = quest;
            When = when;
        }

        public QuestId Quest { get; }

        public Condition? When { get; }
    }

    /// <summary>Gives rewards in the game.</summary>
    public interface IRewards
    {
        /// <summary>
        /// Gives a reward, once. If it throws, the quest or milestone still counts as rewarded: check first, then give.
        /// </summary>
        /// <returns>What the player really got, for the UI; null for nothing to say.</returns>
        object? Give(object reward);
    }
}
