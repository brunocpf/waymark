using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using NUnit.Framework;

namespace BrunoCPF.Waymark.Tests;

public sealed class MilestoneBoardTests
{
    private sealed class World
    {
        public long Level;

        public bool Broken;
    }

    private sealed class Rewards : IRewards
    {
        public List<object> Given { get; } = [];

        public Action? OnGive;

        public object? Give(object reward)
        {
            Given.Add(reward);
            OnGive?.Invoke();
            return "got " + reward;
        }
    }

    private static readonly Measure Level =
        Measure.Of<World>(world => world.Broken ? throw new FormatException() : world.Level);

    private readonly World _world = new();

    private readonly Rewards _rewards = new();

    [SetUp]
    public void Reset()
    {
        _world.Level = 0;
        _world.Broken = false;
        _rewards.Given.Clear();
        _rewards.OnGive = null;
    }

    private (GameFacts Facts, MilestoneBoard Board) Begun(params Milestone[] milestones) => Begun(null, milestones);

    private (GameFacts Facts, MilestoneBoard Board) Begun(MilestonesState? saved, params Milestone[] milestones)
    {
        var facts = new GameFacts(_world);
        var board = new MilestoneBoard(facts, milestones, _rewards, saved);
        _ = facts.Begin();
        return (facts, board);
    }

    private static MilestoneTier[] Tiers(params long[] targets) =>
        [.. targets.Select(target => new MilestoneTier(target, "r" + target))];

    [Test]
    public void Tiers_are_reached_and_claimed_in_order_and_stay_reached()
    {
        var (facts, board) = Begun(new Milestone("level", Level, Tiers(5, 10, 20)));
        _world.Level = 12;
        Assert.That(facts.Refresh().OfType<MilestoneReached>().Select(change => change.Tier), Is.EqualTo(new[] { 0, 1 }));

        _world.Level = 1;
        _ = facts.Refresh();
        Assert.That(board["level"].Reached, Is.EqualTo(2));
        Assert.That(board["level"].Value, Is.EqualTo(1));

        Assert.That(board.Claim("level") && board.Claim("level"));
        Assert.That(board.Claim("level"), Is.False);
        Assert.That(_rewards.Given, Is.EqualTo(new[] { "r5", "r10" }));
    }

    [Test]
    public void A_hidden_one_counts_and_speaks_only_once_revealed()
    {
        var (facts, board) = Begun(new Milestone("secret", Level, Tiers(5), MilestoneVisibility.Hidden, new Flag("found")));
        _world.Level = 5;
        Assert.That(facts.Refresh(), Is.Empty);
        Assert.That(board["secret"].Reached, Is.EqualTo(1));
        Assert.That(board["secret"].Claimable, Is.Zero);
        Assert.That(board.Claim("secret"), Is.False);

        var changes = facts.Set("found");
        Assert.That(changes.Skip(1).Select(change => change.GetType()), Is.EqualTo(new[] { typeof(MilestoneRevealed), typeof(MilestoneReached) }));
        Assert.That(board.ClaimAll(), Is.EqualTo(1));
        Assert.That(board.ClaimAll(), Is.Zero);
    }

    [Test]
    public void Rewards_on_completion_need_no_claim_and_can_reach_another_tier()
    {
        _rewards.OnGive = () => _world.Level = 10;
        var (facts, board) = Begun(new Milestone("auto", Level, Tiers(5, 10), rewardTiming: RewardTiming.OnCompletion));
        _world.Level = 5;
        var changes = facts.Refresh();

        Assert.That(_rewards.Given, Is.EqualTo(new[] { "r5", "r10" }));
        Assert.That(changes.OfType<MilestoneClaimed>().Last().Receipt, Is.EqualTo("got r10"));
        Assert.That(board["auto"].Claimed, Is.EqualTo(2));
    }

    [Test]
    public void They_follow_completed_quests()
    {
        var facts = new GameFacts();
        var board = new MilestoneBoard(facts, [new Milestone("helper", Measure.Total(QuestJournal.CompletedTally("side")), [new MilestoneTier(1)])]);
        _ = new QuestJournal(facts, new QuestCatalog([new Quest("q", [new QuestStep("a", Goal.Met(new Flag("x")))], "side")]), start: ["q"]);
        _ = facts.Begin();
        _ = facts.Set("x");

        Assert.That(board["helper"].Reached, Is.EqualTo(1), "even when the board was created first");
    }

