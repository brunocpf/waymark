using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>Where the player stands with a quest. Saves keep these names.</summary>
    public enum QuestStatus
    {
        /// <summary>Never offered.</summary>
        Unknown,

        Offered,

        Active,

        /// <summary>Completed; the reward waits for <see cref="QuestJournal.Claim"/>.</summary>
        ReadyToClaim,

        Completed,

        /// <summary>Ended by its closing condition.</summary>
        Closed,

        /// <summary>Ended by <see cref="QuestJournal.Fail"/>.</summary>
        Failed,
    }

    /// <summary>A quest as it stood after the last report. It doesn't change: ask the journal for a new one.</summary>
    public sealed class QuestView
    {
        internal QuestView(
            Quest quest,
            QuestStatus status = QuestStatus.Unknown,
            QuestStep? step = null,
            IReadOnlyList<GoalReading>? goals = null,
            int timesCompleted = 0,
            bool isNew = false,
            long order = 0)
        {
            Quest = quest;
            Status = status;
            Step = step;
            Goals = goals ?? Array.Empty<GoalReading>();
            TimesCompleted = timesCompleted;
            IsNew = isNew;
            Order = order;
        }

        public Quest Quest { get; }

        public QuestStatus Status { get; }

        /// <summary>
        /// The current step; the first while it's offered, the last it reached when closed or failed, null otherwise.
        /// </summary>
        public QuestStep? Step { get; }

        /// <summary>One reading for each goal of <see cref="Step"/>, while it's offered or active; otherwise empty.</summary>
        public IReadOnlyList<GoalReading> Goals { get; }

        public int TimesCompleted { get; }

        /// <summary>It was accepted, or reached a new step, since <see cref="QuestJournal.MarkSeen"/>.</summary>
        public bool IsNew { get; }

        /// <summary>Rises with every offer, acceptance and ending, for newest-first lists.</summary>
        public long Order { get; }
    }
}
