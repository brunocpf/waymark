using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;

namespace BrunoCPF.Waymark
{
    /// <summary>
    /// What the game reported so far: flags, running totals and the game's own world object. Unlocks, quests
    /// and milestones attach to it.
    /// <list type="number">
    /// <item>Create it, then everything that attaches to it, then call <see cref="Begin"/>.</item>
    /// <item>Say what happens with <see cref="Report(object)"/>, <see cref="Set"/> and <see cref="Refresh"/>.</item>
    /// <item>Each call settles everything first, and only then notifies, once.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// Calls made while another is being handled (from a notification, or from inside a rule) wait their turn: they
    /// return no changes, and theirs come through <see cref="Settled"/>. If a notification throws, the others and any
    /// waiting calls still run, and the first exception then reaches the outermost caller. Not thread-safe: use it from
    /// one thread.
    /// </remarks>
    public sealed class GameFacts
    {
        // Enough for any real chain of consequences; more means rules or handlers that never come to rest.
        private const int MaxPasses = 256;
        private const int MaxWaiting = 10_000;

        private readonly object? _world;
        private readonly TallyRules _rules;
        private readonly HashSet<Flag> _flags = new HashSet<Flag>();
        private readonly Dictionary<string, long> _totals = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly List<IFactsSystem> _systems = new List<IFactsSystem>();
        private readonly Queue<Action> _waiting = new Queue<Action>();

        // Recorded but not announced yet. Kept when a rule throws, so the next call still announces them.
        private readonly List<Change> _recorded = new List<Change>();
        private ExceptionDispatchInfo? _deferred;
        private bool _began;
        private bool _beginning;
        private bool _running;

        /// <param name="world">The game's read model, given to its own measures and conditions.</param>
        /// <param name="tallies">Which totals each event adds to; null for none.</param>
        /// <param name="saved">A state from <see cref="Capture"/>; null for a new game.</param>
        /// <exception cref="ArgumentException">The saved state is damaged, or from a newer version.</exception>
        public GameFacts(object? world = null, TallyRules? tallies = null, FactsState? saved = null)
        {
            _world = world;
            _rules = tallies ?? new TallyRules();
            if (saved is null)
            {
                return;
            }

            SavedState.CheckVersion(saved.version, FactsState.CurrentVersion);
            foreach (string flag in saved.flags ?? new List<string>())
            {
                _ = _flags.Add(new Flag(flag));
            }

            foreach (TallyState tally in saved.tallies ?? new List<TallyState>())
            {
                string key = Names.Require(tally?.key, nameof(saved));
                if (tally!.total < 0 || !_totals.TryAdd(key, tally.total))
                {
                    throw new ArgumentException($"The saved total {key} is negative or listed twice.", nameof(saved));
                }
            }
        }

        /// <summary>
        /// Raised after a call has settled everything, with all its changes in order; not raised when nothing changed.
        /// </summary>
        public event Action<IReadOnlyList<Change>>? Settled;

        /// <summary>Every flag set, in no order.</summary>
        public IReadOnlyCollection<Flag> Flags => _flags;

        public bool Has(Flag flag) => _flags.Contains(flag);

        /// <summary>A running total since the game started; 0 for one nothing has added to.</summary>
        public long Total(string tally) =>
            _totals.TryGetValue(tally ?? throw new ArgumentNullException(nameof(tally)), out long total) ? total : 0;

        /// <summary>The world object, as the type a rule needs.</summary>
        /// <exception cref="InvalidOperationException">There's none, or it isn't a <typeparamref name="T"/>.</exception>
        public T World<T>()
            where T : class =>
            _world as T ?? throw new InvalidOperationException(_world is null
                ? $"A rule reads {typeof(T).Name}, but GameFacts was created without a world."
                : $"A rule reads {typeof(T).Name}, but the world is a {_world.GetType().Name}.");

        /// <summary>
        /// Evaluates everything for the first time, after a new game or a load. Its changes are marked
        /// <see cref="Change.IsInitial"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">It was called before.</exception>
        public IReadOnlyList<Change> Begin()
        {
            if (_began)
            {
                throw new InvalidOperationException("Begin was already called.");
            }

            _began = true;
            _beginning = true;
            try
            {
                return Run(Settle);
            }
            finally
            {
                _beginning = false;
            }
        }

        /// <summary>Something happened. Any object of the game's own will do.</summary>
        /// <returns>What it changed, in order.</returns>
        public IReadOnlyList<Change> Report(object happened) =>
            ReportAll(new[] { happened ?? throw new ArgumentNullException(nameof(happened)) });

        /// <summary>
        /// Several things happened (a battle's results). They're handled one after another and announced together.
        /// </summary>
        public IReadOnlyList<Change> ReportAll(IEnumerable<object> happened)
        {
            object[] events = (happened ?? throw new ArgumentNullException(nameof(happened))).ToArray();
            if (Array.IndexOf(events, null!) >= 0)
            {
                throw new ArgumentException("An event is null.", nameof(happened));
            }

            RequireBegun();
            return Run(() =>
            {
                // Read every total first, so a rule that throws leaves nothing half counted.
                List<Dictionary<string, long>> added = events.Select(_rules.Read).ToList();
                ExceptionDispatchInfo? error = null;
                for (int i = 0; i < events.Length; i++)
                {
                    Tell(events[i], added[i]);
                    try
                    {
                        Settle();
                    }
                    catch (Exception e)
                    {
                        // The rest happened all the same, so it still counts.
                        error ??= ExceptionDispatchInfo.Capture(e);
                    }
                }

                error?.Throw();
            });
        }

