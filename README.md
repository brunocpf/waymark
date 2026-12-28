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
- **No dependencies.** It's plain C# that never touches the engine.

[api-design.md](api-design.md) explains how each part works.

## Try it

In Unity's Package Manager, choose **Add package from git URL**:

```
https://github.com/brunocpf/waymark.git?path=unity
```

It's tested in Unity 6000.7 and the Unity 7 beta. The package says 2021.3 or newer, but older versions are untested.

## Still to come

- An optional [R3](https://github.com/Cysharp/R3) part, for live values and streams
- Quests, unlocks and milestones as assets, edited in the Inspector
- Samples, then the first release

## Development

```bash
dotnet test tests/BrunoCPF.Waymark.Tests
```

## License

[MIT](LICENSE)
