using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Authoring;
using BrunoCPF.Waymark.Quests;
using UnityEngine;
using UnityEngine.UIElements;

namespace BrunoCPF.Waymark.Samples.QuestLog
{
    /// <summary>
    /// A small quest log. The buttons only report what happened; the log only shows how the quests stand. Neither knows
    /// about the other.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class QuestLogSample : MonoBehaviour, IRewards
    {
        private const string SaveKey = "waymark-samples-quest-log";

        [SerializeField] private QuestSetAsset _quests;

        private GameFacts _facts;
        private QuestJournal _journal;
        private int _gold;

        private Label _goldLabel;
        private Label _message;
        private VisualElement _active;
        private VisualElement _board;
        private VisualElement _finished;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _goldLabel = root.Q<Label>("gold");
            _message = root.Q<Label>("message");
            _active = root.Q("active");
            _board = root.Q("board");
            _finished = root.Q("finished");

            root.Q<Button>("talk").clicked += () => _facts.Report(new Talked("innkeeper"));
            root.Q<Button>("defeat").clicked += () => _facts.Report(new Defeated("slime"));
            root.Q<Button>("find").clicked += () => _facts.Report(new Found("candle"));
            root.Q<Button>("save").clicked += Save;
            root.Q<Button>("load").clicked += Load;
            root.Q<Button>("new-game").clicked += () => Play(null);

            Play(null);
        }

        /// <summary>Waymark calls this once for each reward earned.</summary>
        public object Give(object reward)
        {
            var gold = (Gold)reward;
            _gold += gold.Amount;
            return gold;
        }

        private void Play(SaveFile save)
        {
            _gold = save?.gold ?? 0;

            // Running totals of what's reported. The quests' Count goals use these names.
            TallyRules totals = new TallyRules()
                .Count<Defeated>(defeat => new[] { "defeated/" + defeat.Enemy })
                .Count<Found>(find => new[] { "found/" + find.Item });

            _facts = new GameFacts(tallies: totals, saved: save?.facts);
            _journal = new QuestJournal(_facts, _quests.Build(), rewards: this, start: _quests.Start, saved: save?.quests);
            _facts.Settled += Announce;
            _facts.Begin();

            _message.text = save == null ? "A new game. Follow the quest on the right." : "Loaded.";
            Show();
        }

        private void Save()
        {
            var save = new SaveFile { gold = _gold, facts = _facts.Capture(), quests = _journal.Capture() };
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();
            _message.text = "Saved.";
        }

        private void Load()
        {
            if (PlayerPrefs.HasKey(SaveKey))
            {
                Play(JsonUtility.FromJson<SaveFile>(PlayerPrefs.GetString(SaveKey)));
            }
            else
            {
                _message.text = "Nothing saved yet.";
            }
        }

        // One report can complete a quest, reward it and start the next. This hears all of it at once, when it's done.
        private void Announce(IReadOnlyList<Change> changes)
        {
            _message.text = string.Join("\n", changes.Where(change => !change.IsInitial).Select(Describe).Where(text => text != null));
            Show();
        }

        private static string Describe(Change change)
        {
            switch (change)
            {
                case QuestAccepted accepted:
                    return $"New quest: {Text(accepted.Quest).Title}";
                case QuestCompleted completed:
                    return $"Completed: {Text(completed.Quest).Title}{Amount(completed.Receipt)}";
                case QuestClaimed claimed:
                    return $"Claimed: {Text(claimed.Quest).Title}{Amount(claimed.Receipt)}";
                default:
                    return null;
            }
        }

        private static string Amount(object receipt) => receipt is Gold gold ? $" (+{gold.Amount} gold)" : "";

        private static StoryQuestAsset Text(Quest quest) => (StoryQuestAsset)quest.Data;

        private void Show()
        {
            _goldLabel.text = $"{_gold} gold";
            Fill(_active, _journal.All
                .Where(view => view.Status == QuestStatus.Active || view.Status == QuestStatus.ReadyToClaim)
                .Reverse()
                .Select(Card));
            Fill(_board, _journal.Catalog.Quests
                .Where(quest => quest.Category == "board" && _journal.CanAccept(quest.Id))
                .Select(Notice));
            Fill(_finished, _journal.All
                .Where(view => view.TimesCompleted > 0)
                .Select(Finished));
        }

        private static void Fill(VisualElement list, IEnumerable<VisualElement> rows)
        {
            list.Clear();
            foreach (VisualElement row in rows)
            {
                list.Add(row);
            }

            if (list.childCount == 0)
            {
                list.Add(Line("Nothing here for now.", "empty"));
            }
        }

        private VisualElement Card(QuestView view)
        {
            StoryQuestAsset text = Text(view.Quest);
            VisualElement card = Box("card");
            card.Add(Line(text.Title, "card__title"));
            if (view.Status == QuestStatus.ReadyToClaim)
            {
                card.Add(Line("Done. Your reward is waiting.", "card__story"));
                card.Add(Press("Claim reward", () => _journal.Claim(view.Quest.Id)));
                return card;
            }

            StoryQuestAsset.StepText step = text.TextOf(IndexOf(view.Quest, view.Step));
            card.Add(Line(step.Story, "card__story"));
            for (int i = 0; i < view.Goals.Count; i++)
            {
                GoalReading goal = view.Goals[i];
                long target = view.Step.Goals[i].Target;
                VisualElement row = Box("goal");
                row.EnableInClassList("goal--met", goal.Met);
                row.Add(Line(step.Goal(i), "goal__text"));
                row.Add(Line(goal.Met ? "Done" : target > 1 ? $"{goal.Value} / {target}" : "", "goal__count"));
                card.Add(row);
            }

            return card;
        }

        private VisualElement Notice(Quest quest)
        {
            VisualElement row = Box("notice");
            row.Add(Line(Text(quest).Title, "notice__title"));
            row.Add(Press("Accept", () => _journal.Accept(quest.Id)));
            return row;
        }

        private static VisualElement Finished(QuestView view) => Line(
            view.TimesCompleted > 1 ? $"{Text(view.Quest).Title}  x{view.TimesCompleted}" : Text(view.Quest).Title,
            "finished");

        private static int IndexOf(Quest quest, QuestStep step) =>
            Enumerable.Range(0, quest.Steps.Count).First(index => quest.Steps[index] == step);

        private static VisualElement Box(string style)
        {
            var box = new VisualElement();
            box.AddToClassList(style);
            return box;
        }

        private static Label Line(string text, string style)
        {
            var line = new Label(text);
            line.AddToClassList(style);
            return line;
        }

        private static Button Press(string text, Action act)
        {
            var button = new Button(act) { text = text };
            button.AddToClassList("button");
            return button;
        }

        [Serializable]
        private sealed class SaveFile
        {
            public int gold;
            public FactsState facts;
            public QuestsState quests;
        }
    }
}
