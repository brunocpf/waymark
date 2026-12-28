# Waymark: API design (draft 1)

Quests, unlocks and milestones that react to your game. Free, MIT, for Unity 2021.3 and newer. "Waymark" is a working name.

**Status:** the rules are built and tested: facts, unlocks, quests and milestones, in [unity/Runtime](unity/Runtime/BrunoCPF.Waymark). The R3 part and Inspector authoring are built too. Still to come: samples. Three [example games](design/Examples) compile against the package.

## The idea

A game does two things: it **reports what happened**, and it **shows what changed**. The package does everything in between.

```csharp
var facts   = new GameFacts();
var unlocks = new FeatureUnlocks(facts, new[] { new Feature("double-jump", new Flag("winged-boots")) });

unlocks.Changed += (feature, state) => SetButton(feature.Value, state.IsUsable);

facts.Begin();
facts.Set("winged-boots");   // the button turns on
```

A game that only needs unlocks stops there. Quests and milestones attach to the same `facts`.

## The parts

| Part | What it is |
|---|---|
| `GameFacts` | What the game reported: flags, running totals, and the game's own world object |
| `Measure`, `Condition` | A number or a yes/no the rules can ask for at any time |
| `FeatureUnlocks` | Locked, disabled or unlocked, with a reason |
| `QuestJournal` | Quests with steps and goals: offer, accept, progress, complete, claim |
| `MilestoneBoard` | Long-running goals with tiers, like achievements |

## Reporting

An event is any object of the game's own. There is no base class and no fixed list.

```csharp
var tallies = new TallyRules()
    .Count<EnemyDefeated>(e => new[] { "defeated", "defeated/" + e.Kind })
    .Add<Harvested>(h => h.Amount, h => new[] { "harvest/" + h.Crop });

facts.Report(new EnemyDefeated("slime"));
facts.ReportAll(battleResults);   // several events, announced together
```

- **Totals run from the start of the game.** A quest added in a later update can still ask "how many slimes ever?", as long as the total was being kept.
- **Everything settles before anyone is told.** A report can finish a goal, a step, a quest, start the next one and unlock a feature. Handlers run once, afterwards, with all changes in order.
- **Reporting from inside a handler is safe.** It waits for the current report to finish.
- **A failing handler doesn't stop the others.** They all run, and then its exception reaches the code that reported.
- **`Begin()` marks its changes as initial,** so loading a save doesn't replay every "Unlocked!" message.

## Quests

```csharp
new Quest(
    "candles-for-the-abbot",
    new[]
    {
        new QuestStep("gather", Goal.Count("defeated/wraith", 2), new Deliver("candle", 3, "abbot")),
    },
    category: "side",
    reward: new Rewards(experience: 10, gold: 500),
    offeredWhen: QuestJournal.Completed("the-first-floor"),
    closedWhen: new Flag("joined-order"));
```

**Built-in goals**

| Goal | Behaviour |
|---|---|
| `Goal.Count` | Counts from when the step starts; never goes down |
| `Goal.Reach` | Reads a measure live; can go down until the step completes |
| `Goal.Once` | Met by one matching event |
| `Goal.Met` | Met while a condition holds |

**A game's own goals** override two methods: what an event does, and how the goal reads now. `Deliver` above takes items from the player, and is written with only the public API in [Rpg.cs](design/Examples/Rpg.cs).

**Rewards** are any object. The game implements one method, `Give(reward)`, and returns whatever its reward screen needs. A reward is given once: if `Give` throws, the quest stays completed, everything else still settles, and the exception reaches the code that reported.

**Finishing a quest is an event too.** Goals and totals hear `QuestCompleted` like anything the game reports.

**Claiming only hands over the reward.** A quest counts as completed, and the story moves on, before it's claimed.

**Story rules are optional.** A story-led game might add two: `QuestRules.MaxActive("main", 1)` and `QuestRules.Storyline("main", first)`. Another game leaves them out or writes its own. Policies limit what the player accepts; quests the story starts (`next` and `start`) always start.

**Acting on a quest** (`Offer`, `Accept`, `Claim`, `Fail`, `Abandon`, `Track`) returns whether it's allowed. From inside a handler it waits its turn, and is checked again then.

**What the UI reads** (`QuestView`) is a snapshot from the last report. If the game's world changes without an event, call `Refresh()`.

**Deliberately left to the game:** timers (it calls `Fail`), daily resets (it calls `Offer` on a repeatable quest), text and translation, and all UI.

## Unlocks

A feature has a condition, features it needs first, and restrictions that disable it with a reason. `Restrict(...)` disables features for a while, such as during a boss fight, until its result is disposed.

`Changed` is raised for every feature at `Begin()`, so one handler both sets up the UI and keeps it current.

A feature is locked while one it requires is locked, and disabled while one is disabled. When several reasons apply, its own restriction comes first, then the latest `Restrict`, then the feature it requires.

By default an unlock is kept even if its condition later stops being true. `staysUnlocked: false` makes it follow the condition.

## Reactive use

R3 is optional, in its own assembly, set up as in Modifiable Property 0.6.0.

```csharp
unlocks.Observe("map").Subscribe(state => mapButton.SetEnabled(state.IsUsable));
```

`Observe` gives the current state at once, then each new one. There's one for features, quests, milestones and flags, and `facts.Changes()` for everything.

Without R3, the same information comes from the `Changed` events and `GameFacts.Settled`.

## Saving

Each part has `Capture()`, which returns plain data, and takes that data back in its constructor. The data round-trips through Unity's `JsonUtility` on 6000.7 and 7000.0.0b1.

- Steps are saved by id, so an update can add or reorder them. Goals are saved in order, so add new ones to a step at the end.
- If an update removes the step a player is on, the quest starts over, and `LoadProblems` says so.
- If an update removes a quest or milestone, its saved progress is kept and reported in `LoadProblems` instead of failing the load.
- Ids and total names are permanent once a game ships.

## Authoring in the Inspector

- `QuestAsset` and `MilestoneAsset`, listed in a `QuestSetAsset` and a `MilestoneSetAsset`, and `FeatureSetAsset` for all the features. Games can subclass each to add their own fields; a built quest's `Data` is its asset.
- A game adds a goal, condition, number or reward by writing one serializable class with a `Build` method. It then appears in the Inspector's menus.
- Unity shares nodes between a duplicated list entry and its original. The editor gives the copy its own.
- Each asset lists its problems as you edit. `Check()` on a set lists them all: missing parts, duplicate ids, missing quests, and loops when a rule asks for it.

## Not in the first version

Ready-made quest UI (a sample shows a simple log), a visual graph editor, networking, timers, and clearing flags.

## Decisions (confirmed 2026-12-28)

1. **Name.** Waymark, as package `dev.bruno-fernandes.waymark`. A quick search found no Unity package called that; it isn't a trademark check.
2. **Milestones in the first version.** Yes: they reuse the same measures and rewards.
3. **Repeatable, failable and claimable quests.** Yes: many genres expect them, and adding them later would change the save format.
4. **NuGet too, for Godot and plain .NET.** Yes: the rules don't use Unity, and Modifiable Property already has the setup.

## Build order

1. Facts and unlocks, with tests. **Done.**
2. Quests and milestones, with tests. **Done.**
3. The R3 part and Inspector authoring. **Done.** Then docs and two samples.
4. Use it in a full game, then the first release.
