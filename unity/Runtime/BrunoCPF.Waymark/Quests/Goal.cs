using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>
    /// One thing to do in a step. A goal keeps no state of its own: the journal saves one number for it, and only the
    /// goal knows what the number means.
    /// </summary>
    public abstract class Goal
    {
        /// <summary>What <see cref="GoalReading.Value"/> goes up to.</summary>
        public abstract long Target { get; }

        public virtual MeasureShape Shape => MeasureShape.Count;

        /// <summary>The condition it reads, for checking content; null for any other goal.</summary>
        internal virtual Condition? Source => null;

        /// <summary>
        /// Something happened while the step is active. This may act on the game (take the items handed over); if it
        /// throws, the number stays as it was.
        /// </summary>
        /// <param name="saved">The number saved so far; 0 when the step starts.</param>
        /// <param name="happened">What the game reported, or a <see cref="QuestCompleted"/>.</param>
        /// <param name="context">The facts, and a way to tell the UI more.</param>
        /// <returns>The number to save from now on.</returns>
        protected internal virtual long OnEvent(long saved, object happened, GoalContext context) => saved;

        /// <summary>How it stands now. Reading must not change anything.</summary>
        protected internal abstract GoalReading Read(long saved, GameFacts facts);

        /// <summary>Counts what's added to a total from when the step starts. Never goes down.</summary>
        public static Goal Count(string tally, long target = 1) =>
            new CountGoal(Names.Require(tally, nameof(tally)), RequireTarget(target));

        /// <summary>Reads a measure as it stands. It can go down again until the step completes.</summary>
        public static Goal Reach(Measure measure, long target = 1)
        {
            _ = measure ?? throw new ArgumentNullException(nameof(measure));
            return measure.RefuseTarget(target) is { } refusal
                ? throw new ArgumentOutOfRangeException(nameof(target), target, refusal)
                : new ReachGoal(measure, target);
        }

        /// <summary>Met by one matching event, and stays met.</summary>
        public static Goal Once<TEvent>(Func<TEvent, bool> matches) =>
            new OnceGoal<TEvent>(matches ?? throw new ArgumentNullException(nameof(matches)));

        /// <summary>Met while a condition holds.</summary>
        public static Goal Met(Condition condition) => Reach(Measure.Met(condition));

        private static long RequireTarget(long target) =>
            target < 1 ? throw new ArgumentOutOfRangeException(nameof(target), target, "A target is at least 1.") : target;

        private sealed class CountGoal : Goal
        {
            private readonly string _tally;

            public CountGoal(string tally, long target)
            {
                _tally = tally;
                Target = target;
            }

            public override long Target { get; }

            protected internal override long OnEvent(long saved, object happened, GoalContext context) =>
                TallyRules.Sum(saved, context.Added(_tally));

            protected internal override GoalReading Read(long saved, GameFacts facts) => GoalReading.Of(saved, Target);
        }

        private sealed class ReachGoal : Goal
        {
            private readonly Measure _measure;

            public ReachGoal(Measure measure, long target)
            {
                _measure = measure;
                Target = target;
            }

            public override long Target { get; }

            public override MeasureShape Shape => _measure.Shape;

            internal override Condition? Source => _measure.Source;

            protected internal override GoalReading Read(long saved, GameFacts facts) =>
                GoalReading.Of(_measure.Read(facts), Target);
        }

        private sealed class OnceGoal<TEvent> : Goal
        {
            private readonly Func<TEvent, bool> _matches;

            public OnceGoal(Func<TEvent, bool> matches) => _matches = matches;

            public override long Target => 1;

            public override MeasureShape Shape => MeasureShape.YesNo;

            protected internal override long OnEvent(long saved, object happened, GoalContext context) =>
                saved == 0 && happened is TEvent match && _matches(match) ? 1 : saved;

            protected internal override GoalReading Read(long saved, GameFacts facts) => GoalReading.Of(saved, 1);
        }
    }

    /// <summary>How a goal stands.</summary>
    public readonly struct GoalReading : IEquatable<GoalReading>
    {
        /// <param name="value">How far it is, for the UI.</param>
        /// <param name="met">Whether it counts as done.</param>
        /// <param name="ready">Not met, but only the last act is missing (hand the items over).</param>
        public GoalReading(long value, bool met, bool ready = false)
        {
            Value = value;
            Met = met;
            Ready = ready;
        }

        public long Value { get; }

        public bool Met { get; }

        public bool Ready { get; }

        /// <summary>A plain "value of target", kept between 0 and the target.</summary>
        public static GoalReading Of(long value, long target) =>
            new GoalReading(Math.Max(0, Math.Min(value, target)), value >= target);

        public bool Equals(GoalReading other) => Value == other.Value && Met == other.Met && Ready == other.Ready;

        public override bool Equals(object? obj) => obj is GoalReading other && Equals(other);

        public override int GetHashCode() => (Value.GetHashCode() * 397) ^ ((Met ? 1 : 0) | (Ready ? 2 : 0));

        public override string ToString() => $"{Value}{(Met ? " (met)" : Ready ? " (ready)" : "")}";
    }

    /// <summary>What a goal can use while it handles an event. Don't keep it.</summary>
    public sealed class GoalContext
    {
        private readonly IReadOnlyDictionary<string, long> _added;
        private readonly Quest _quest;

        internal GoalContext(GameFacts facts, Quest quest, IReadOnlyDictionary<string, long> added)
        {
            Facts = facts;
            _quest = quest;
            _added = added;
        }

        public GameFacts Facts { get; }

        /// <summary>How much this event added to a total.</summary>
        public long Added(string tally) => _added.TryGetValue(tally, out long added) ? added : 0;

        /// <summary>Adds a <see cref="GoalNote"/> to the changes, so the UI can show what the goal did.</summary>
        public void Note(object detail) =>
            Facts.Record(new GoalNote(_quest, detail ?? throw new ArgumentNullException(nameof(detail))));
    }
}
