namespace BrunoCPF.Waymark.Quests
{
    /// <summary>Something changed in one quest.</summary>
    public abstract class QuestChange : Change
    {
        private protected QuestChange(Quest quest) => Quest = quest;

        public Quest Quest { get; }
    }

    public sealed class QuestOffered : QuestChange
    {
        internal QuestOffered(Quest quest)
            : base(quest)
        {
        }
    }

    public sealed class QuestAccepted : QuestChange
    {
        internal QuestAccepted(Quest quest)
            : base(quest)
        {
        }
    }

    /// <summary>A goal reads differently, or its step started with it partly done.</summary>
    public sealed class GoalProgressed : QuestChange
    {
        internal GoalProgressed(Quest quest, QuestStep step, int goal, GoalReading reading)
            : base(quest)
        {
            Step = step;
            Goal = goal;
            Reading = reading;
        }

        public QuestStep Step { get; }

        /// <summary>Its place in <see cref="QuestStep.Goals"/>.</summary>
        public int Goal { get; }

        public GoalReading Reading { get; }
    }

    /// <summary>Something a goal of the game's own had to say (<see cref="GoalContext.Note"/>).</summary>
    public sealed class GoalNote : QuestChange
    {
        internal GoalNote(Quest quest, object detail)
            : base(quest) =>
            Detail = detail;

        public object Detail { get; }
    }

    public sealed class StepCompleted : QuestChange
    {
        internal StepCompleted(Quest quest, QuestStep step)
            : base(quest) =>
            Step = step;

        public QuestStep Step { get; }
    }

    /// <summary>
    /// Every step is done. It's also an event of its own: goals and <see cref="TallyRules"/> hear it like anything the
    /// game reports.
    /// </summary>
    public sealed class QuestCompleted : QuestChange
    {
        internal QuestCompleted(Quest quest, object? receipt, QuestId? next)
            : base(quest)
        {
            Receipt = receipt;
            Next = next;
        }

        /// <summary>What <see cref="IRewards.Give"/> returned; null when the reward waits to be claimed.</summary>
        public object? Receipt { get; }

        /// <summary>The quest accepted because of it.</summary>
        public QuestId? Next { get; }
    }

    public sealed class QuestClaimed : QuestChange
    {
        internal QuestClaimed(Quest quest, object? receipt)
            : base(quest) =>
            Receipt = receipt;

        /// <summary>What <see cref="IRewards.Give"/> returned.</summary>
        public object? Receipt { get; }
    }

    /// <summary>It ended without being completed.</summary>
    public sealed class QuestEnded : QuestChange
    {
        internal QuestEnded(Quest quest, QuestStatus status)
            : base(quest) =>
            Status = status;

        /// <summary>
        /// <see cref="QuestStatus.Closed"/>, <see cref="QuestStatus.Failed"/>, or <see cref="QuestStatus.Offered"/> when
        /// the player abandoned it.
        /// </summary>
        public QuestStatus Status { get; }
    }

    /// <summary>The player follows another quest, or none.</summary>
    public sealed class TrackedQuestChanged : Change
    {
        internal TrackedQuestChanged(QuestId? quest) => Quest = quest;

        public QuestId? Quest { get; }
    }
}
