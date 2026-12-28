using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Quests;
using NUnit.Framework;

namespace BrunoCPF.Waymark.Tests;

public sealed class QuestJournalTests
{
    private sealed record Defeated(string Kind);

    private sealed record Talked(string To);

    private sealed record Delivered(string Item, int Count);

    private sealed class World
    {
        public Dictionary<string, int> Items { get; } = [];

        public int Level = 1;

        public bool Broken;

        public int Held(string item) => Items.GetValueOrDefault(item);
    }

    private sealed class Rewards : IRewards
    {
        public List<object> Given { get; } = [];

        public Action<object>? OnGive;

        public object? Give(object reward)
        {
            Given.Add(reward);
            OnGive?.Invoke(reward);
            return "got " + reward;
        }
    }

    /// <summary>A goal with a side effect on the game, written with public API only.</summary>
    private sealed class Deliver(string item, int count, string to) : Goal
    {
        public override long Target => count;

        protected override long OnEvent(long saved, object happened, GoalContext context)
        {
            var world = context.Facts.World<World>();
            if (saved > 0 || happened is not Talked at || at.To != to || world.Held(item) < count)
            {
                return saved;
            }

            world.Items[item] -= count;
            context.Note(new Delivered(item, count));
            return 1;
        }

        protected override GoalReading Read(long saved, GameFacts facts)
        {
            var held = facts.World<World>().Held(item);
            return saved > 0 ? new(count, true) : new(Math.Min(held, count), false, held >= count);
        }
    }

    private sealed class BrokenGoal : Goal
    {
        public override long Target => 1;

        protected override long OnEvent(long saved, object happened, GoalContext context) => throw new FormatException();

        protected override GoalReading Read(long saved, GameFacts facts) => new(0, false);
    }

    private sealed class Setup
    {
        public Setup(
            IEnumerable<Quest> quests,
            string[]? start = null,
            IQuestPolicy[]? policies = null,
            World? world = null,
            (FactsState Facts, QuestsState Quests)? saved = null,
            TallyRules? rules = null)
        {
            World = world ?? new World();
            Facts = new GameFacts(
                World,
                (rules ?? new TallyRules()).Count<Defeated>(foe => ["defeated", "defeated/" + foe.Kind]),
                saved?.Facts);
            Journal = new QuestJournal(
                Facts,
                new QuestCatalog(quests),
                Rewards,
                policies,
                start?.Select(id => new QuestId(id)),
                saved?.Quests);
            Facts.Settled += Heard.AddRange;
            Initial = Facts.Begin();
            Heard.Clear();
        }

        public World World { get; }

        public GameFacts Facts { get; }

        public QuestJournal Journal { get; }

        public Rewards Rewards { get; } = new();

        public List<Change> Heard { get; } = [];

        public IReadOnlyList<Change> Initial { get; }

        public QuestStatus Status(string id) => Journal[id].Status;

        public (FactsState, QuestsState) Save() => (Facts.Capture(), Journal.Capture());
    }

    private static Condition On(string flag) => new Flag(flag);

    private static Quest Simple(string id, string flag, string category = "", params NextQuest[] next) =>
        new(id, [new QuestStep("a", Goal.Met(On(flag)))], category, reward: id + " reward", next: next);

    private static string[] Names(IEnumerable<Change> changes) => [.. changes.Select(change => change.GetType().Name)];

    [Test]
    public void A_count_starts_with_its_step_and_keeps_its_value()
    {
        var game = new Setup(
            [new Quest("hunt", [new QuestStep("a", Goal.Met(On("go"))), new QuestStep("b", Goal.Count("defeated/slime", 2))])],
            ["hunt"]);
        _ = game.Facts.Report(new Defeated("slime"));
        _ = game.Facts.Set("go");
        Assert.That(game.Journal["hunt"].Goals[0].Value, Is.Zero, "earlier defeats don't count");

        _ = game.Facts.Report(new Defeated("bat"));
        _ = game.Facts.Report(new Defeated("slime"));
        Assert.That(game.Journal["hunt"].Goals[0], Is.EqualTo(new GoalReading(1, false)));

        _ = game.Facts.Report(new Defeated("slime"));
        Assert.That(game.Status("hunt"), Is.EqualTo(QuestStatus.Completed));
        Assert.That(game.Journal["hunt"].TimesCompleted, Is.EqualTo(1));
    }

