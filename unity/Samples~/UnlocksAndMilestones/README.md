# Unlocks and Milestones

Open the `Mine` scene and press Play, then dig. New buttons appear as you earn them, and a button you can't use says why.

There are no quests and no assets here. Everything is in `MineSample.cs`:

| To see | Look at |
|---|---|
| What unlocks each button, and what disables it | `Features()` |
| Tiers, rewards and a milestone that stays a secret at first | `Milestones()` |
| Conditions that read the game's own state | `Condition.When<Miner>` |
| Updating the screen | `ShowFeature` and `ShowMilestone` |

This sample doesn't save. The Quest Log sample does, and `FeatureUnlocks` and `MilestoneBoard` have the same `Capture()`.
