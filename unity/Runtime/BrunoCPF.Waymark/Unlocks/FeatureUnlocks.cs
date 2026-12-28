using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Unlocks
{
    /// <summary>
    /// Which features are locked, disabled or unlocked, kept current from <see cref="GameFacts"/>. Everything is locked
    /// until <see cref="GameFacts.Begin"/>.
    /// </summary>
    public sealed class FeatureUnlocks
    {
        private readonly GameFacts _facts;
        private readonly Tracker _tracker;

        /// <param name="facts">What it reads. Create this before calling its <see cref="GameFacts.Begin"/>.</param>
        /// <param name="features">The features, in the order their unlocks are announced.</param>
        /// <param name="saved">A state from <see cref="Capture"/>; null for a new game.</param>
        /// <exception cref="ArgumentException">
        /// The features have a problem (<see cref="Check"/> lists them all), or the save is damaged or newer.
        /// </exception>
        public FeatureUnlocks(GameFacts facts, IEnumerable<Feature> features, UnlocksState? saved = null)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            Feature[] all = (features ?? throw new ArgumentNullException(nameof(features))).ToArray();
            IReadOnlyList<Problem> problems = Check(all);
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join("\n", problems), nameof(features));
            }

            Features = Array.AsReadOnly(all);
            _tracker = new Tracker(this, saved);
            facts.Attach(_tracker);
        }

        /// <summary>
        /// A feature reads differently: its access or its reason. Raised for every feature at
        /// <see cref="GameFacts.Begin"/>, so one handler sets up the UI and keeps it current.
        /// </summary>
        public event Action<FeatureId, FeatureState>? Changed;

        public IReadOnlyList<Feature> Features { get; }

        /// <exception cref="ArgumentException">There's no such feature.</exception>
        public FeatureState this[FeatureId id] =>
            _tracker.States.TryGetValue(id, out FeatureState state) ? state : throw Unknown(id, nameof(id));

        /// <summary>Every problem with a set of features, for editor tools and builds; empty when it's sound.</summary>
        public static IReadOnlyList<Problem> Check(IEnumerable<Feature> features)
        {
            Feature[] all = (features ?? throw new ArgumentNullException(nameof(features))).ToArray();
            if (Array.IndexOf(all, null!) >= 0)
            {
                throw new ArgumentException("A feature is null.", nameof(features));
            }

            var problems = new List<Problem>();
            var byId = new Dictionary<FeatureId, Feature>();
            foreach (Feature feature in all)
            {
                if (!byId.TryAdd(feature.Id, feature))
                {
                    problems.Add(new Problem(feature.Id.Value, "Two features have this id."));
                }
            }

            foreach (Feature feature in all)
            {
                foreach (FeatureId missing in feature.Requires.Where(id => !byId.ContainsKey(id)))
                {
                    problems.Add(new Problem(feature.Id.Value, $"It requires {missing}, which doesn't exist."));
                }

                if (RequiresItself(feature))
                {
                    problems.Add(new Problem(feature.Id.Value, "It requires itself, directly or through others."));
                }
            }

            return problems.AsReadOnly();

            bool RequiresItself(Feature feature)
            {
                var seen = new HashSet<FeatureId>();
                var next = new Stack<FeatureId>(feature.Requires);
                while (next.Count > 0)
                {
                    FeatureId id = next.Pop();
                    if (id == feature.Id)
                    {
                        return true;
                    }

                    if (seen.Add(id) && byId.TryGetValue(id, out Feature? required))
                    {
                        foreach (FeatureId further in required.Requires)
                        {
                            next.Push(further);
                        }
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Disables features until the result is disposed (a boss fight, a cutscene). Of several, the latest gives the
        /// reason; a feature's own restrictions come before any of these. Not saved.
        /// </summary>
        public IDisposable Restrict(string reason, params FeatureId[] features)
        {
            _ = Names.Require(reason, nameof(reason));
            _ = features ?? throw new ArgumentNullException(nameof(features));
            if (features.Length == 0)
            {
                throw new ArgumentException("Name at least one feature.", nameof(features));
            }

            foreach (FeatureId id in features)
            {
                if (!_tracker.States.ContainsKey(id))
                {
                    throw Unknown(id, nameof(features));
                }
            }

            var limit = new Limit(this, reason, features);
            _facts.Apply(() => _tracker.Limits.Add(limit));
            return limit;
        }

        /// <summary>The state to save.</summary>
        public UnlocksState Capture() => new UnlocksState
        {
            version = UnlocksState.CurrentVersion,
            unlocked = _tracker.Kept.Select(static id => id.Value).OrderBy(static id => id, StringComparer.Ordinal).ToList(),
        };

        private static ArgumentException Unknown(FeatureId id, string parameter) =>
            new ArgumentException($"There's no feature \"{id}\".", parameter);

        private sealed class Limit : IDisposable
        {
            private readonly FeatureUnlocks _owner;
            private readonly HashSet<FeatureId> _features;
            private bool _disposed;

            public Limit(FeatureUnlocks owner, string reason, IEnumerable<FeatureId> features)
            {
                _owner = owner;
                _features = new HashSet<FeatureId>(features);
                Reason = reason;
            }

            public string Reason { get; }

            public bool Covers(FeatureId id) => _features.Contains(id);

            public void Dispose()
            {
                if (!_disposed)
                {
                    _disposed = true;
                    _owner._facts.Apply(() => _owner._tracker.Limits.Remove(this));
                }
            }
        }

        private sealed class Tracker : IFactsSystem
        {
            private readonly FeatureUnlocks _owner;
            private readonly List<Feature> _requirementsFirst = new List<Feature>();
            private readonly Dictionary<FeatureId, FeatureState> _published = new Dictionary<FeatureId, FeatureState>();

            public Tracker(FeatureUnlocks owner, UnlocksState? saved)
            {
                _owner = owner;
                States = owner.Features.ToDictionary(static feature => feature.Id, static _ => default(FeatureState));
                var placed = new HashSet<FeatureId>();
                Dictionary<FeatureId, Feature> byId = owner.Features.ToDictionary(static feature => feature.Id);
                foreach (Feature feature in owner.Features)
                {
                    Place(feature);
                }

                if (saved is null)
                {
                    return;
                }

                SavedState.CheckVersion(saved.version, UnlocksState.CurrentVersion);

                // Ids the content no longer has are kept too, in case an update brings the feature back.
                foreach (string id in saved.unlocked ?? new List<string>())
                {
                    _ = Kept.Add(new FeatureId(id));
                }

                void Place(Feature feature)
                {
                    if (placed.Add(feature.Id))
                    {
                        foreach (FeatureId required in feature.Requires)
                        {
                            Place(byId[required]);
                        }

                        _requirementsFirst.Add(feature);
                    }
                }
            }

            public Dictionary<FeatureId, FeatureState> States { get; private set; }

            /// <summary>Unlocked for good.</summary>
            public HashSet<FeatureId> Kept { get; } = new HashSet<FeatureId>();

            public List<Limit> Limits { get; } = new List<Limit>();

            public void Hear(object happened, IReadOnlyDictionary<string, long> added)
            {
            }

            public bool Settle()
            {
                // The game's conditions run here and can throw, so nothing is committed until all have answered.
                var next = new Dictionary<FeatureId, FeatureState>(States.Count);
                foreach (Feature feature in _requirementsFirst)
                {
                    next.Add(feature.Id, Read(feature, next));
                }

                bool moved = false;
                Dictionary<FeatureId, FeatureState> before = States;
                States = next;
                foreach (Feature feature in _owner.Features)
                {
                    moved |= next[feature.Id] != before[feature.Id];
                    if (next[feature.Id].IsShown
                        && (feature.StaysUnlocked ? Kept.Add(feature.Id) : !before[feature.Id].IsShown))
                    {
                        _owner._facts.Record(new FeatureUnlocked(feature.Id));
                    }
                }

                return moved;
            }

            public void Publish(Action<Action> notify)
            {
                if (_owner.Changed is not { } handlers)
                {
                    foreach (KeyValuePair<FeatureId, FeatureState> state in States)
                    {
                        _published[state.Key] = state.Value;
                    }

                    return;
                }

                Delegate[] list = handlers.GetInvocationList();
                foreach (Feature feature in _owner.Features)
                {
                    FeatureId id = feature.Id;
                    FeatureState state = States[id];
                    if (_published.TryGetValue(id, out FeatureState last) && last == state)
                    {
                        continue;
                    }

                    _published[id] = state;
                    foreach (Delegate handler in list)
                    {
                        notify(() => ((Action<FeatureId, FeatureState>)handler)(id, state));
                    }
                }
            }

            private FeatureState Read(Feature feature, Dictionary<FeatureId, FeatureState> read)
            {
                GameFacts facts = _owner._facts;
                if (feature.Requires.Any(id => !read[id].IsShown)
                    || !((feature.StaysUnlocked && Kept.Contains(feature.Id)) || feature.UnlockedBy?.IsMet(facts) != false))
                {
                    return default;
                }

                string? reason = feature.DisabledBy.FirstOrDefault(restriction => restriction.When.IsMet(facts))?.Reason
                    ?? Limits.FindLast(limit => limit.Covers(feature.Id))?.Reason
                    ?? feature.Requires.Select(id => read[id].Reason).FirstOrDefault(static reason => reason != null);
                return reason is null ? new FeatureState(Access.Unlocked) : new FeatureState(Access.Disabled, reason);
            }
        }
    }
}
