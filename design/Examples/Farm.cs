using System;
using BrunoCPF.Waymark;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;

namespace Examples.Farm
{
    public sealed class Harvested { public string Crop = ""; public int Amount; }
    public sealed class Coins { public Coins(int amount) => Amount = amount; public int Amount { get; } }
    public sealed class Farmer { public int Energy; public int Friendship; }

    /// <summary>Daily orders, amounts, claiming at a board, "any two of three" and a deadline.</summary>
    public sealed class Game : IRewards
    {
        private readonly GameFacts _facts;
        private readonly QuestJournal _quests;
        private readonly FeatureUnlocks _unlocks;

        public Game(Farmer farmer, FactsState? facts = null, QuestsState? quests = null, UnlocksState? unlocks = null)
        {
            _facts = new GameFacts(
                farmer,
                new TallyRules().Add<Harvested>(h => h.Amount, h => new[] { "harvest", "harvest/" + h.Crop }),
                facts);
            _quests = new QuestJournal(
                _facts,
                new QuestCatalog(new[]
                {
                    new Quest(
                        "daily-basket",
                        new[]
                        {
                            new QuestStep(
                                "pick",
                                new[] { Goal.Count("harvest/wheat", 20), Goal.Count("harvest/corn", 10), Goal.Count("harvest/plum", 5) },
                                needed: 2),
                        },
                        category: "daily",
                        reward: new Coins(150),
                        rewardTiming: RewardTiming.OnClaim,
                        repeatable: true),
                }),
                rewards: this,
                policies: new[] { QuestRules.MaxActive("daily", 3) },
                saved: quests);
            _unlocks = new FeatureUnlocks(
                _facts,
                new[]
                {
                    new Feature("greenhouse", Condition.AtLeast(Measure.Total("harvest"), 500)),
                    new Feature("co-op", Condition.When<Farmer>(f => f.Friendship >= 8), staysUnlocked: false),
                },
                unlocks);
            _facts.Begin();
        }

        public void NewDay()
        {
            _quests.Fail("daily-basket");
            _quests.Offer("daily-basket");
        }

        public object? Give(object reward) => reward is Coins coins ? coins : throw new ArgumentException("Unknown reward.");

        public (FactsState, QuestsState, UnlocksState) Save() => (_facts.Capture(), _quests.Capture(), _unlocks.Capture());
    }
}
