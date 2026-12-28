using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark
{
    /// <summary>A yes/no question about the game. Asking it must not change anything.</summary>
    public abstract class Condition
    {
        public abstract bool IsMet(GameFacts facts);

        public static Condition Has(Flag flag)
        {
            _ = Names.Require(flag.Value, nameof(flag));
            return new Test(facts => facts.Has(flag));
        }

        public static Condition AtLeast(Measure measure, long value)
        {
            _ = measure ?? throw new ArgumentNullException(nameof(measure));
            return new Test(
                facts => measure.Read(facts) >= value,
                measure.Source is { } source ? new[] { source } : Array.Empty<Condition>());
        }

        /// <summary>A question for the game's own world object.</summary>
        public static Condition When<TWorld>(Func<TWorld, bool> test)
            where TWorld : class
        {
            _ = test ?? throw new ArgumentNullException(nameof(test));
            return new Test(facts => test(facts.World<TWorld>()));
        }

        public static Condition All(params Condition[] conditions)
        {
            Condition[] all = Copy(conditions);
            return new Test(facts => Array.TrueForAll(all, condition => condition.IsMet(facts)), all);
        }

        public static Condition Any(params Condition[] conditions)
        {
            Condition[] any = Copy(conditions);
            return new Test(facts => Array.Exists(any, condition => condition.IsMet(facts)), any);
        }

        public static Condition Not(Condition condition)
        {
            _ = condition ?? throw new ArgumentNullException(nameof(condition));
            return new Test(facts => !condition.IsMet(facts), condition);
        }

        /// <summary>The conditions it's made of, for checking content.</summary>
        internal virtual IReadOnlyList<Condition> Parts => Array.Empty<Condition>();

        public static implicit operator Condition(Flag flag) => Has(flag);

        private static Condition[] Copy(Condition[] conditions)
        {
            _ = conditions ?? throw new ArgumentNullException(nameof(conditions));
            return conditions.Length == 0 || Array.IndexOf(conditions, null!) >= 0
                ? throw new ArgumentException("Give at least one condition, none of them null.", nameof(conditions))
                : (Condition[])conditions.Clone();
        }

        private sealed class Test : Condition
        {
            private readonly Func<GameFacts, bool> _test;

            public Test(Func<GameFacts, bool> test, params Condition[] parts)
            {
                _test = test;
                Parts = parts;
            }

            internal override IReadOnlyList<Condition> Parts { get; }

            public override bool IsMet(GameFacts facts) => _test(facts ?? throw new ArgumentNullException(nameof(facts)));
        }
    }
}
