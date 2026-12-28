# Waymark

Quests, unlocks and milestones that react to your game. Report what happened, and goals, features and UI stay in sync.

> **In development.** The rules below work and are tested, but there's no release yet, and names may still change.

```csharp
var facts = new GameFacts();
var unlocks = new FeatureUnlocks(facts, new[] { new Feature("double-jump", new Flag("winged-boots")) });

unlocks.Changed += (feature, state) => SetButton(feature.Value, state.IsUsable);

facts.Begin();
facts.Set("winged-boots");   // the button turns on
```

- **Your own events, goals and rewards.** Events and rewards are any object of your game's. A new kind of goal is one class.
- **Unlocks without quests.** Use only the parts you need.
- **Everything settles first.** One report can finish a quest, start the next and unlock a feature. Your handlers then run once, with all of it.
- **Saves are plain data,** for `JsonUtility` or any other serializer, and they survive content updates.
- **Edit in the Inspector or in code.** Quests, unlocks and milestones can be assets, and your own goals and rewards join the menus.
- **No dependencies.** The rules are plain C# that never touches the engine. [R3](https://github.com/Cysharp/R3) support is optional.

![A quest in the Inspector, with goals, a reward and conditions chosen from menus](docs/inspector.png)

[api-design.md](api-design.md) explains how each part works.

## Try it

In Unity's Package Manager, choose **Add package from git URL**:

```
https://github.com/brunocpf/waymark.git?path=unity
```

It's tested in Unity 6000.7 and the Unity 7 beta. The package says 2021.3 or newer, but older versions are untested.

## In the Inspector

1. Create quests with **Create > Waymark > Quest**, and list them in a **Quest Set**.
2. Build the journal from it:

```csharp
var journal = new QuestJournal(facts, questSet.Build(), rewards, start: questSet.Start);
```

Each asset shows what's missing or wrong while you edit it. `questSet.Check()` lists every problem, for tests and builds.

To add a goal of your own, write one class. It then appears in the menu:

```csharp
[Serializable, NodeName("Talk to")]
public class TalkGoal : GoalNode
{
    [SerializeField] private string _who;

    public override Goal Build()
    {
        string who = _who;
        return Goal.Once<Talked>(talk => talk.To == who);
    }
}
```

## With R3

```csharp
using BrunoCPF.Waymark.Reactive;

unlocks.Observe("map").Subscribe(state => mapButton.SetEnabled(state.IsUsable));
```

This part turns itself on when R3 is installed as a package (`org.nuget.r3` or `com.cysharp.r3`). If you install R3 with NuGetForUnity, add `WAYMARK_R3` to your project's scripting define symbols.

## Still to come

Samples, then the first release.

## Development

```bash
dotnet test tests/BrunoCPF.Waymark.Tests
```

## License

[MIT](LICENSE)
