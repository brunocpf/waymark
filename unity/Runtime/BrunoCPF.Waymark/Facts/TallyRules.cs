using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark
{
    /// <summary>
    /// Which running totals an event adds to. An event matches every rule for its type, its base types and its
    /// interfaces, and one rule can name several totals.
    /// </summary>
    public sealed class TallyRules
    {
        private readonly List<Action<object, Dictionary<string, long>>> _rules =
            new List<Action<object, Dictionary<string, long>>>();

        /// <summary>Each event adds 1 to every total named.</summary>
        public TallyRules Count<TEvent>(Func<TEvent, IEnumerable<string>> keys) => Add(static _ => 1, keys);

        /// <summary>Each event adds an amount of its own (20 wheat harvested). It can't be negative.</summary>
        public TallyRules Add<TEvent>(Func<TEvent, long> amount, Func<TEvent, IEnumerable<string>> keys)
        {
            _ = amount ?? throw new ArgumentNullException(nameof(amount));
            _ = keys ?? throw new ArgumentNullException(nameof(keys));
            _rules.Add((happened, into) =>
            {
                if (happened is not TEvent match)
                {
                    return;
                }

                long add = amount(match);
                if (add < 0)
                {
                    throw new InvalidOperationException(
                        $"{typeof(TEvent).Name} adds {add}, but totals only go up. For an amount that can go down, use a measure.");
                }

                // A total named twice by one rule still counts once.
                foreach (string key in new HashSet<string>(keys(match), StringComparer.Ordinal))
                {
                    _ = Names.Require(key, nameof(keys));
                    into[key] = Sum(into.TryGetValue(key, out long sum) ? sum : 0, add);
                }
            });
            return this;
        }

        internal static long Sum(long total, long add) => total > long.MaxValue - add ? long.MaxValue : total + add;

        internal Dictionary<string, long> Read(object happened)
        {
            var into = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (Action<object, Dictionary<string, long>> rule in _rules)
            {
                rule(happened, into);
            }

            return into;
        }
    }
}