    [Test]
    public void A_live_goal_drops_until_its_step_completes()
    {
        var game = new Setup(
            [new Quest("gather", [new QuestStep(
                "a",
                Goal.Reach(Measure.Of<World>(world => world.Held("herb")), 3),
                Goal.Once<Talked>(talk => talk.To == "elder"))])],
            ["gather"]);
        game.World.Items["herb"] = 3;
        _ = game.Facts.Refresh();
        Assert.That(game.Journal["gather"].Goals[0].Met);

        game.World.Items["herb"] = 1;
        _ = game.Facts.Report(new Talked("elder"));
        Assert.That(game.Journal["gather"].Goals.Select(goal => goal.Met), Is.EqualTo(new[] { false, true }));

        game.World.Items["herb"] = 9;
        _ = game.Facts.Refresh();
        Assert.That(game.Status("gather"), Is.EqualTo(QuestStatus.Completed));
    }

    [Test]
    public void A_goal_of_the_games_own_takes_items_and_says_so()
    {
        var game = new Setup([new Quest("candles", [new QuestStep("a", new Deliver("candle", 2, "abbot"))])], ["candles"]);
        _ = game.Facts.Report(new Talked("abbot"));
        Assert.That(game.Status("candles"), Is.EqualTo(QuestStatus.Active));

        game.World.Items["candle"] = 5;
        _ = game.Facts.Refresh();
        Assert.That(game.Journal["candles"].Goals[0], Is.EqualTo(new GoalReading(2, false, ready: true)));

        var changes = game.Facts.Report(new Talked("abbot"));
        Assert.That(game.World.Items["candle"], Is.EqualTo(3));
        Assert.That(changes.OfType<GoalNote>().Single().Detail, Is.EqualTo(new Delivered("candle", 2)));
        Assert.That(game.Status("candles"), Is.EqualTo(QuestStatus.Completed));
    }

    [Test]
    public void Completing_gives_the_reward_then_starts_the_branch_that_holds()
    {
        var game = new Setup(
            [
                Simple("one", "done", "main", new NextQuest("order", On("joined")), new NextQuest("alone")),
                Simple("order", "x", "main"),
                Simple("alone", "y", "main"),
            ],
            ["one"]);
        _ = game.Facts.Set("joined");
        Assert.That(game.Journal.Track("one"));

        var changes = game.Facts.Set("done");

        Assert.That(Names(changes), Is.EqualTo(new[]
        {
            nameof(FlagSetChange), nameof(GoalProgressed), nameof(StepCompleted), nameof(QuestCompleted),
            nameof(QuestAccepted), nameof(TrackedQuestChanged),
        }));
        var completed = changes.OfType<QuestCompleted>().Single();
        Assert.That(completed.Receipt, Is.EqualTo("got one reward"));
        Assert.That(completed.Next, Is.EqualTo(new QuestId("order")));
        Assert.That(game.Status("order"), Is.EqualTo(QuestStatus.Active));
        Assert.That(game.Status("alone"), Is.EqualTo(QuestStatus.Unknown));
        Assert.That(game.Journal.Tracked, Is.EqualTo(new QuestId("order")));
    }

    [Test]
    public void Quests_already_met_complete_one_after_another()
    {
        var game = new Setup([Simple("a", "x", "", new NextQuest("b")), Simple("b", "x", "", new NextQuest("c")), Simple("c", "x")], ["a"]);
        _ = game.Facts.Set("x");

        Assert.That(game.Rewards.Given, Is.EqualTo(new[] { "a reward", "b reward", "c reward" }));
    }

