using EFT.Quests;
using EFT.UI;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DrakiaXYZ.QuestTracker.Helpers
{
    /// <summary>
    /// A quest is tracked when it's pinned in the game's own task list, the game stores those pins for us.
    /// The game can't pin individual objectives, so those are the only thing we store ourselves
    /// </summary>
    internal static class QuestsTracker
    {
        /// <summary>
        /// Called when a quest is pinned or unpinned, or a tracked objective changes
        /// </summary>
        public static event Action Changed;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

        private static FavoriteQuestManager _pinnedQuests;
        private static string _profileId;

        // Condition IDs by quest ID. Quests without an entry show all of their objectives
        private static Dictionary<string, HashSet<string>> _objectives = new Dictionary<string, HashSet<string>>();

        /// <summary>
        /// Each manager reads the stored pins once, and writes all of them when toggling. So always use the most recent
        /// manager, an older one would undo changes made since it was created
        /// </summary>
        public static void Init(QuestController questController, FavoriteQuestManager pinnedQuests = null)
        {
            _pinnedQuests = pinnedQuests ?? new FavoriteQuestManager(questController);

            string profileId = questController.Profile.Id;
            if (_profileId != profileId)
            {
                _profileId = profileId;
                LoadObjectives(questController);
            }
        }

        public static void PinsChanged(FavoriteQuestManager pinnedQuests)
        {
            _pinnedQuests = pinnedQuests;
            Changed?.Invoke();
        }

        public static void TogglePin(Quest quest)
        {
            _pinnedQuests.ToggleFavorite(quest.Id);
            Changed?.Invoke();
        }

        public static List<string> GetPinnedQuestIds()
        {
            var questIds = new List<string>();
            if (_pinnedQuests != null)
            {
                foreach (string questId in _pinnedQuests._favoriteQuests)
                {
                    questIds.Add(questId);
                }
            }

            return questIds;
        }

        public static bool IsTrackable(Quest quest)
        {
            EQuestStatus status = quest.QuestStatus;
            return status == EQuestStatus.Started || status == EQuestStatus.AvailableForFinish || status == EQuestStatus.MarkedAsFailed;
        }

        public static bool IsTracked(Quest quest)
        {
            return quest != null
                && _pinnedQuests != null
                && _pinnedQuests._favoriteQuests.Contains(quest.Id)
                && IsTrackable(quest);
        }

        public static bool IsTracked(Quest quest, Condition condition)
        {
            // If we're not tracking the parent quest, we're not tracking the condition
            return IsObjectiveSelected(quest, condition) && IsTracked(quest);
        }

        /// <summary>
        /// Whether the objective is selected, even if its quest isn't currently pinned
        /// </summary>
        public static bool IsObjectiveSelected(Quest quest, Condition condition)
        {
            return _objectives.TryGetValue(quest.Id, out var conditions) && conditions.Contains(condition.id);
        }

        /// <summary>
        /// The selected objectives of a quest, or null if it should show all of them
        /// </summary>
        public static HashSet<string> GetObjectives(string questId)
        {
            return _objectives.TryGetValue(questId, out var conditions) ? conditions : null;
        }

        /// <returns>True if the quest still has any selected objectives</returns>
        public static bool ToggleObjective(Quest quest, Condition condition)
        {
            string questId = quest.Id;
            string conditionId = condition.id;
            if (!_objectives.TryGetValue(questId, out var conditions))
            {
                conditions = new HashSet<string>();
                _objectives.Add(questId, conditions);
            }

            if (!conditions.Remove(conditionId))
            {
                conditions.Add(conditionId);
            }

            bool anySelected = conditions.Count > 0;
            if (!anySelected)
            {
                _objectives.Remove(questId);
            }

            SaveObjectives();
            Changed?.Invoke();

            return anySelected;
        }

        private static string GetObjectivesPath()
        {
            return Path.Combine(QuestTrackerPlugin.ConfigFolder, $"{_profileId}.objectives.json");
        }

        private static void SaveObjectives()
        {
            try
            {
                File.WriteAllText(GetObjectivesPath(), JsonSerializer.Serialize(_objectives, JsonOptions));
            }
            catch (Exception ex)
            {
                QuestTrackerPlugin.LogSource.LogError($"Error saving tracked objectives: {ex}");
            }
        }

        private static void LoadObjectives(QuestController questController)
        {
            _objectives = new Dictionary<string, HashSet<string>>();

            string objectivesPath = GetObjectivesPath();
            if (!File.Exists(objectivesPath))
            {
                return;
            }

            try
            {
                var stored = JsonSerializer.Deserialize<Dictionary<string, HashSet<string>>>(File.ReadAllText(objectivesPath));

                // Leave out any quests that are no longer trackable
                _objectives = stored.Where(entry =>
                {
                    Quest quest = questController.Quests.GetConditional(entry.Key);
                    return entry.Value?.Count > 0 && quest != null && IsTrackable(quest);
                }).ToDictionary(entry => entry.Key, entry => entry.Value);
            }
            catch (Exception ex)
            {
                QuestTrackerPlugin.LogSource.LogError($"Error loading tracked objectives, showing all objectives: {ex}");
            }
        }
    }
}
