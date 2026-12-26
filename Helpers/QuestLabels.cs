using EFT;
using EFT.Quests;
using EFT.UI;
using UnityEngine;

namespace DrakiaXYZ.QuestTracker.Helpers
{
    /// <summary>
    /// Marks tracked quests and objectives in the game's own UI
    /// </summary>
    internal static class QuestLabels
    {
        public const string TrackedStatus = "Tracked!";
        public const string TrackedSuffix = "(Tracked!)";
        public static readonly Color TrackedColor = new Color(0, 1, 1);

        private const string ObjectiveSuffix = " <color=#00FFFF>" + TrackedSuffix + "</color>";

        /// <summary>
        /// Update the task "Status" column with the correct value
        /// </summary>
        public static void UpdateTaskStatus(NotesTask notesTask)
        {
            Quest quest = notesTask._quest;
            var statusLabel = notesTask._statusLabel;
            if (quest == null || statusLabel == null)
            {
                return;
            }

            if (QuestsTracker.IsTracked(quest))
            {
                statusLabel.text = TrackedStatus;
                statusLabel.color = TrackedColor;
                return;
            }

            switch (quest.QuestStatus)
            {
                case EQuestStatus.Started:
                    statusLabel.text = "QuestStatusStarted".Localized();
                    statusLabel.color = notesTask.GetColor("active_font");
                    break;
                case EQuestStatus.AvailableForFinish:
                    statusLabel.text = "QuestStatusSuccess".Localized();
                    statusLabel.color = notesTask.GetColor("finished_font");
                    break;
                case EQuestStatus.MarkedAsFailed:
                    statusLabel.text = "QuestStatusFail".Localized();
                    statusLabel.color = notesTask.GetColor("failed_font");
                    break;
            }
        }

        public static void UpdateObjectives(GameObject parentObject)
        {
            foreach (var questObjective in parentObject.GetComponentsInChildren<QuestObjectiveView>())
            {
                UpdateObjective(questObjective);
            }
        }

        /// <summary>
        /// Add or remove our text at the end of the description, leaving the game's own text as it is
        /// </summary>
        public static void UpdateObjective(QuestObjectiveView questObjective)
        {
            Quest quest = questObjective._quest;
            Condition condition = questObjective.Condition;
            var description = questObjective._description;
            if (quest == null || condition == null || description == null)
            {
                return;
            }

            string text = description.text ?? "";
            bool hasSuffix = text.EndsWith(ObjectiveSuffix, System.StringComparison.Ordinal);
            bool tracked = QuestsTracker.IsTracked(quest, condition);
            if (tracked && !hasSuffix)
            {
                description.text = text + ObjectiveSuffix;
            }
            else if (!tracked && hasSuffix)
            {
                description.text = text.Substring(0, text.Length - ObjectiveSuffix.Length);
            }
        }
    }
}
