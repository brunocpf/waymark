using System;

namespace BrunoCPF.Waymark.Quests
{
    internal sealed class QuestCompletedCondition : Condition
    {
        public QuestCompletedCondition(QuestId quest)
        {
            _ = Names.Require(quest.Value, nameof(quest));
            Quest = quest;
        }

        public QuestId Quest { get; }

        public override bool IsMet(GameFacts facts)
        {
            _ = facts ?? throw new ArgumentNullException(nameof(facts));
            QuestTracker quests = facts.Find<QuestTracker>()
                ?? throw new InvalidOperationException($"A rule waits for the quest {Quest}, but these facts have no journal.");
            return quests.TimesCompleted(Quest) > 0;
        }
    }
}