    [Test]
    public void Quests_that_restart_each_other_forever_are_refused()
    {
        var game = new Setup([new Quest(
            "loop",
            [new QuestStep("a", Goal.Met(On("x")))],
            next: [new NextQuest("loop")],
            repeatable: true)], ["loop"]);

        Assert.That(() => game.Facts.Set("x"), Throws.InvalidOperationException.With.Message.Contains("never settle"));
    }

    [Test]
    public void Completions_are_events_and_totals()
    {
        var game = new Setup(
            [
                new Quest("errands", [new QuestStep("a", Goal.Count(QuestJournal.CompletedTally("side"), 2))]),
                new Quest("witness", [new QuestStep("a", Goal.Once<QuestCompleted>(done => done.Quest.Id == "s2"))]),
                Simple("s1", "one", "side"),
                Simple("s2", "two", "side"),
                Simple("m", "one", "main"),
            ],
            ["errands", "witness", "s1", "s2", "m"],
            rules: new TallyRules().Count<QuestCompleted>(done => ["mine/" + done.Quest.Category]));

        _ = game.Facts.Set("one");
        Assert.That(game.Journal["errands"].Goals[0].Value, Is.EqualTo(1));
        Assert.That(game.Status("witness"), Is.EqualTo(QuestStatus.Active));
        _ = game.Facts.Set("two");

        Assert.That(game.Status("errands"), Is.EqualTo(QuestStatus.Completed));
        Assert.That(game.Status("witness"), Is.EqualTo(QuestStatus.Completed));
        Assert.That(game.Facts.Total("mine/side"), Is.EqualTo(2));
        Assert.That(game.Facts.Total(QuestJournal.CompletedTally()), Is.EqualTo(5));
    }

    [Test]
    public void Some_of_a_steps_goals_can_be_enough()
    {
        var game = new Setup(
            [new Quest("any", [new QuestStep("a", [Goal.Met(On("x")), Goal.Met(On("y")), Goal.Met(On("z"))], needed: 2)])],
            ["any"]);
        _ = game.Facts.Set("z");
        Assert.That(game.Status("any"), Is.EqualTo(QuestStatus.Active));
        _ = game.Facts.Set("x");
        Assert.That(game.Status("any"), Is.EqualTo(QuestStatus.Completed));
    }

    [Test]
    public void An_offer_waits_for_its_conditions_and_can_be_left()
    {
        var game = new Setup(
            [Simple("first", "x"), new Quest("side", [new QuestStep("a", Goal.Met(On("y")))], offeredWhen: QuestJournal.Completed("first"))],
            ["first"]);
        Assert.That(game.Journal.Offer("side"), Is.False);
        Assert.That(game.Journal.Accept("side"), Is.False);

        _ = game.Facts.Set("x");
        Assert.That(game.Journal.Offer("side"));
        Assert.That(game.Journal.Offer("side"), Is.False, "once is enough");
        Assert.That(game.Journal["side"].Goals, Has.Count.EqualTo(1));
        Assert.That(game.Journal.Accept("side"));
        Assert.That(game.Journal.Accept("side"), Is.False);
        Assert.That(game.Status("side"), Is.EqualTo(QuestStatus.Active));
    }

    [Test]
    public void A_closing_condition_ends_an_open_quest_unrewarded()
    {
        Quest Closable(string id) => new(
            id, [new QuestStep("a", Goal.Met(On("y")))], reward: "r", closedWhen: On("shut"), repeatable: true);
        var game = new Setup([Closable("active"), Closable("offered"), Closable("later")], ["active"]);
        _ = game.Journal.Offer("offered");
        _ = game.Journal.Track("active");

        var changes = game.Facts.Set("shut");

        Assert.That(
            changes.OfType<QuestEnded>().Select(ended => (ended.Quest.Id.Value, ended.Status)),
            Is.EqualTo(new[] { ("active", QuestStatus.Closed), ("offered", QuestStatus.Closed) }));
        Assert.That(game.Journal.Tracked, Is.Null);
        Assert.That(game.Rewards.Given, Is.Empty);
        Assert.That(game.Journal.CanOffer("later"), Is.False);
        Assert.That(game.Journal.CanOffer("active"), Is.False, "closed for good");
    }

