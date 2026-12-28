using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BrunoCPF.Waymark.Tests;

public sealed class GameFactsTests
{
    private record Defeated(string Kind);

    private sealed record BossDefeated(string Kind) : Defeated(Kind);

    private sealed record Harvested(string Crop, long Amount);

    private sealed class World
    {
        public int Level;
    }

    private static TallyRules Rules => new TallyRules()
        .Count<Defeated>(foe => ["defeated", "defeated/" + foe.Kind])
        .Add<Harvested>(crop => crop.Amount, crop => ["harvest/" + crop.Crop]);

    private static GameFacts Begun(TallyRules? rules = null, object? world = null)
    {
        var facts = new GameFacts(world, rules);
        _ = facts.Begin();
        return facts;
    }

    [Test]
    public void An_event_adds_to_every_total_it_names()
    {
        var facts = Begun(Rules);
        _ = facts.Report(new Defeated("slime"));
        _ = facts.Report(new BossDefeated("dragon"));
        _ = facts.Report(new Harvested("wheat", 20));
        _ = facts.Report("something no rule knows");

        Assert.That(facts.Total("defeated"), Is.EqualTo(2), "a rule also hears derived events");
        Assert.That(facts.Total("defeated/slime"), Is.EqualTo(1));
        Assert.That(facts.Total("harvest/wheat"), Is.EqualTo(20));
        Assert.That(facts.Total("harvest/corn"), Is.Zero);
    }

    [Test]
    public void Two_rules_can_feed_one_total_and_a_repeated_key_counts_once()
    {
        var facts = Begun(new TallyRules()
            .Count<Defeated>(static _ => ["score", "score"])
            .Add<Defeated>(static _ => 10, static _ => ["score"]));
        _ = facts.Report(new Defeated("slime"));

        Assert.That(facts.Total("score"), Is.EqualTo(11));
    }

