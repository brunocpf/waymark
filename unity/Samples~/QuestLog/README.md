# Quest Log

Open the `Quest Log` scene and press Play. The buttons on the left are the game; the quests on the right react.

Talk to the innkeeper first. Finishing that quest starts the next one and opens the notice board, where a repeatable quest waits to be accepted and claimed.

| To see | Look at |
|---|---|
| Quests made in the Inspector | the assets in `Quests` |
| A goal of the game's own | `TalkGoal.cs` |
| A reward of the game's own | `GoldReward.cs` and `QuestLogSample.Give` |
| Extra fields on a quest | `StoryQuestAsset.cs` |
| Reporting, showing and saving | `QuestLogSample.cs` |

The save is one `PlayerPrefs` entry, `waymark-samples-quest-log`.