    [Test]
    public void A_claimed_reward_waits_but_the_quest_counts_as_completed()
    {
        var game = new Setup([new Quest(
            "daily",
            [new QuestStep("a", Goal.Count("defeated"))],
            reward: "coins",
            rewardTiming: RewardTiming.OnClaim,
            repeatable: true)], ["daily"]);
        _ = game.Facts.Report(new Defeated("slime"));

        Assert.That(game.Status("daily"), Is.EqualTo(QuestStatus.ReadyToClaim));
        Assert.That(game.Rewards.Given, Is.Empty);
        Assert.That(QuestJournal.Completed("daily").IsMet(game.Facts));
        Assert.That(game.Journal.CanOffer("daily"), Is.False, "claim it first");

        Assert.That(game.Journal.Claim("daily"));
        Assert.That(game.Journal.Claim("daily"), Is.False);
        Assert.That(game.Rewards.Given, Is.EqualTo(new[] { "coins" }));
        Assert.That(game.Heard.OfType<QuestClaimed>().Single().Receipt, Is.EqualTo("got coins"));

        Assert.That(game.Journal.Accept("daily"));
        Assert.That(game.Journal["daily"].Goals[0].Value, Is.Zero);
        Assert.That(game.Journal["daily"].TimesCompleted, Is.EqualTo(1));
    }

    [Test]
    public void A_quest_can_fail_or_be_dropped()
    {
        Quest Hunt(string id, bool repeatable) => new(
            id, [new QuestStep("a", Goal.Count("defeated", 5))], repeatable: repeatable);
        var game = new Setup([Hunt("once", false), Hunt("again", true)], ["once", "again"]);
        _ = game.Facts.Report(new Defeated("slime"));

        Assert.That(game.Journal.Fail("once") && game.Journal.Fail("again"));
        Assert.That(game.Journal.Fail("once"), Is.False);
        Assert.That(game.Journal.CanAccept("once"), Is.False);
        Assert.That(game.Journal.Accept("again"));

        _ = game.Facts.Report(new Defeated("slime"));
        Assert.That(game.Journal.Abandon("again"));
        Assert.That(game.Status("again"), Is.EqualTo(QuestStatus.Offered));
        Assert.That(game.Journal["again"].Goals[0].Value, Is.Zero);
    }

    [Test]
    public void A_policy_limits_what_the_player_accepts_but_not_the_story()
    {
        var game = new Setup(
            [Simple("m1", "x", "main", new NextQuest("m2")), Simple("m2", "y", "main"), Simple("m3", "z", "main")],
            ["m1"],
            [QuestRules.MaxActive("main", 1)]);
        Assert.That(game.Journal.CanOffer("m3"));
        Assert.That(game.Journal.Accept("m3"), Is.False);

        _ = game.Facts.Set("x");
        Assert.That(game.Status("m2"), Is.EqualTo(QuestStatus.Active));
    }

    [Test]
    public void What_a_handler_asks_for_waits_its_turn_and_is_checked_again()
    {
        var game = new Setup(
            [Simple("a", "x"), Simple("b", "y", "c"), Simple("c", "z", "c")],
            ["a"],
            [QuestRules.MaxActive("c", 1)]);
        game.Facts.Settled += changes =>
        {
            if (changes.OfType<QuestCompleted>().Any())
            {
                Assert.That(game.Journal.Accept("b"));
                Assert.That(game.Journal.Accept("c"), "it's allowed at this moment");
                Assert.That(game.Status("b"), Is.EqualTo(QuestStatus.Unknown), "neither has happened yet");
            }
        };

        _ = game.Facts.Set("x");

        Assert.That(game.Status("b"), Is.EqualTo(QuestStatus.Active));
        Assert.That(game.Status("c"), Is.EqualTo(QuestStatus.Unknown), "b took the only place");
    }