    [Test]
    public void Totals_stop_at_the_largest_number_instead_of_wrapping()
    {
        var facts = Begun(Rules);
        _ = facts.Report(new Harvested("wheat", long.MaxValue));
        _ = facts.Report(new Harvested("wheat", 5));

        Assert.That(facts.Total("harvest/wheat"), Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void A_failing_rule_leaves_no_part_of_its_report_counted()
    {
        var facts = Begun(Rules);

        Assert.That(
            () => facts.ReportAll([new Defeated("slime"), new Harvested("wheat", -1)]),
            Throws.InvalidOperationException);
        Assert.That(facts.Total("defeated"), Is.Zero);

        _ = facts.Report(new Defeated("slime"));
        Assert.That(facts.Total("defeated"), Is.EqualTo(1), "and it still works afterwards");
    }

    [Test]
    public void A_flag_is_announced_the_first_time_only()
    {
        var facts = Begun();
        var heard = new List<Change>();
        facts.Settled += heard.AddRange;

        Assert.That(facts.Set("boots"), Has.Count.EqualTo(1));
        Assert.That(facts.Set("boots"), Is.Empty);
        Assert.That(facts.Has("boots"));
        Assert.That(heard.Cast<FlagSetChange>().Single().Flag, Is.EqualTo(new Flag("boots")));
    }

    [Test]
    public void What_a_handler_reports_waits_until_the_others_have_heard()
    {
        var facts = Begun();
        var order = new List<string>();
        facts.Settled += changes =>
        {
            var flag = ((FlagSetChange)changes[0]).Flag.Value;
            order.Add("first " + flag);
            if (flag == "a")
            {
                Assert.That(facts.Set("b"), Is.Empty);
                Assert.That(facts.Has("b"), Is.False, "it waits its turn");
            }
        };
        facts.Settled += changes => order.Add("second " + ((FlagSetChange)changes[0]).Flag.Value);

        _ = facts.Set("a");

        Assert.That(order, Is.EqualTo(new[] { "first a", "second a", "first b", "second b" }));
    }

    [Test]
    public void A_throwing_handler_stops_nobody_else()
    {
        var facts = Begun();
        var heard = 0;
        facts.Settled += _ =>
        {
            if (heard == 0)
            {
                _ = facts.Set("b");
                throw new FormatException("broken UI");
            }
        };
        facts.Settled += _ => heard++;

        Assert.That(() => facts.Set("a"), Throws.TypeOf<FormatException>());
        Assert.That(heard, Is.EqualTo(2));
        Assert.That(facts.Has("b"));
    }

    [Test]
    public void Handlers_that_never_stop_reporting_are_cut_off()
    {
        var facts = Begun();
        var next = 0;
        facts.Settled += _ => facts.Set("flag-" + next++);

        Assert.That(() => facts.Set("start"), Throws.InvalidOperationException.With.Message.Contains("never stop"));

        var before = next;
        Assert.That(() => facts.Refresh(), Throws.Nothing);
        Assert.That(next, Is.EqualTo(before));
    }

    [Test]
    public void Reporting_needs_Begin_which_runs_once()
    {
        var facts = new GameFacts();

        Assert.That(() => facts.Report("x"), Throws.InvalidOperationException);
        Assert.That(() => facts.Refresh(), Throws.InvalidOperationException);
        _ = facts.Begin();
        Assert.That(() => facts.Begin(), Throws.InvalidOperationException);
    }

    [Test]
    public void A_flag_set_before_Begin_is_noted_silently()
    {
        var facts = new GameFacts();
        var heard = 0;
        facts.Settled += _ => heard++;
        _ = facts.Set("found-in-an-older-save");
        _ = facts.Begin();

        Assert.That(facts.Has("found-in-an-older-save"));
        Assert.That(heard, Is.Zero);
    }

    [Test]
    public void A_saved_state_comes_back()
    {
        var facts = Begun(Rules);
        _ = facts.Set("boots");
        _ = facts.Report(new Defeated("slime"));

        var loaded = new GameFacts(saved: facts.Capture());

        Assert.That(loaded.Has("boots"));
        Assert.That(loaded.Total("defeated/slime"), Is.EqualTo(1));
        Assert.That(loaded.Capture().flags, Is.EqualTo(facts.Capture().flags));
    }

    [Test]
    public void A_captured_state_does_not_follow_later_play()
    {
        var facts = Begun(Rules);
        var state = facts.Capture();
        _ = facts.Set("later");

        Assert.That(state.flags, Is.Empty);
    }

    [Test]
    public void A_damaged_or_newer_save_is_refused()
    {
        static TallyState Tally(string key, long total) => new() { key = key, total = total };

        Assert.That(() => new GameFacts(saved: new FactsState { version = 99 }), Throws.ArgumentException);
        Assert.That(() => new GameFacts(saved: new FactsState { flags = [""] }), Throws.ArgumentException);
        Assert.That(() => new GameFacts(saved: new FactsState { tallies = [Tally("a", -1)] }), Throws.ArgumentException);
        Assert.That(
            () => new GameFacts(saved: new FactsState { tallies = [Tally("a", 1), Tally("a", 2)] }),
            Throws.ArgumentException);
    }

    [Test]
    public void Conditions_combine()
    {
        var world = new World { Level = 5 };
        var facts = Begun(Rules, world);
        _ = facts.Set("a");
        _ = facts.Report(new Defeated("slime"));
        Condition a = new Flag("a");
        Condition b = new Flag("b");

        Assert.That(a.IsMet(facts));
        Assert.That(b.IsMet(facts), Is.False);
        Assert.That(Condition.All(a, b).IsMet(facts), Is.False);
        Assert.That(Condition.Any(a, b).IsMet(facts));
        Assert.That(Condition.Not(b).IsMet(facts));
        Assert.That(Condition.AtLeast(Measure.Total("defeated"), 1).IsMet(facts));
        Assert.That(Condition.AtLeast(Measure.Total("defeated"), 2).IsMet(facts), Is.False);
        Assert.That(Condition.When<World>(w => w.Level == 5).IsMet(facts));
        Assert.That(Condition.AtLeast(Measure.Of<World>(w => w.Level), 6).IsMet(facts), Is.False);
        Assert.That(() => Condition.All(), Throws.ArgumentException);
    }

    [Test]
    public void A_missing_or_wrong_world_says_so()
    {
        var question = Condition.When<World>(static _ => true);

        Assert.That(() => question.IsMet(new GameFacts()), Throws.InvalidOperationException.With.Message.Contains("without a world"));
        Assert.That(() => question.IsMet(new GameFacts("text")), Throws.InvalidOperationException.With.Message.Contains("String"));
    }

    [Test]
    public void Empty_names_are_refused_even_from_default_structs()
    {
        Assert.That(() => new Flag(" "), Throws.ArgumentException);
        Assert.That(() => Begun().Set(default), Throws.ArgumentException);
        Assert.That(() => Condition.Has(default), Throws.ArgumentException);
    }
}
