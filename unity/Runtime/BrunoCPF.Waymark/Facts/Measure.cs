using System;

namespace BrunoCPF.Waymark
{
    /// <summary>How a number is best shown.</summary>
    public enum MeasureShape
    {
        Count,
        Percent,
        YesNo,
    }

    /// <summary>A number the rules can ask for at any time. Reading it must not change anything.</summary>
    public abstract class Measure
    {
        public virtual MeasureShape Shape => MeasureShape.Count;

        public abstract long Read(GameFacts facts);

        /// <summary>A running total, counted since the game started.</summary>
        public static Measure Total(string tally) => new TotalMeasure(Names.Require(tally, nameof(tally)));

        /// <summary>A number from the game's own world object.</summary>
        public static Measure Of<TWorld>(Func<TWorld, long> read, MeasureShape shape = MeasureShape.Count)
            where TWorld : class =>
            new WorldMeasure<TWorld>(read ?? throw new ArgumentNullException(nameof(read)), shape);

        /// <summary>1 while a condition holds, otherwise 0.</summary>
        public static Measure Met(Condition condition) =>
            new ConditionMeasure(condition ?? throw new ArgumentNullException(nameof(condition)));

        /// <summary>The condition it reads, for checking content; null for any other measure.</summary>
        internal virtual Condition? Source => null;

        /// <summary>Why a target can't be reached or makes no sense; null when it's fine.</summary>
        internal string? RefuseTarget(long target) =>
            target < 1 ? "A target is at least 1."
            : Shape == MeasureShape.YesNo && target != 1 ? "A yes/no measure has the target 1."
            : Shape == MeasureShape.Percent && target > 100 ? "A percentage goes up to 100."
            : null;

        private sealed class ConditionMeasure : Measure
        {
            private readonly Condition _condition;

            public ConditionMeasure(Condition condition) => _condition = condition;

            public override MeasureShape Shape => MeasureShape.YesNo;

            internal override Condition? Source => _condition;

            public override long Read(GameFacts facts) => _condition.IsMet(facts) ? 1 : 0;
        }

        private sealed class TotalMeasure : Measure
        {
            private readonly string _tally;

            public TotalMeasure(string tally) => _tally = tally;

            public override long Read(GameFacts facts) => facts.Total(_tally);
        }

        private sealed class WorldMeasure<TWorld> : Measure<TWorld>
            where TWorld : class
        {
            private readonly Func<TWorld, long> _read;

            public WorldMeasure(Func<TWorld, long> read, MeasureShape shape)
            {
                _read = read;
                Shape = shape;
            }

            public override MeasureShape Shape { get; }

            protected override long Read(TWorld world) => _read(world);
        }
    }

    /// <summary>Base for a game's own measures of its world object.</summary>
    public abstract class Measure<TWorld> : Measure
        where TWorld : class
    {
        protected abstract long Read(TWorld world);

        public sealed override long Read(GameFacts facts) =>
            Read((facts ?? throw new ArgumentNullException(nameof(facts))).World<TWorld>());
    }
}