    [Test]
    public void A_reward_that_throws_is_not_given_twice_and_stops_nothing()
    {
        var game = new Setup([Simple("a", "x", "", new NextQuest("b")), Simple("b", "y")], ["a"]);
        game.Rewards.OnGive = _ => throw new FormatException("inventory full");

        Assert.That(() => game.Facts.Set("x"), Throws.TypeOf<FormatException>());
        Assert.That(game.Status("a"), Is.EqualTo(QuestStatus.Completed));
        Assert.That(game.Status("b"), Is.EqualTo(QuestStatus.Active));
        Assert.That(game.Heard.OfType<QuestCompleted>().Count(), Is.EqualTo(1), "the UI still hears of it");
        Assert.That(() => game.Facts.Refresh(), Throws.Nothing);
        Assert.That(game.Rewards.Given, Has.Count.EqualTo(1));
    }

    [Test]
    public void A_goal_that_throws_keeps_no_other_from_hearing_the_event()
    {
        var game = new Setup(
            [
                new Quest("broken", [new QuestStep("a", new BrokenGoal())]),
                new Quest("fine", [new QuestStep("a", Goal.Count("defeated", 5))]),
            ],
            ["broken", "fine"]);

        Assert.That(() => game.Facts.ReportAll([new Defeated("a"), new Defeated("b")]), Throws.TypeOf<FormatException>());
        Assert.That(game.Journal["fine"].Goals[0].Value, Is.EqualTo(2));
    }

    [Test]
    public void A_reading_that_throws_loses_no_event_and_the_next_call_catches_up()
    {
        var game = new Setup(
            [
                new Quest("live", [new QuestStep("a", Goal.Reach(
                    Measure.Of<World>(world => world.Broken ? throw new FormatException() : world.Level), 5))]),
                new Quest("count", [new QuestStep("a", Goal.Count("defeated", 2))]),
            ],
            ["live", "count"]);

        game.World.Broken = true;
        Assert.That(() => game.Facts.ReportAll([new Defeated("a"), new Defeated("b")]), Throws.TypeOf<FormatException>());
        game.World.Broken = false;
        _ = game.Facts.Refresh();

        Assert.That(game.Status("count"), Is.EqualTo(QuestStatus.Completed));
        Assert.That(game.Facts.Total("defeated"), Is.EqualTo(2));
    }

    [Test]
    public void Changed_gives_each_quest_once_as_it_ended_up()
    {
        var game = new Setup([Simple("a", "x", "", new NextQuest("b")), Simple("b", "y")], ["a"]);
        var heard = new List<QuestView>();
        game.Journal.Changed += heard.Add;

        _ = game.Facts.Set("x");
        Assert.That(
            heard.Select(view => (view.Quest.Id.Value, view.Status)),
            Is.EqualTo(new[] { ("a", QuestStatus.Completed), ("b", QuestStatus.Active) }));

        heard.Clear();
        _ = game.Facts.Set("unrelated");
        Assert.That(heard, Is.Empty);
        game.Journal.MarkSeen("b");
        game.Journal.MarkSeen("b");
        Assert.That(heard.Single().IsNew, Is.False);
    }

