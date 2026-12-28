using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Unlocks;
using NUnit.Framework;

namespace BrunoCPF.Waymark.Tests;

public sealed class FeatureUnlocksTests
{
    private sealed class World
    {
        public int Friendship;
        public bool Broken;
    }

    private static Condition On(string flag) => new Flag(flag);

    private static (GameFacts Facts, FeatureUnlocks Unlocks) Begun(params Feature[] features)
    {
        var facts = new GameFacts();
        var unlocks = new FeatureUnlocks(facts, features);
        _ = facts.Begin();
        return (facts, unlocks);
    }

    private static string[] Gained(IEnumerable<Change> changes) =>
        [.. changes.OfType<FeatureUnlocked>().Select(change => change.Feature.Value)];

    [Test]
    public void A_flag_unlocks_a_feature()
    {
        var (facts, unlocks) = Begun(new Feature("double-jump", On("boots")));
        Assert.That(unlocks["double-jump"].Access, Is.EqualTo(Access.Locked));

        var changes = facts.Set("boots");

        Assert.That(unlocks["double-jump"].IsUsable);
        Assert.That(changes[0], Is.TypeOf<FlagSetChange>());
        Assert.That(Gained(changes), Is.EqualTo(new[] { "double-jump" }));
        Assert.That(changes.Any(change => change.IsInitial), Is.False);
    }

    [Test]
    public void One_flag_can_unlock_a_chain_announced_in_the_order_listed()
    {
        var (facts, unlocks) = Begun(
            new Feature("teleport", requires: ["map"]),
            new Feature("map", requires: ["compass"]),
            new Feature("compass", On("found")));

        Assert.That(Gained(facts.Set("found")), Is.EqualTo(new[] { "teleport", "map", "compass" }));
        Assert.That(unlocks["teleport"].IsUsable);
    }

    [Test]
    public void A_feature_waits_for_what_it_requires()
    {
        var (facts, unlocks) = Begun(
            new Feature("jump", On("boots")),
            new Feature("glide", On("feather"), ["jump"]));

        Assert.That(Gained(facts.Set("feather")), Is.Empty);
        Assert.That(Gained(facts.Set("boots")), Is.EqualTo(new[] { "jump", "glide" }));
        Assert.That(unlocks["glide"].IsUsable);
    }

    [Test]
    public void A_restriction_disables_with_its_reason_and_passes_it_on()
    {
        var (facts, unlocks) = Begun(
            new Feature(
                "map",
                disabledBy: [new Restriction(Condition.All(On("sealed"), Condition.Not(On("broken"))), "help.sealed")]),
            new Feature("teleport", requires: ["map"]));

        _ = facts.Set("sealed");
        Assert.That(unlocks["map"].Access, Is.EqualTo(Access.Disabled));
        Assert.That(unlocks["map"].Reason, Is.EqualTo("help.sealed"));
        Assert.That(unlocks["teleport"], Is.EqualTo(unlocks["map"]));
        Assert.That(unlocks["map"].IsShown);

        Assert.That(Gained(facts.Set("broken")), Is.Empty, "coming back isn't a new unlock");
        Assert.That(unlocks["teleport"].IsUsable);
    }

    [Test]
    public void The_reason_shown_is_its_own_then_the_latest_limit_then_what_it_requires()
    {
        var (facts, unlocks) = Begun(
            new Feature("map"),
            new Feature("teleport", null, ["map"], [new Restriction(On("sealed"), "own")]));

        using var onMap = unlocks.Restrict("required", "map");
        Assert.That(unlocks["teleport"].Reason, Is.EqualTo("required"));
        var older = unlocks.Restrict("older", "teleport");
        using var newer = unlocks.Restrict("newer", "teleport");
        Assert.That(unlocks["teleport"].Reason, Is.EqualTo("newer"));
        older.Dispose();
        Assert.That(unlocks["teleport"].Reason, Is.EqualTo("newer"));
        _ = facts.Set("sealed");
        Assert.That(unlocks["teleport"].Reason, Is.EqualTo("own"));
    }

