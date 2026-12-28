using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Authoring;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace BrunoCPF.Waymark.Editor.Tests
{
    public sealed class AuthoringTests
    {
        private const string Folder = "Assets/WaymarkTests";

        private sealed class Purse : IRewards
        {
            public int Coins;

            public object? Give(object reward)
            {
                Coins += (int)reward;
                return reward;
            }
        }

        [SetUp]
        public void MakeFolder() => AssetDatabase.CreateFolder("Assets", "WaymarkTests");

        [TearDown]
        public void DeleteFolder() => AssetDatabase.DeleteAsset(Folder);

        // Saved to disk and read back, like any asset.
        private static T Make<T>(string name, System.Action<SerializedObject> edit)
            where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.CreateAsset(asset, path);
            using (var serialized = new SerializedObject(asset))
            {
                edit(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(asset);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static SerializedProperty Add(SerializedObject asset, string list)
        {
            SerializedProperty property = asset.FindProperty(list);
            property.arraySize++;
            return property.GetArrayElementAtIndex(property.arraySize - 1);
        }

        private static void Flag(SerializedProperty node, string flag)
        {
            node.managedReferenceValue = new FlagCondition();
            node.FindPropertyRelative("_flag").stringValue = flag;
        }

        private static QuestAsset Quest(string id, GoalNode goal, params QuestAsset[] next) => Make<QuestAsset>(id, asset =>
        {
            asset.FindProperty("_id").stringValue = id;
            asset.FindProperty("_category").stringValue = "main";
            SerializedProperty step = asset.FindProperty("_steps").GetArrayElementAtIndex(0);
            step.FindPropertyRelative("_id").stringValue = "a";
            step.FindPropertyRelative("_goals").arraySize = 1;
            step.FindPropertyRelative("_goals").GetArrayElementAtIndex(0).managedReferenceValue = goal;
            asset.FindProperty("_reward").managedReferenceValue = new CoinsReward();
            foreach (QuestAsset quest in next)
            {
                Add(asset, "_next").FindPropertyRelative("_quest").objectReferenceValue = quest;
            }
        });

        [Test]
        public void Assets_saved_to_disk_play_as_written()
        {
            QuestAsset last = Quest("last", new HearGoal());
            QuestAsset first = Quest("first", new HearGoal(), last);
            var quests = Make<QuestSetAsset>("Quests", asset =>
            {
                Add(asset, "_quests").objectReferenceValue = first;
                Add(asset, "_quests").objectReferenceValue = last;
                Add(asset, "_start").objectReferenceValue = first;
            });
            var milestone = Make<MilestoneAsset>("Helper", asset =>
            {
                asset.FindProperty("_id").stringValue = "helper";
                asset.FindProperty("_number").managedReferenceValue = new QuestsCompletedMeasure();
                asset.FindProperty("_tiers").GetArrayElementAtIndex(0).FindPropertyRelative("_reward").managedReferenceValue = new CoinsReward();
            });
            var milestones = Make<MilestoneSetAsset>("Milestones", asset => Add(asset, "_milestones").objectReferenceValue = milestone);
            var features = Make<FeatureSetAsset>("Features", asset =>
            {
                SerializedProperty map = Add(asset, "_features");
                map.FindPropertyRelative("_id").stringValue = "map";
                map.FindPropertyRelative("_unlockedBy").managedReferenceValue = new BrunoCPF.Waymark.Authoring.QuestCompletedCondition();
                map.FindPropertyRelative("_unlockedBy._quest").objectReferenceValue = first;
            });

            var purse = new Purse();
            var facts = new GameFacts();
            var journal = new QuestJournal(facts, quests.Build(), purse, start: quests.Start);
            var board = new MilestoneBoard(facts, milestones.Build(), purse);
            var unlocks = new FeatureUnlocks(facts, features.Build());
            facts.Begin();
            Assert.That(unlocks["map"].IsShown, Is.False);
            facts.Report("hello");

            Assert.That(journal["last"].Status, Is.EqualTo(QuestStatus.Active));
            Assert.That(journal["last"].Quest.Data, Is.SameAs(last));
            Assert.That(unlocks["map"].IsUsable);
            Assert.That(board.Claim("helper"));
            Assert.That(purse.Coins, Is.EqualTo(10));
        }

        [Test]
        public void Nested_conditions_survive_the_disk()
        {
            var features = Make<FeatureSetAsset>("Features", asset =>
            {
                SerializedProperty feature = Add(asset, "_features");
                feature.FindPropertyRelative("_id").stringValue = "secret";
                SerializedProperty all = feature.FindPropertyRelative("_unlockedBy");
                all.managedReferenceValue = new AllCondition();
                SerializedProperty list = all.FindPropertyRelative("_conditions");
                list.arraySize = 2;
                Flag(list.GetArrayElementAtIndex(0), "a");
                list.GetArrayElementAtIndex(1).managedReferenceValue = new NotCondition();
                Flag(list.GetArrayElementAtIndex(1).FindPropertyRelative("_condition"), "b");
            });
            Condition condition = features.Build()[0].UnlockedBy!;
            var facts = new GameFacts();
            facts.Set("a");
            Assert.That(condition.IsMet(facts));
            facts.Set("b");
            Assert.That(condition.IsMet(facts), Is.False);
        }

        [Test]
        public void Every_problem_is_listed_with_its_place()
        {
            var quest = Make<QuestAsset>("Broken", asset =>
            {
                SerializedProperty goals = asset.FindProperty("_steps").GetArrayElementAtIndex(0).FindPropertyRelative("_goals");
                goals.arraySize = 2;
                goals.GetArrayElementAtIndex(0).managedReferenceValue = new CountGoal();
                goals.GetArrayElementAtIndex(1).managedReferenceValue = null;
                asset.FindProperty("_reward").managedReferenceValue = new CoinsReward();
                asset.FindProperty("_reward._amount").intValue = 0;
                asset.FindProperty("_closedWhen").managedReferenceValue = new NotCondition();
                Add(asset, "_next");
            });

            Assert.That(quest.Build(out IReadOnlyList<Problem> problems), Is.Null);
            Assert.That(problems.Select(problem => problem.ToString()), Is.EqualTo(new[]
            {
                "Broken: Id: Give it an id.",
                "Broken: Step 1: Give it an id.",
                "Broken: Step 1, Goal 1: Name the total.",
                "Broken: Step 1, Goal 2: Choose the goal.",
                "Broken: Reward: Give some coins.",
                "Broken: Next 1: Choose the quest.",
                "Broken: Closed When: Choose the condition.",
            }));
            Assert.That(() => quest.Build(), Throws.ArgumentException.With.Message.Contains("Choose the goal."));

            var set = Make<QuestSetAsset>("Set", asset =>
            {
                Add(asset, "_quests").objectReferenceValue = quest;
                Add(asset, "_start");
            });
            Assert.That(set.Check().Count, Is.EqualTo(8));
        }

        [Test]
        public void Problems_carry_no_parameter_names()
        {
            QuestAsset quest = Quest("q", new HearGoal());
            using var asset = new SerializedObject(quest);
            asset.FindProperty("_steps").GetArrayElementAtIndex(0).FindPropertyRelative("_needed").intValue = 3;
            asset.ApplyModifiedPropertiesWithoutUndo();
            quest.Build(out IReadOnlyList<Problem> problems);

            Assert.That(problems.Single().Message, Does.StartWith("Step 1: The step a can't need 3 of its 1.").And.Not.Contains("arameter"));
        }

        [Test]
        public void The_menu_offers_the_games_own_kinds_and_only_what_Unity_can_save()
        {
            using var asset = new SerializedObject(Quest("q", new HearGoal()));
            SerializedProperty goal = asset.FindProperty("_steps.Array.data[0]._goals.Array.data[0]");
            string[] names = RuleNodes.KindsFor(goal).Select(RuleNodes.NameOf).ToArray();

            Assert.That(names, Is.EqualTo(new[] { "Count", "Meet a condition", "Reach a number", "Test/Hear a word" }));
            Assert.That(
                RuleNodes.KindsFor(asset.FindProperty("_reward")).Select(RuleNodes.NameOf),
                Is.EqualTo(new[] { "Asset", "Coins Reward" }));
        }

        [Test]
        public void A_duplicated_step_gets_goals_of_its_own()
        {
            using var asset = new SerializedObject(Quest("q", new HearGoal()));
            SerializedProperty steps = asset.FindProperty("_steps");
            SerializedProperty first = steps.FindPropertyRelative("Array.data[0]._goals.Array.data[0]");
            first.managedReferenceValue = new ConditionGoal();
            Flag(first.FindPropertyRelative("_condition"), "x");
            steps.InsertArrayElementAtIndex(0);
            asset.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(RuleNodes.Unshare(asset), "Unity shares them, which is why this exists");
            asset.FindProperty("_steps.Array.data[1]._goals.Array.data[0]._condition._flag").stringValue = "changed";
            asset.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(asset.FindProperty("_steps.Array.data[0]._goals.Array.data[0]._condition._flag").stringValue, Is.EqualTo("x"));
            Assert.That(RuleNodes.Unshare(asset), Is.False);
        }

        [Test]
        public void The_Inspector_shows_problems_and_the_chosen_kinds_fields()
        {
            QuestAsset quest = Quest("q", new HearGoal());
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(quest);
            try
            {
                VisualElement inspector = editor.CreateInspectorGUI();
                Assert.That(inspector.Q<HelpBox>("problems").style.display.value, Is.EqualTo(DisplayStyle.None));

                SerializedProperty goal = editor.serializedObject.FindProperty("_steps.Array.data[0]._goals.Array.data[0]");
                var drawn = new RuleNodeDrawer().CreatePropertyGUI(goal);
                Assert.That(drawn.Q<DropdownField>().label, Is.EqualTo("Goal 1"));
                Assert.That(drawn.Q<DropdownField>().value, Is.EqualTo("Test/Hear a word"));
                Assert.That(drawn.Query<PropertyField>().ToList().Select(field => field.bindingPath), Is.EqualTo(new[] { goal.propertyPath + "._word" }));
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }
    }
}
