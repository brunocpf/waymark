using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Reactive;
using BrunoCPF.Waymark.Unlocks;
using NUnit.Framework;
using R3;

namespace BrunoCPF.Waymark.Tests;

public sealed class ReactiveTests
{
    [Test]
    public void A_feature_gives_its_state_now_then_each_new_one_until_disposed()
    {
        var facts = new GameFacts();
        var unlocks = new FeatureUnlocks(facts, [new Feature("map", new Flag("found")), new Feature("other", new Flag("x"))]);
        var heard = new List<Access>();
        var subscription = unlocks.Observe("map").Subscribe(state => heard.Add(state.Access));

        _ = facts.Begin();
        _ = facts.Set("x");
        _ = facts.Set("found");
        var limit = unlocks.Restrict("boss", "map");
        subscription.Dispose();
        limit.Dispose();

        Assert.That(heard, Is.EqualTo(new[] { Access.Locked, Access.Unlocked, Access.Disabled }));
    }

    [Test]
    public void A_quest_gives_its_progress()
    {
        var facts = new GameFacts(tallies: new TallyRules().Count<string>(what => [what]));
        var journal = new QuestJournal(facts, new QuestCatalog(
        [
            new Quest("hunt", [new QuestStep("a", Goal.Count("slime", 2))]),
            new Quest("other", [new QuestStep("a", Goal.Count("slime", 9))]),
        ]));
        var heard = new List<string>();
        using var subscription = journal.Observe("hunt")
            .Subscribe(view => heard.Add($"{view.Status} {(view.Goals.Count > 0 ? view.Goals[0].Value : 0)}"));
        _ = facts.Begin();
        _ = journal.Accept("other");
        _ = journal.Accept("hunt");
        _ = facts.Report("slime");
        _ = facts.Report("slime");

        Assert.That(heard, Is.EqualTo(new[] { "Unknown 0", "Active 0", "Active 1", "Completed 0" }));
    }

    [Test]
    public void Flags_milestones_and_changes_flow_too()
    {
        var facts = new GameFacts();
        var board = new MilestoneBoard(facts, [new Milestone("m", Measure.Met(new Flag("x")), [new MilestoneTier(1)])]);
        var flags = new List<bool>();
        var reached = new List<int>();
        var changes = new List<Change>();
        _ = facts.Begin();
        using var all = Disposable.Combine(
            facts.Observe("x").Subscribe(flags.Add),
            board.Observe("m").Subscribe(view => reached.Add(view.Reached)),
            facts.Changes().Subscribe(changes.Add));
        _ = facts.Set("y");
        _ = facts.Set("x");

        Assert.That(flags, Is.EqualTo(new[] { false, true }));
        Assert.That(reached, Is.EqualTo(new[] { 0, 1 }));
        Assert.That(changes, Has.Count.EqualTo(3));
    }

    [Test]
    public void Subscribing_inside_a_notification_gives_a_state_once()
    {
        var facts = new GameFacts();
        var unlocks = new FeatureUnlocks(facts, [new Feature("a", new Flag("x")), new Feature("b", new Flag("x"))]);
        _ = facts.Begin();
        var heard = new List<bool>();
        IDisposable? subscription = null;
        unlocks.Changed += (_, _) => subscription ??= unlocks.Observe("b").Subscribe(state => heard.Add(state.IsUsable));
        _ = facts.Set("x");
        subscription!.Dispose();

        Assert.That(heard, Is.EqualTo(new[] { true }));
    }

    [Test]
    public void An_unknown_id_is_refused_at_once()
    {
        var facts = new GameFacts();

        Assert.That(() => new FeatureUnlocks(facts, []).Observe("typo"), Throws.ArgumentException);
        Assert.That(() => new QuestJournal(facts, new QuestCatalog([])).Observe("typo"), Throws.ArgumentException);
        Assert.That(() => new MilestoneBoard(facts, []).Observe("typo"), Throws.ArgumentException);
        Assert.That(() => facts.Observe(default(Flag)), Throws.ArgumentException);
    }
}