    [Test]
    public void A_save_comes_back_and_survives_changed_content()
    {
        var (facts, board) = Begun(
            new Milestone("level", Level, Tiers(5, 10)),
            new Milestone("secret", Level, Tiers(99), MilestoneVisibility.Hidden, new Flag("found")),
            new Milestone("cut", Level, Tiers(5)));
        _world.Level = 10;
        _ = facts.Set("found");
        _ = board.Claim("level");

        var (_, loaded) = Begun(
            board.Capture(),
            new Milestone("level", Level, Tiers(5)),
            new Milestone("secret", Level, Tiers(99), MilestoneVisibility.Hidden, new Flag("found")));

        Assert.That(loaded["level"].Reached, Is.EqualTo(1));
        Assert.That(loaded["level"].Claimable, Is.Zero);
        Assert.That(loaded["secret"].IsRevealed, "without its flag: it was revealed for good");
        Assert.That(loaded.LoadProblems.Select(problem => problem.Owner), Is.EqualTo(new[] { "level", "cut" }));
        Assert.That(loaded.Capture().milestones.Single(state => state.id == "cut").reached, Is.EqualTo(1));
        Assert.That(
            () => Begun(new MilestonesState { milestones = [new MilestoneState { id = "level", claimed = 1 }] }, new Milestone("level", Level, Tiers(5))),
            Throws.ArgumentException);
    }

    [Test]
    public void Failures_lose_nothing()
    {
        var (facts, board) = Begun(new Milestone("plain", Measure.Met(new Flag("x")), Tiers(1)), new Milestone("level", Level, Tiers(5)));
        _world.Broken = true;
        Assert.That(() => facts.Set("x"), Throws.TypeOf<FormatException>());
        Assert.That(board["plain"].Reached, Is.Zero);
        _world.Broken = false;
        Assert.That(facts.Refresh().OfType<MilestoneReached>().Count(), Is.EqualTo(1));

        _rewards.OnGive = () => throw new FormatException();
        Assert.That(() => board.Claim("plain"), Throws.TypeOf<FormatException>());
        Assert.That(board["plain"].Claimed, Is.EqualTo(1), "given once, even when that fails");
    }

    [Test]
    public void Changed_covers_all_at_Begin_then_what_changes()
    {
        var facts = new GameFacts(_world);
        var board = new MilestoneBoard(facts, [new Milestone("a", Level, Tiers(5)), new Milestone("b", Measure.Total("t"), Tiers(5))], _rewards);
        var heard = new List<string>();
        board.Changed += view => heard.Add(view.Milestone.Id);
        _ = facts.Begin();
        Assert.That(heard, Is.EqualTo(new[] { "a", "b" }));

        heard.Clear();
        _world.Level = 2;
        _ = facts.Refresh();
        Assert.That(heard, Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void Mistakes_are_refused()
    {
        Assert.That(() => new Milestone("a", Level, []), Throws.ArgumentException);
        Assert.That(() => new Milestone("a", Level, Tiers(5, 5)), Throws.ArgumentException);
        Assert.That(() => new Milestone("a", Level, Tiers(5), MilestoneVisibility.Hidden), Throws.ArgumentException);
        Assert.That(() => new Milestone("a", Level, Tiers(5), MilestoneVisibility.Open, new Flag("x")), Throws.ArgumentException);
        Assert.That(() => new Milestone("a", Measure.Met(new Flag("x")), Tiers(2)), Throws.ArgumentException);
        Assert.That(() => new MilestoneBoard(new GameFacts(), [new Milestone("a", Level, Tiers(5))]), Throws.ArgumentException, "nobody gives rewards");
        Assert.That(() => Begun(new Milestone("a", Level, Tiers(5)), new Milestone("a", Level, Tiers(5))), Throws.ArgumentException);
        Assert.That(() => Begun().Board["x"], Throws.ArgumentException);
    }
}
