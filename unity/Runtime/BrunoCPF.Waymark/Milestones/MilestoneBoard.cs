using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Quests;

namespace BrunoCPF.Waymark.Milestones
{
    /// <summary>The player's milestones, kept current from <see cref="GameFacts"/>.</summary>
    public sealed class MilestoneBoard
    {
        private readonly GameFacts _facts;
        private readonly Tracker _tracker;

        /// <param name="facts">What it reads. Create this before calling its <see cref="GameFacts.Begin"/>.</param>
        /// <param name="milestones">The milestones, in the order the UI lists them.</param>
        /// <param name="rewards">Gives the rewards; needed when a tier has one.</param>
        /// <param name="saved">A state from <see cref="Capture"/>; null for a new game.</param>
        /// <exception cref="ArgumentException">
        /// Two milestones share an id, a tier has a reward nobody gives, or the save is damaged or newer.
        /// </exception>
        public MilestoneBoard(
            GameFacts facts,
            IEnumerable<Milestone> milestones,
            IRewards? rewards = null,
            MilestonesState? saved = null)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            Milestone[] all = (milestones ?? throw new ArgumentNullException(nameof(milestones))).ToArray();
            IReadOnlyList<Problem> problems = Check(all);
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join("\n", problems), nameof(milestones));
            }

            if (rewards is null && Array.Find(all, static one => one.Tiers.Any(static tier => tier.Reward != null)) is { } rewarded)
            {
                throw new ArgumentException($"{rewarded} has a reward, but nothing gives rewards.", nameof(rewards));
            }

            _tracker = new Tracker(this, all, rewards, saved);
            facts.Attach(_tracker);
        }

        /// <summary>
        /// A milestone reads differently: refresh its UI. Raised for every milestone at <see cref="GameFacts.Begin"/>.
        /// </summary>
        public event Action<MilestoneView>? Changed;

        /// <summary>Every milestone, revealed or not, in the order given.</summary>
        public IReadOnlyList<MilestoneView> All =>
            _tracker.Entries.Select(static entry => entry.View).ToList().AsReadOnly();

        /// <summary>
        /// What in the save didn't fit the content. A milestone that no longer exists is kept and saved again, in case
        /// it comes back.
        /// </summary>
        public IReadOnlyList<Problem> LoadProblems => _tracker.LoadProblems.AsReadOnly();

        /// <exception cref="ArgumentException">There's no such milestone.</exception>
        public MilestoneView this[string id] => _tracker.Get(id).View;

        /// <summary>Every problem with a set of milestones, for editor tools and builds; empty when it's sound.</summary>
        public static IReadOnlyList<Problem> Check(IEnumerable<Milestone> milestones)
        {
            Milestone[] all = (milestones ?? throw new ArgumentNullException(nameof(milestones))).ToArray();
            if (Array.IndexOf(all, null!) >= 0)
            {
                throw new ArgumentException("A milestone is null.", nameof(milestones));
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            return all.Where(milestone => !ids.Add(milestone.Id))
                .Select(static milestone => new Problem(milestone.Id, "Two milestones have this id."))
                .ToList()
                .AsReadOnly();
        }

        /// <summary>
        /// Claims the next reached tier. Called while something else is being handled, it waits its turn.
        /// </summary>
        /// <returns>Whether there's one to claim.</returns>
        public bool Claim(string id)
        {
            Entry entry = _tracker.Get(id);
            _facts.RequireBegun();
            if (entry.View.Claimable == 0)
            {
                return false;
            }

            _facts.Apply(() => _tracker.Claim(entry, 1));
            return true;
        }

        /// <summary>Claims every reached tier of every milestone, as <see cref="Claim"/> does.</summary>
        /// <returns>How many there are to claim.</returns>
        public int ClaimAll()
        {
            _facts.RequireBegun();
            int claimable = _tracker.Entries.Sum(static entry => entry.View.Claimable);
            if (claimable > 0)
            {
                _facts.Apply(() =>
                {
                    foreach (Entry entry in _tracker.Entries)
                    {
                        _tracker.Claim(entry, int.MaxValue);
                    }
                });
            }

            return claimable;
        }

        /// <summary>The state to save.</summary>
        public MilestonesState Capture() => _tracker.Capture();

        private sealed class Entry
        {
            private MilestoneView? _view;

            public Entry(Milestone milestone) => Milestone = milestone;

            public Milestone Milestone { get; }

            public bool Revealed { get; private set; }

            public long Value { get; private set; }

            public int Reached { get; private set; }

            public int Claimed { get; private set; }

            public MilestoneView View => _view ??= new MilestoneView(Milestone, Revealed, Value, Reached, Claimed);

            /// <summary>Whether that changed anything.</summary>
            public bool Set(bool revealed, long value, int reached, int claimed)
            {
                if (Revealed == revealed && Value == value && Reached == reached && Claimed == claimed)
                {
                    return false;
                }

                Revealed = revealed;
                Value = value;
                Reached = reached;
                Claimed = claimed;
                _view = null;
                return true;
            }
        }

        private sealed class Tracker : IFactsSystem
        {
            private readonly MilestoneBoard _owner;
            private readonly IRewards? _rewards;
            private readonly Dictionary<string, Entry> _byId;
            private readonly Dictionary<Entry, MilestoneView> _published = new Dictionary<Entry, MilestoneView>();
            private readonly List<MilestoneState> _strays = new List<MilestoneState>();

            public Tracker(MilestoneBoard owner, Milestone[] milestones, IRewards? rewards, MilestonesState? saved)
            {
                _owner = owner;
                _rewards = rewards;
                Entries = milestones.Select(static milestone => new Entry(milestone)).ToList();
                _byId = Entries.ToDictionary(static entry => entry.Milestone.Id, StringComparer.Ordinal);
                if (saved != null)
                {
                    Load(saved);
                }
            }

            public List<Entry> Entries { get; }

            public List<Problem> LoadProblems { get; } = new List<Problem>();

            public Entry Get(string id) =>
                _byId.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out Entry? entry)
                    ? entry
                    : throw new ArgumentException($"There's no milestone \"{id}\".", nameof(id));

            public void Hear(object happened, IReadOnlyDictionary<string, long> added)
            {
            }

            public bool Settle()
            {
                // The game's measures run here and can throw, so everything is read before anything is committed.
                var read = Entries.Select(entry => (
                    Entry: entry,
                    Revealed: entry.Revealed || entry.Milestone.RevealedWhen?.IsMet(_owner._facts) != false,
                    Value: entry.Milestone.Measure.Read(_owner._facts))).ToList();
                bool moved = false;
                foreach ((Entry entry, bool revealed, long value) in read)
                {
                    Milestone milestone = entry.Milestone;
                    bool wasRevealed = entry.Revealed;
                    int before = entry.Reached;
                    int reached = Math.Max(before, milestone.Tiers.Count(tier => value >= tier.Target));
                    moved |= entry.Set(revealed, value, reached, entry.Claimed)
                        && (revealed != wasRevealed || reached != before);
                    if (!revealed)
                    {
                        continue;
                    }

                    if (!wasRevealed && milestone.Visibility != MilestoneVisibility.Open)
                    {
                        _owner._facts.Record(new MilestoneRevealed(milestone));
                    }

                    for (int tier = wasRevealed ? before : entry.Claimed; tier < reached; tier++)
                    {
                        _owner._facts.Record(new MilestoneReached(milestone, tier));
                    }

                    if (milestone.RewardTiming == RewardTiming.OnCompletion && entry.View.Claimable > 0)
                    {
                        Claim(entry, int.MaxValue);
                        moved = true;
                    }
                }

                return moved;
            }

            /// <summary>Gives the next claimable tiers' rewards, up to a number of them.</summary>
            public void Claim(Entry entry, int most)
            {
                for (int i = 0; i < most && entry.View.Claimable > 0; i++)
                {
                    int tier = entry.Claimed;
                    _ = entry.Set(entry.Revealed, entry.Value, entry.Reached, tier + 1);
                    object? receipt = null;
                    try
                    {
                        object? reward = entry.Milestone.Tiers[tier].Reward;
                        receipt = reward is null ? null : _rewards!.Give(reward);
                    }
                    catch (Exception e)
                    {
                        _owner._facts.Defer(e);
                    }

                    _owner._facts.Record(new MilestoneClaimed(entry.Milestone, tier, receipt));
                }
            }

            public void Publish(Action<Action> notify)
            {
                Delegate[] handlers = _owner.Changed?.GetInvocationList() ?? Array.Empty<Delegate>();
                foreach (Entry entry in Entries)
                {
                    MilestoneView view = entry.View;
                    if (_published.TryGetValue(entry, out MilestoneView? last) && ReferenceEquals(last, view))
                    {
                        continue;
                    }

                    _published[entry] = view;
                    foreach (Delegate handler in handlers)
                    {
                        notify(() => ((Action<MilestoneView>)handler)(view));
                    }
                }
            }

            public MilestonesState Capture() => new MilestonesState
            {
                version = MilestonesState.CurrentVersion,
                milestones = Entries
                    .Select(static entry => new MilestoneState
                    {
                        id = entry.Milestone.Id,
                        revealed = entry.Revealed,
                        reached = entry.Reached,
                        claimed = entry.Claimed,
                    })
                    .Concat(_strays.Select(Copy))
                    .ToList(),
            };

            private static MilestoneState Copy(MilestoneState state) => new MilestoneState
            {
                id = state.id,
                revealed = state.revealed,
                reached = state.reached,
                claimed = state.claimed,
            };

            private void Load(MilestonesState saved)
            {
                SavedState.CheckVersion(saved.version, MilestonesState.CurrentVersion);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (MilestoneState state in saved.milestones ?? new List<MilestoneState>())
                {
                    string id = Names.Require(state?.id, nameof(saved));
                    if (!seen.Add(id) || state!.claimed < 0 || state.claimed > state.reached)
                    {
                        throw new ArgumentException($"The saved milestone {id} is damaged or listed twice.", nameof(saved));
                    }

                    if (!_byId.TryGetValue(id, out Entry? entry))
                    {
                        _strays.Add(Copy(state));
                        LoadProblems.Add(new Problem(id, "The save has this milestone, but the game doesn't."));
                        continue;
                    }

                    int tiers = entry.Milestone.Tiers.Count;
                    if (state.reached > tiers)
                    {
                        LoadProblems.Add(new Problem(id, $"The save reached {state.reached} tiers, and there are {tiers} now."));
                    }

                    _ = entry.Set(state.revealed, 0, Math.Min(state.reached, tiers), Math.Min(state.claimed, tiers));
                }
            }
        }
    }
}
