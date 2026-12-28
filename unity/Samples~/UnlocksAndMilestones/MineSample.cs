using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;
using UnityEngine;
using UnityEngine.UIElements;

namespace BrunoCPF.Waymark.Samples.UnlocksAndMilestones
{
    /// <summary>
    /// A tiny mining game with no quests and no assets: buttons that unlock as you play, and milestones to claim.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MineSample : MonoBehaviour, IRewards
    {
        private const int DrillPrice = 30;

        private const string OwnsDrill = "owns-drill";

        [SerializeField] private VisualTreeAsset _milestoneRow;

        private readonly Dictionary<FeatureId, Button> _buttons = new Dictionary<FeatureId, Button>();
        private readonly Dictionary<FeatureId, string> _names = new Dictionary<FeatureId, string>();
        private readonly Dictionary<string, VisualElement> _rows = new Dictionary<string, VisualElement>();
        private Miner _miner;
        private GameFacts _facts;
        private MilestoneBoard _milestones;
        private Label _stats;

        private void OnEnable()
        {
            _buttons.Clear();
            _names.Clear();
            _rows.Clear();
            _miner = new Miner();
            _facts = new GameFacts(_miner, new TallyRules()
                .Add<Dug>(dug => dug.Ore, _ => new[] { "ore-dug" })
                .Add<Sold>(sold => sold.Coins, _ => new[] { "coins-earned" }));
            var unlocks = new FeatureUnlocks(_facts, Features());
            _milestones = new MilestoneBoard(_facts, Milestones(), rewards: this);

            BuildScreen(GetComponent<UIDocument>().rootVisualElement);

            // The whole link between the rules and the screen.
            unlocks.Changed += ShowFeature;
            _milestones.Changed += ShowMilestone;
            _facts.Begin();
            ShowStats();
        }

        private static Feature[] Features() => new[]
        {
            // Always there, but not always usable.
            new Feature("dig", disabledBy: new[]
            {
                new Restriction(Condition.When<Miner>(miner => miner.Energy == 0), "too tired"),
            }),

            new Feature("rest", unlockedBy: Condition.AtLeast(Measure.Total("ore-dug"), 3), disabledBy: new[]
            {
                new Restriction(Condition.When<Miner>(miner => miner.Energy == Miner.MostEnergy), "not tired"),
            }),

            // Shown for good once earned, even when there's no ore left.
            new Feature("sell", unlockedBy: Condition.AtLeast(Measure.Total("ore-dug"), 5), disabledBy: new[]
            {
                new Restriction(Condition.When<Miner>(miner => miner.Ore == 0), "no ore"),
            }),

            new Feature("buy-drill", requires: new FeatureId[] { "shop" }, disabledBy: new[]
            {
                new Restriction(new Flag(OwnsDrill), "you own it"),
                new Restriction(Condition.When<Miner>(miner => miner.Coins < DrillPrice), $"costs {DrillPrice} coins"),
            }),

            // Not a button: features can also be a part of the game that others need.
            new Feature("shop", unlockedBy: Condition.AtLeast(Measure.Total("coins-earned"), 10)),
        };

        private static Milestone[] Milestones() => new[]
        {
            new Milestone("Dig up ore", Measure.Total("ore-dug"), new[]
            {
                new MilestoneTier(10, new Coins(5)),
                new MilestoneTier(50, new Coins(20)),
                new MilestoneTier(200, new Coins(100)),
            }),
            new Milestone("Earn coins by selling", Measure.Total("coins-earned"), new[]
            {
                new MilestoneTier(20, new Coins(10)),
                new MilestoneTier(100, new Coins(40)),
            }),

            // The player sees there's something, but not what, until the shop opens.
            new Milestone(
                "Buy the drill",
                Measure.Met(new Flag(OwnsDrill)),
                new[] { new MilestoneTier(1, new Coins(25)) },
                MilestoneVisibility.Teased,
                revealedWhen: Condition.AtLeast(Measure.Total("coins-earned"), 10)),
        };

        /// <summary>Waymark calls this once for each reward claimed.</summary>
        public object Give(object reward)
        {
            _miner.Coins += ((Coins)reward).Amount;
            return reward;
        }

        private void Dig()
        {
            int ore = _facts.Has(OwnsDrill) ? 5 : 1;
            _miner.Energy--;
            _miner.Ore += ore;
            _facts.Report(new Dug(ore));
        }

        private void Rest()
        {
            // Nothing counts resting, so there's no event for it: just look at the miner again.
            _miner.Energy = Miner.MostEnergy;
            _facts.Refresh();
        }

        private void Sell()
        {
            int coins = _miner.Ore;
            _miner.Ore = 0;
            _miner.Coins += coins;
            _facts.Report(new Sold(coins));
        }

        private void BuyDrill()
        {
            _miner.Coins -= DrillPrice;
            _facts.Set(OwnsDrill);
        }

        private void ShowFeature(FeatureId feature, FeatureState state)
        {
            if (!_buttons.TryGetValue(feature, out Button button))
            {
                return;
            }

            button.style.display = state.IsShown ? DisplayStyle.Flex : DisplayStyle.None;
            button.SetEnabled(state.IsUsable);
            button.text = state.Reason == null ? _names[feature] : $"{_names[feature]} ({state.Reason})";
        }

        private void ShowMilestone(MilestoneView view)
        {
            VisualElement row = _rows[view.Milestone.Id];
            IReadOnlyList<MilestoneTier> tiers = view.Milestone.Tiers;
            bool done = view.Claimed == tiers.Count;
            long target = tiers[Math.Min(view.Claimed, tiers.Count - 1)].Target;
            row.EnableInClassList("milestone--done", done);
            row.Q<Label>("title").text = view.IsRevealed ? view.Milestone.Id : "???";
            row.Q<Label>("count").text = !view.IsRevealed ? "" : done ? "Done" : $"{Math.Min(view.Value, target)} / {target}";
            row.Q("fill").style.width = Length.Percent(view.IsRevealed ? Math.Min(100f, 100f * view.Value / target) : 0f);
            row.Q<Button>("claim").style.visibility = view.Claimable > 0 ? Visibility.Visible : Visibility.Hidden;
        }

        private void ShowStats() =>
            _stats.text = $"Energy {_miner.Energy} / {Miner.MostEnergy}\nOre {_miner.Ore}\nCoins {_miner.Coins}";

        private void BuildScreen(VisualElement root)
        {
            _stats = root.Q<Label>("stats");
            AddButton(root, "dig", Dig);
            AddButton(root, "rest", Rest);
            AddButton(root, "sell", Sell);
            AddButton(root, "buy-drill", BuyDrill);

            VisualElement list = root.Q("milestones");
            foreach (string id in _milestones.All.Select(view => view.Milestone.Id))
            {
                VisualElement row = _milestoneRow.Instantiate();
                row.Q<Button>("claim").clicked += () => Act(() => _milestones.Claim(id));
                list.Add(row);
                _rows.Add(id, row);
            }
        }

        private void AddButton(VisualElement root, FeatureId feature, Action act)
        {
            Button button = root.Q<Button>(feature.Value);
            button.clicked += () => Act(act);
            _buttons.Add(feature, button);
            _names.Add(feature, button.text);
        }

        private void Act(Action act)
        {
            act();
            ShowStats();
        }
    }
}
