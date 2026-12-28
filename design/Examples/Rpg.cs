using System.Collections.Generic;
using BrunoCPF.Waymark;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;

namespace Examples.Rpg
{
    // The game's own words: none of these exist in the package.
    public sealed record FoeDefeated(string Species, string Element, bool Captured);
    public sealed record Interacted(string With);
    public sealed record Rewards(long Experience, long Gold);
    public sealed record Delivered(string Item, int Count);

    public interface IRpgWorld
    {
        int HeroLevel { get; }
        int ItemCount(string item);
        bool Take(string item, int count);
        int Explored(string floor);
    }

    public sealed class FloorExplored : Measure<IRpgWorld>
    {
        private readonly string _floor;
        public FloorExplored(string floor) => _floor = floor;
        public override MeasureShape Shape => MeasureShape.Percent;
        protected override long Read(IRpgWorld world) => world.Explored(_floor);
    }

    /// <summary>Hand items over at an interaction: a goal that acts on the game.</summary>
    public sealed class Deliver : Goal
    {
        private readonly string _item;
        private readonly int _count;
        private readonly string _to;
        public Deliver(string item, int count, string to) { _item = item; _count = count; _to = to; }
        public override long Target => _count;

        protected override long OnEvent(long saved, object happened, GoalContext context)
        {
            if (saved > 0 || happened is not Interacted at || at.With != _to
                || !context.Facts.World<IRpgWorld>().Take(_item, _count))
            {
                return saved;
            }

            context.Note(new Delivered(_item, _count));
            return 1;
        }

        protected override GoalReading Read(long saved, GameFacts facts)
        {
            if (saved > 0)
            {
                return new GoalReading(_count, met: true);
            }

            int held = facts.World<IRpgWorld>().ItemCount(_item);
            return new GoalReading(held < _count ? held : _count, met: false, ready: held >= _count);
        }
    }

    public static class Game
    {
        public static void Run(IRpgWorld world, IRewards rewards)
        {
            // One event can add to several totals.
            var tallies = new TallyRules().Count<FoeDefeated>(foe => Keys(foe));
            var facts = new GameFacts(world, tallies);

            var quests = new QuestJournal(
                facts,
                new QuestCatalog(
                    new[]
                    {
                        new Quest(
                            "the-first-floor",
                            new[]
                            {
                                new QuestStep("explore", Goal.Reach(new FloorExplored("cellar"), 50)),
                                new QuestStep("report", Goal.Once<Interacted>(e => e.With == "librarian")),
                            },
                            category: "main",
                            reward: new Rewards(10, 500),
                            next: new[]
                            {
                                new NextQuest("side-with-the-order", when: new Flag("joined-order")),
                                new NextQuest("walk-alone"),
                            }),
                        new Quest("side-with-the-order", new[] { new QuestStep("a", Goal.Met(new Flag("met-prior"))) }, "main"),
                        new Quest("walk-alone", new[] { new QuestStep("a", Goal.Met(new Flag("left-city"))) }, "main"),
                        new Quest(
                            "candles-for-the-abbot",
                            new[] { new QuestStep("a", new Deliver("candle", 3, "abbot"), Goal.Count("defeated|species:wraith", 2)) },
                            category: "side",
                            offeredWhen: QuestJournal.Completed("the-first-floor"),
                            closedWhen: new Flag("joined-order"),
                            data: "giver.abbot"),
                    },
                    QuestRules.Storyline("main", first: "the-first-floor")),
                rewards,
                new[] { QuestRules.MaxActive("main", 1) },
                start: new QuestId[] { "the-first-floor" });

            var milestones = new MilestoneBoard(
                facts,
                new[]
                {
                    new Milestone(
                        "level",
                        Measure.Of<IRpgWorld>(w => w.HeroLevel),
                        new[] { new MilestoneTier(10, new Rewards(5, 0)), new MilestoneTier(20, new Rewards(10, 0)) }),
                    new Milestone(
                        "helper",
                        Measure.Total(QuestJournal.CompletedTally("side")),
                        new[] { new MilestoneTier(5) },
                        MilestoneVisibility.Hidden,
                        revealedWhen: new Flag("reached-capital")),
                },
                rewards);

            var unlocks = new FeatureUnlocks(facts, new[]
            {
                new Feature("compass", new Flag("compass-found")),
                new Feature("map", requires: new FeatureId[] { "compass" }),
                new Feature(
                    "teleport",
                    new Flag("first-shrine"),
                    new FeatureId[] { "compass" },
                    new[]
                    {
                        new Restriction(
                            Condition.All(new Flag("sealed-in"), Condition.Not(new Flag("seal-broken"))),
                            "help.sealed"),
                    }),
            });

            facts.Begin();
            using (unlocks.Restrict("help.boss", "teleport"))
            {
                facts.ReportAll(new object[] { new FoeDefeated("wraith", "shadow", false), new FoeDefeated("wraith", "shadow", true) });
            }

            facts.Set("joined-order");
            quests.Track("candles-for-the-abbot");
            milestones.ClaimAll();
        }

        private static IEnumerable<string> Keys(FoeDefeated foe)
        {
            yield return "defeated|*";
            yield return "defeated|species:" + foe.Species;
            yield return "defeated|element:" + foe.Element;
        }
    }
}
