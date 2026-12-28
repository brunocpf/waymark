using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>
    /// The player's quests, kept current from <see cref="GameFacts"/>. The quests of a new game start at
    /// <see cref="GameFacts.Begin"/>.
    /// </summary>
    /// <remarks>
    /// The methods that act (<see cref="Offer"/>, <see cref="Accept"/> and so on) return whether it's allowed now; what
    /// they change comes through <see cref="Changed"/> and <see cref="GameFacts.Settled"/>. Called while something else is
    /// being handled, they wait their turn, and do nothing if it's no longer allowed by then.
    /// </remarks>
    public sealed class QuestJournal
    {
        private readonly GameFacts _facts;
        private readonly QuestTracker _tracker;
        private readonly IQuestPolicy[] _policies;

        /// <param name="facts">What it reads. Create this before calling its <see cref="GameFacts.Begin"/>.</param>
        /// <param name="catalog">The quests.</param>
        /// <param name="rewards">Gives the rewards; needed when a quest has one.</param>
        /// <param name="policies">Limits on what the player may accept.</param>
        /// <param name="start">Quests a new game begins with; not used with <paramref name="saved"/>.</param>
        /// <param name="saved">A state from <see cref="Capture"/>; null for a new game.</param>
        /// <exception cref="ArgumentException">
        /// A start quest doesn't exist, a quest has a reward nobody gives, or the save is damaged or newer.
        /// </exception>
        /// <exception cref="InvalidOperationException">The facts have begun, or have a journal already.</exception>
        public QuestJournal(
            GameFacts facts,
            QuestCatalog catalog,
            IRewards? rewards = null,
            IEnumerable<IQuestPolicy>? policies = null,
            IEnumerable<QuestId>? start = null,
            QuestsState? saved = null)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _policies = (policies ?? Array.Empty<IQuestPolicy>()).ToArray();
            if (Array.IndexOf(_policies, null!) >= 0)
            {
                throw new ArgumentException("A policy is null.", nameof(policies));
            }

            if (rewards is null && catalog.Quests.FirstOrDefault(static quest => quest.Reward != null) is { } rewarded)
            {
                throw new ArgumentException($"{rewarded} has a reward, but nothing gives rewards.", nameof(rewards));
            }

            if (facts.Find<QuestTracker>() != null)
            {
                throw new InvalidOperationException("These facts have a journal already.");
            }

            Quest[] first = (start ?? Array.Empty<QuestId>()).Select(id => Get(id, nameof(start))).ToArray();
            _tracker = new QuestTracker(facts, catalog, rewards, first, saved, () => Changed);
            facts.Attach(_tracker);
        }

        /// <summary>
        /// A quest reads differently: refresh its UI. Raised for every quest offered so far at
        /// <see cref="GameFacts.Begin"/>.
        /// </summary>
        public event Action<QuestView>? Changed;

        public QuestCatalog Catalog { get; }

        /// <summary>Every quest offered so far, oldest <see cref="QuestView.Order"/> first.</summary>
        public IReadOnlyList<QuestView> All => _tracker.Views();

        /// <summary>The quest the player follows; null for none. When it completes, this moves to the one it leads to.</summary>
        public QuestId? Tracked => _tracker.Tracked;

        /// <summary>
        /// What in the save didn't fit the content. A quest that no longer exists is kept and saved again, in case it
        /// comes back.
        /// </summary>
        public IReadOnlyList<Problem> LoadProblems => _tracker.LoadProblems;

        /// <exception cref="ArgumentException">There's no such quest.</exception>
        public QuestView this[QuestId id] => _tracker.View(Get(id, nameof(id)));

        /// <summary>Whether a quest was ever completed, claimed or not.</summary>
        public static Condition Completed(QuestId id) => new QuestCompletedCondition(id);

        /// <summary>The total of quests completed: all of them, or one category's.</summary>
        public static string CompletedTally(string? category = null) =>
            category is null ? "quests-completed" : "quests-completed/" + category;

        /// <summary>Whether it's new to the player (or repeatable and over), and its conditions hold.</summary>
        public bool CanOffer(QuestId id)
        {
            Quest quest = Get(id, nameof(id));
            return _tracker.IsFresh(quest) && _tracker.ConditionsHold(quest);
        }

        /// <summary>Whether it's offered or could be, its conditions hold, and the policies agree.</summary>
        public bool CanAccept(QuestId id)
        {
            Quest quest = Get(id, nameof(id));
            return (_tracker.IsFresh(quest) || Is(quest, QuestStatus.Offered))
                && _tracker.ConditionsHold(quest)
                && Array.TrueForAll(_policies, policy => policy.CanAccept(quest, this));
        }

        /// <summary>Lists it as offered, for the player to accept or leave.</summary>
        public bool Offer(QuestId id) => Act(id, _ => CanOffer(id), _tracker.Offer);

        /// <summary>Starts it. It needn't be offered first.</summary>
        public bool Accept(QuestId id) => Act(id, _ => CanAccept(id), _tracker.Accept);

        /// <summary>Gives the reward of a completed quest.</summary>
        public bool Claim(QuestId id) => Act(id, quest => Is(quest, QuestStatus.ReadyToClaim), _tracker.Claim);

        /// <summary>Ends an active quest as failed: a timer ran out, an escort died.</summary>
        public bool Fail(QuestId id) =>
            Act(id, quest => Is(quest, QuestStatus.Active), quest => _tracker.End(quest, QuestStatus.Failed));

        /// <summary>The player drops an active quest: its progress is lost, and it's offered again.</summary>
        public bool Abandon(QuestId id) =>
            Act(id, quest => Is(quest, QuestStatus.Active), quest => _tracker.End(quest, QuestStatus.Offered));

        /// <summary>The player has looked at it: it isn't new any more.</summary>
        public void MarkSeen(QuestId id) => _ = Act(id, quest => _tracker.View(quest).IsNew, _tracker.MarkSeen);

        /// <summary>Follows an active quest, or none with null.</summary>
        public bool Track(QuestId? id)
        {
            if (id is { } quest)
            {
                return Act(quest, found => Is(found, QuestStatus.Active), found => _tracker.Track(found.Id));
            }

            _facts.RequireBegun();
            _facts.Apply(() => _tracker.Track(null));
            return true;
        }

        /// <summary>The state to save.</summary>
        public QuestsState Capture() => _tracker.Capture();

        private bool Is(Quest quest, QuestStatus status) => _tracker.View(quest).Status == status;

        private Quest Get(QuestId id, string parameter) =>
            Catalog.Find(id) ?? throw new ArgumentException($"There's no quest \"{id}\".", parameter);

        private bool Act(QuestId id, Func<Quest, bool> allowed, Action<Quest> act)
        {
            Quest quest = Get(id, nameof(id));
            _facts.RequireBegun();
            if (!allowed(quest))
            {
                return false;
            }

            _facts.Apply(() =>
            {
                if (allowed(quest))
                {
                    act(quest);
                }
            });
            return true;
        }
    }
}
