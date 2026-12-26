using DrakiaXYZ.QuestTracker.Helpers;
using EFT.Quests;
using EFT.UI;
using Il2CppInterop.Runtime.Attributes;
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DrakiaXYZ.QuestTracker.Components
{
    /// <summary>
    /// Handles right clicking quests and objectives in the character task list, and the vendor quest list
    /// </summary>
    internal class QuestClickComponent : MonoBehaviour
    {
        public static TasksScreen TasksScreen;
        public static QuestsScreen QuestsScreen;

        public QuestClickComponent(IntPtr pointer) : base(pointer)
        {
        }

        public void Update()
        {
            if (!Input.GetMouseButtonDown(1))
            {
                return;
            }

            // Check whether the screens are visible, instead of patching Close. TasksScreen doesn't have its own Close method,
            // so that patch would run for every UI element
            if (TasksScreen != null && TasksScreen.gameObject.activeInHierarchy)
            {
                HandleTasksScreenClick(TasksScreen);
            }
            else if (QuestsScreen != null && QuestsScreen.gameObject.activeInHierarchy)
            {
                HandleQuestsScreenClick(QuestsScreen);
            }
        }

        [HideFromIl2Cpp]
        private void HandleTasksScreenClick(TasksScreen tasksScreen)
        {
            // The objectives are inside of the task, so check them first
            QuestObjectiveView questObjective = GetObjectUnderMouse<QuestObjectiveView>();
            NotesTask notesTask = questObjective != null
                ? questObjective.GetComponentInParent<NotesTask>()
                : GetObjectUnderMouse<NotesTask>();

            // Use the game's button if there is one, so the pin icon and task order are updated. This also updates our labels
            Action<Quest> togglePin = QuestsTracker.TogglePin;
            if (notesTask != null)
            {
                togglePin = _ => notesTask._favoriteButton.ToggleFavorite();
            }

            if (questObjective != null)
            {
                HandleObjectiveClick(questObjective, togglePin);
                QuestLabels.UpdateObjectives(tasksScreen.gameObject);
            }
            else if (notesTask != null)
            {
                HandleQuestClick(notesTask._quest, togglePin);
            }
        }

        [HideFromIl2Cpp]
        private void HandleQuestsScreenClick(QuestsScreen questsScreen)
        {
            QuestListItemView questListItem = GetObjectUnderMouse<QuestListItemView>();
            QuestObjectiveView questObjective = GetObjectUnderMouse<QuestObjectiveView>();
            if (questListItem != null)
            {
                HandleQuestClick(questListItem.Quest, QuestsTracker.TogglePin);
                questListItem.UpdateView();
            }
            else if (questObjective != null)
            {
                HandleObjectiveClick(questObjective, QuestsTracker.TogglePin);

                // The objectives are always for the selected quest
                QuestListItemView selected = questsScreen._questsListView._selectedQuestView;
                if (selected != null)
                {
                    selected.UpdateView();
                }
            }
            else
            {
                return;
            }

            QuestLabels.UpdateObjectives(questsScreen.gameObject);
        }

        [HideFromIl2Cpp]
        private void HandleQuestClick(Quest quest, Action<Quest> togglePin)
        {
            // If the quest isn't in progress, don't do anything
            if (quest != null && QuestsTracker.IsTrackable(quest))
            {
                togglePin(quest);
            }
        }

        [HideFromIl2Cpp]
        private void HandleObjectiveClick(QuestObjectiveView questObjective, Action<Quest> togglePin)
        {
            Quest quest = questObjective._quest;
            Condition condition = questObjective.Condition;
            if (quest == null || condition == null || !QuestsTracker.IsTrackable(quest))
            {
                return;
            }

            // If the quest isn't tracked, track the quest
            if (!QuestsTracker.IsTracked(quest))
            {
                togglePin(quest);

                // If the objective was still selected from last time, we don't want to _untrack_ it
                if (!QuestsTracker.IsObjectiveSelected(quest, condition))
                {
                    QuestsTracker.ToggleObjective(quest, condition);
                }
                return;
            }

            // If we untracked the last objective, untrack the quest
            if (!QuestsTracker.ToggleObjective(quest, condition))
            {
                togglePin(quest);
            }
        }

        [HideFromIl2Cpp]
        private T GetObjectUnderMouse<T>() where T : Component
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return null;
            }

            var eventData = new PointerEventData(eventSystem) { position = Input.mousePosition };
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            eventSystem.RaycastAll(eventData, hits);

            for (int i = 0; i < hits.Count; i++)
            {
                T target = hits[i].gameObject.GetComponentInParent<T>();
                if (target != null)
                {
                    return target;
                }
            }

            return null;
        }
    }
}