        /// <summary>
        /// Sets a flag; one already set changes nothing. Before <see cref="Begin"/> it's only noted, which is how to
        /// add a flag an older save is missing.
        /// </summary>
        public IReadOnlyList<Change> Set(Flag flag)
        {
            _ = Names.Require(flag.Value, nameof(flag));
            if (!_began)
            {
                _ = _flags.Add(flag);
                return Array.Empty<Change>();
            }

            return Run(() =>
            {
                if (_flags.Add(flag))
                {
                    Record(new FlagSetChange(flag));
                    Settle();
                }
            });
        }

        /// <summary>The world changed in a way worth no event of its own (a level gained, an item spent).</summary>
        public IReadOnlyList<Change> Refresh()
        {
            RequireBegun();
            return Run(Settle);
        }

        /// <summary>The state to save. From a notification it's complete, except for calls still waiting.</summary>
        public FactsState Capture() => new FactsState
        {
            version = FactsState.CurrentVersion,
            flags = _flags.Select(static flag => flag.Value).OrderBy(static flag => flag, StringComparer.Ordinal).ToList(),
            tallies = _totals
                .OrderBy(static total => total.Key, StringComparer.Ordinal)
                .Select(static total => new TallyState { key = total.Key, total = total.Value })
                .ToList(),
        };

        internal void Attach(IFactsSystem system)
        {
            if (_began)
            {
                throw new InvalidOperationException("Create everything that uses the facts before calling Begin.");
            }

            _systems.Add(system);
        }

        /// <summary>Applies a system's own change and settles; before <see cref="Begin"/> it's only applied.</summary>
        internal void Apply(Action change)
        {
            if (!_began)
            {
                change();
                return;
            }

            _ = Run(() =>
            {
                change();
                Settle();
            });
        }

        /// <summary>The attached system of a type; null when there's none.</summary>
        internal T? Find<T>()
            where T : class, IFactsSystem =>
            _systems.OfType<T>().FirstOrDefault();

        internal void Record(Change change)
        {
            change.IsInitial = _beginning;
            _recorded.Add(change);
        }

        /// <summary>
        /// A system's own event (a quest completed), told while settling: it adds to the game's totals, to
        /// <paramref name="keys"/>, and every system hears it.
        /// </summary>
        internal void Announce(object happened, params string[] keys)
        {
            Dictionary<string, long> added;
            try
            {
                added = _rules.Read(happened);
            }
            catch (Exception e)
            {
                Defer(e);
                added = new Dictionary<string, long>(StringComparer.Ordinal);
            }

            foreach (string key in keys)
            {
                added[key] = TallyRules.Sum(added.TryGetValue(key, out long sum) ? sum : 0, 1);
            }

            Tell(happened, added);
        }

        /// <summary>
        /// The game's code failed somewhere that needn't stop the rest: everything settles and notifies, and then the
        /// first such exception reaches the caller.
        /// </summary>
        internal void Defer(Exception error) => _deferred ??= ExceptionDispatchInfo.Capture(error);

        internal void RequireBegun()
        {
            if (!_began)
            {
                throw new InvalidOperationException("Call Begin first.");
            }
        }

        private void Tell(object happened, Dictionary<string, long> added)
        {
            foreach (KeyValuePair<string, long> add in added)
            {
                _totals[add.Key] = TallyRules.Sum(Total(add.Key), add.Value);
            }

            foreach (IFactsSystem system in _systems)
            {
                system.Hear(happened, added);
            }
        }

        private void Settle()
        {
            for (int pass = 0; pass < MaxPasses; pass++)
            {
                bool moved = false;
                foreach (IFactsSystem system in _systems)
                {
                    moved |= system.Settle();
                }

                if (!moved)
                {
                    return;
                }
            }

            throw new InvalidOperationException("The rules keep changing one another and never settle.");
        }

        private IReadOnlyList<Change> Run(Action act)
        {
            if (_running)
            {
                _waiting.Enqueue(act);
                return Array.Empty<Change>();
            }

            ExceptionDispatchInfo? error = null;
            IReadOnlyList<Change> changes = Array.Empty<Change>();
            _running = true;
            try
            {
                if (Try(act))
                {
                    changes = Publish();
                }

                // Only the first call can be the beginning; what its notifications ask for is ordinary play.
                _beginning = false;
                for (int handled = 0; _waiting.Count > 0; handled++)
                {
                    if (handled == MaxWaiting)
                    {
                        _waiting.Clear();
                        throw new InvalidOperationException("Notifications keep reporting new events and never stop.");
                    }

                    if (Try(_waiting.Dequeue()))
                    {
                        _ = Publish();
                    }
                }
            }
            finally
            {
                _running = false;
                error ??= _deferred;
                _deferred = null;
            }

            error?.Throw();
            return changes;

            bool Try(Action step)
            {
                try
                {
                    step();
                    return true;
                }
                catch (Exception e)
                {
                    error ??= ExceptionDispatchInfo.Capture(e);
                    return false;
                }
            }

            IReadOnlyList<Change> Publish()
            {
                Change[] settled = _recorded.ToArray();
                _recorded.Clear();
                var notifications = new List<Action>();
                foreach (IFactsSystem system in _systems)
                {
                    system.Publish(notifications.Add);
                }

                if (settled.Length > 0 && Settled is { } handlers)
                {
                    foreach (Delegate handler in handlers.GetInvocationList())
                    {
                        notifications.Add(() => ((Action<IReadOnlyList<Change>>)handler)(settled));
                    }
                }

                foreach (Action notification in notifications)
                {
                    _ = Try(notification);
                }

                return settled;
            }
        }
    }
}