    [Test]
    public void A_limit_ends_when_disposed_and_only_once()
    {
        var (_, unlocks) = Begun(new Feature("save"));
        var heard = new List<FeatureState>();
        unlocks.Changed += (_, state) => heard.Add(state);

        var limit = unlocks.Restrict("boss", "save");
        limit.Dispose();
        limit.Dispose();

        Assert.That(heard.Select(state => state.IsUsable), Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void A_locked_feature_stays_hidden_under_a_limit()
    {
        var (_, unlocks) = Begun(new Feature("map", On("found")));
        using var limit = unlocks.Restrict("boss", "map");

        Assert.That(unlocks["map"], Is.EqualTo(default(FeatureState)));
    }

    [Test]
    public void An_unlock_is_kept_unless_the_feature_follows_its_condition()
    {
        var world = new World { Friendship = 8 };
        var facts = new GameFacts(world);
        var friends = Condition.When<World>(w => w.Friendship >= 8);
        var unlocks = new FeatureUnlocks(facts, [new Feature("kept", friends), new Feature("follows", friends, staysUnlocked: false)]);
        _ = facts.Begin();

        world.Friendship = 2;
        _ = facts.Refresh();
        Assert.That(unlocks["kept"].IsUsable);
        Assert.That(unlocks["follows"].IsShown, Is.False);

        world.Friendship = 9;
        Assert.That(Gained(facts.Refresh()), Is.EqualTo(new[] { "follows" }));
    }

    [Test]
    public void A_kept_unlock_survives_a_save_and_is_not_announced_again()
    {
        var world = new World { Friendship = 8 };
        Feature[] features = [new Feature("garden", Condition.When<World>(w => w.Friendship >= 8))];
        var facts = new GameFacts(world);
        var unlocks = new FeatureUnlocks(facts, features);
        _ = facts.Begin();
        world.Friendship = 0;

        var again = new GameFacts(world, saved: facts.Capture());
        var loaded = new FeatureUnlocks(again, features, unlocks.Capture());

        Assert.That(Gained(again.Begin()), Is.Empty);
        Assert.That(loaded["garden"].IsUsable);
    }

    [Test]
    public void What_is_already_unlocked_at_the_start_is_marked_initial()
    {
        var facts = new GameFacts(saved: new FactsState { flags = ["boots"] });
        _ = new FeatureUnlocks(facts, [new Feature("jump", On("boots")), new Feature("glide", On("feather"))]);
        var later = new List<Change>();
        facts.Settled += changes =>
        {
            later.AddRange(changes);
            _ = facts.Set("feather");
        };

        var initial = facts.Begin();

        Assert.That(Gained(initial), Is.EqualTo(new[] { "jump" }));
        Assert.That(initial.All(change => change.IsInitial));
        Assert.That(
            later.OfType<FeatureUnlocked>().Single(change => change.Feature == "glide").IsInitial,
            Is.False,
            "what a handler does during Begin is ordinary play");
    }

    [Test]
    public void Saved_unlocks_the_content_lost_are_saved_again()
    {
        var unlocks = new FeatureUnlocks(
            new GameFacts(),
            [new Feature("map")],
            new UnlocksState { unlocked = ["cut-in-an-update"] });

        Assert.That(unlocks.Capture().unlocked, Does.Contain("cut-in-an-update"));
    }

    [Test]
    public void Changed_covers_every_feature_at_Begin_then_only_what_changes()
    {
        var facts = new GameFacts();
        var unlocks = new FeatureUnlocks(facts, [new Feature("menu"), new Feature("map", On("found"))]);
        var heard = new List<string>();
        unlocks.Changed += (id, state) => heard.Add($"{id}={state.Access}");

        _ = facts.Begin();
        Assert.That(heard, Is.EqualTo(new[] { "menu=Unlocked", "map=Locked" }));

        heard.Clear();
        _ = facts.Set("found");
        _ = facts.Set("unrelated");
        Assert.That(heard, Is.EqualTo(new[] { "map=Unlocked" }));
    }

    [Test]
    public void Handlers_see_everything_settled()
    {
        var facts = new GameFacts();
        var unlocks = new FeatureUnlocks(facts, [new Feature("a", On("x")), new Feature("b", On("x"))]);
        _ = facts.Begin();
        unlocks.Changed += (_, _) => Assert.That(unlocks["a"].IsUsable && unlocks["b"].IsUsable);

        _ = facts.Set("x");
    }

    [Test]
    public void A_limit_placed_and_lifted_inside_a_handler_leaves_nothing_behind()
    {
        var (facts, unlocks) = Begun(new Feature("map"));
        facts.Settled += _ => unlocks.Restrict("cutscene", "map").Dispose();

        _ = facts.Set("x");

        Assert.That(unlocks["map"].IsUsable);
    }

    [Test]
    public void A_failing_condition_changes_no_feature_and_the_next_call_catches_up()
    {
        var world = new World();
        var facts = new GameFacts(world);
        var unlocks = new FeatureUnlocks(facts,
        [
            new Feature("first", On("x")),
            new Feature("second", Condition.When<World>(w => w.Broken ? throw new FormatException() : false)),
        ]);
        _ = facts.Begin();

        world.Broken = true;
        Assert.That(() => facts.Set("x"), Throws.TypeOf<FormatException>());
        Assert.That(unlocks["first"].IsShown, Is.False);

        world.Broken = false;
        var changes = facts.Refresh();
        Assert.That(Gained(changes), Is.EqualTo(new[] { "first" }));
        Assert.That(changes.OfType<FlagSetChange>().Count(), Is.EqualTo(1), "the flag's own news isn't lost");
    }

    [Test]
    public void Check_lists_every_problem_and_the_constructor_refuses_them()
    {
        Feature[] broken =
        [
            new("a", requires: ["b"]),
            new("b", requires: ["a"]),
            new("c", requires: ["missing"]),
            new("d"),
            new("d"),
            new("innocent", requires: ["a"]),
        ];

        Assert.That(
            FeatureUnlocks.Check(broken).Select(problem => problem.Owner),
            Is.EquivalentTo(new[] { "a", "b", "c", "d" }));
        Assert.That(() => new FeatureUnlocks(new GameFacts(), broken), Throws.ArgumentException.With.Message.Contains("missing"));
    }

    [Test]
    public void Mistakes_are_refused()
    {
        var (facts, unlocks) = Begun(new Feature("map"));

        Assert.That(() => unlocks["mpa"], Throws.ArgumentException.With.Message.Contains("mpa"));
        Assert.That(() => unlocks.Restrict("why", "mpa"), Throws.ArgumentException);
        Assert.That(() => unlocks.Restrict("why"), Throws.ArgumentException);
        Assert.That(() => new FeatureUnlocks(facts, []), Throws.InvalidOperationException, "after Begin");
        Assert.That(
            () => new FeatureUnlocks(new GameFacts(), [], new UnlocksState { version = 99 }),
            Throws.ArgumentException);
    }
}