    [Test]
    public void A_save_brings_everything_back_and_says_nothing_new()
    {
        Quest[] quests =
        [
            new("hunt", [new QuestStep("a", Goal.Met(On("go"))), new QuestStep("b", Goal.Count("defeated", 5), new Deliver("candle", 1, "m"))]),
            Simple("done", "go"),
            Simple("offered", "z"),
            Simple("other", "z"),
        ];
        var game = new Setup(quests, ["hunt", "done"]);
        _ = game.Facts.Set("go");
        _ = game.Facts.Report(new Defeated("x"));
        _ = game.Journal.Offer("offered");
        _ = game.Journal.Track("hunt");
        game.Journal.MarkSeen("hunt");

        var loaded = new Setup(quests, ["other"], world: game.World, saved: game.Save());

        Assert.That(loaded.Journal.LoadProblems, Is.Empty);
        Assert.That(loaded.Journal["hunt"].Step!.Id, Is.EqualTo("b"));
        Assert.That(loaded.Journal["hunt"].Goals[0].Value, Is.EqualTo(1));
        Assert.That(loaded.Journal["hunt"].IsNew, Is.False);
        Assert.That(loaded.Journal.Tracked, Is.EqualTo(new QuestId("hunt")));
        Assert.That(loaded.Journal.All.Select(view => view.Quest.Id.Value), Is.EqualTo(game.Journal.All.Select(view => view.Quest.Id.Value)));
        Assert.That(loaded.Status("other"), Is.EqualTo(QuestStatus.Unknown), "start quests are for new games");
        Assert.That(loaded.Rewards.Given, Is.Empty);
        Assert.That(loaded.Initial.All(change => change is GoalProgressed { IsInitial: true }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(loaded.Journal.Capture(), Fields),
            Is.EqualTo(System.Text.Json.JsonSerializer.Serialize(game.Journal.Capture(), Fields)));
    }

    private static readonly System.Text.Json.JsonSerializerOptions Fields = new() { IncludeFields = true };

    [Test]
    public void A_save_survives_content_that_changed()
    {
        var kill = Goal.Count("defeated", 5);
        var game = new Setup(
            [
                new Quest("moved", [new QuestStep("a", kill), new QuestStep("b", kill)]),
                new Quest("grown", [new QuestStep("a", kill)]),
                new Quest("lost-step", [new QuestStep("old", kill)]),
                new Quest("cut", [new QuestStep("a", kill)]),
            ],
            ["moved", "grown", "lost-step", "cut"]);
        _ = game.Facts.ReportAll([new Defeated("x"), new Defeated("x")]);
        var saved = game.Save();
        var before = System.Text.Json.JsonSerializer.Serialize(saved.Item2, Fields);

        var loaded = new Setup(
            [
                new Quest("moved", [new QuestStep("new", kill), new QuestStep("b", kill), new QuestStep("a", kill)]),
                new Quest("grown", [new QuestStep("a", kill, Goal.Met(On("x")))]),
                new Quest("lost-step", [new QuestStep("fresh", kill)]),
            ],
            saved: saved);

        Assert.That(loaded.Journal["moved"].Step!.Id, Is.EqualTo("a"));
        Assert.That(loaded.Journal["moved"].Goals[0].Value, Is.EqualTo(2));
        Assert.That(loaded.Journal["grown"].Goals.Select(goal => goal.Value), Is.EqualTo(new[] { 2L, 0L }));
        Assert.That(loaded.Journal["lost-step"].Goals[0].Value, Is.Zero);
        Assert.That(
            loaded.Journal.LoadProblems.Select(problem => problem.Owner),
            Is.EqualTo(new[] { "grown", "lost-step", "cut" }));
        Assert.That(loaded.Journal.Capture().quests.Single(quest => quest.id == "cut").goals, Is.EqualTo(new[] { 2L }));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(saved.Item2, Fields), Is.EqualTo(before), "loading doesn't touch the save");
    }

    [Test]
    public void A_damaged_save_is_refused()
    {
        static QuestsState Of(params QuestState[] quests) => new() { quests = [.. quests] };
        Quest[] quests = [Simple("a", "x")];

        foreach (var state in new[]
        {
            new QuestsState { version = 99 },
            Of(new QuestState { id = "a", status = "Nonsense" }),
            Of(new QuestState { id = "a", status = "42" }),
            Of(new QuestState { id = "a", status = "Active", step = "a" }, new QuestState { id = "a", status = "Active", step = "a" }),
        })
        {
            Assert.That(() => new Setup(quests, saved: (new FactsState(), state)), Throws.ArgumentException);
        }
    }

    [Test]
    public void The_catalog_lists_what_leads_nowhere()
    {
        var problems = QuestCatalog.Check(
        [
            Simple("twice", "x"),
            Simple("twice", "x"),
            Simple("astray", "x", "", new NextQuest("missing-next")),
            new Quest("waits", [new QuestStep("a", Goal.Met(Condition.Any(On("x"), Condition.Not(QuestJournal.Completed("missing-goal")))))]),
            new Quest("offer", [new QuestStep("a", Goal.Met(On("x")))], offeredWhen: Condition.AtLeast(Measure.Met(QuestJournal.Completed("missing-offer")), 1)),
        ]);

        Assert.That(problems.Select(problem => problem.Owner), Is.EqualTo(new[] { "twice", "astray", "waits", "offer" }));
    }

    [Test]
    public void A_storyline_starts_somewhere_reaches_everything_and_never_loops()
    {
        static string[] Check(string first, params Quest[] quests) =>
            [.. QuestCatalog.Check(quests, QuestRules.Storyline("main", first)).Select(problem => problem.Owner)];
        var side = Simple("side", "x", "side");

        Assert.That(Check("a", Simple("a", "x", "main", new NextQuest("b"), new NextQuest("c")), Simple("b", "x", "main", new NextQuest("c")), Simple("c", "x", "main"), side), Is.Empty);
        Assert.That(Check("a", Simple("a", "x", "main", new NextQuest("b")), Simple("b", "x", "main", new NextQuest("a"))), Is.EqualTo(new[] { "b" }));
        Assert.That(Check("a", Simple("a", "x", "main"), Simple("lonely", "x", "main")), Is.EqualTo(new[] { "lonely" }));
        Assert.That(Check("a", Simple("a", "x", "main", new NextQuest("side")), side), Is.EqualTo(new[] { "a" }));
        Assert.That(Check("side", side), Is.EqualTo(new[] { "side" }));
    }

    [Test]
    public void Mistakes_are_refused()
    {
        var game = new Setup([Simple("a", "x")]);
        var facts = new GameFacts();

        Assert.That(() => game.Journal["b"], Throws.ArgumentException);
        Assert.That(() => game.Journal.Accept("b"), Throws.ArgumentException);
        Assert.That(game.Journal.Track("a"), Is.False, "it isn't active");
        Assert.That(() => new QuestJournal(facts, new QuestCatalog([Simple("a", "x")])), Throws.ArgumentException, "nobody gives rewards");
        Assert.That(() => new QuestJournal(facts, new QuestCatalog([]), start: ["b"]), Throws.ArgumentException);
        Assert.That(() => new QuestJournal(facts, new QuestCatalog([])).Accept("b"), Throws.ArgumentException);
        Assert.That(() => new QuestJournal(facts, new QuestCatalog([])), Throws.InvalidOperationException, "one journal");
        Assert.That(() => new Quest("q", []), Throws.ArgumentException);
        Assert.That(() => new Quest("q", [new QuestStep("a", Goal.Count("x")), new QuestStep("a", Goal.Count("x"))]), Throws.ArgumentException);
        Assert.That(() => new QuestStep("a"), Throws.ArgumentException);
        Assert.That(() => new QuestStep("a", [Goal.Count("x")], needed: 2), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => Goal.Count("x", 0), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => Goal.Reach(Measure.Met(On("x")), 2), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => QuestJournal.Completed("a").IsMet(new GameFacts()), Throws.InvalidOperationException);
    }

    [Test]
    public void Acting_needs_Begin()
    {
        var journal = new QuestJournal(new GameFacts(), new QuestCatalog([new Quest("a", [new QuestStep("a", Goal.Count("x"))])]));

        Assert.That(() => journal.Accept("a"), Throws.InvalidOperationException);
        Assert.That(() => journal.Track(null), Throws.InvalidOperationException);
    }
}
