using DrakiaXYZ.QuestTracker.Components;
using DrakiaXYZ.QuestTracker.Helpers;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System.Reflection;

namespace DrakiaXYZ.QuestTracker.Patches
{
    /**
     * Store the character task screen, for mouse handling
     */
    class TasksScreenShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TasksScreen), nameof(TasksScreen.Show));
        }

        [PatchPostfix]
        public static void PatchPostfix(TasksScreen __instance)
        {
            QuestClickComponent.TasksScreen = __instance;
        }
    }

    /**
     * The task list creates a new pinned task manager each time it's opened, use the same one so we never overwrite its changes
     */
    class TasksPanelInitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(TasksPanel), nameof(TasksPanel.Init));
        }

        [PatchPostfix]
        public static void PatchPostfix(TasksPanel __instance, QuestController questController)
        {
            QuestsTracker.Init(questController, __instance._favoriteQuests);
        }
    }

    /**
     * Set the status text of tracked quests
     */
    class NotesTaskStatusPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(NotesTask), nameof(NotesTask.SetBackgroundsColor));
        }

        [PatchPostfix]
        public static void PatchPostfix(NotesTask __instance)
        {
            if (QuestsTracker.IsTracked(__instance._quest))
            {
                QuestLabels.UpdateTaskStatus(__instance);
            }
        }
    }

    /**
     * Called when the user clicks the game's pin button, and when we toggle the pin of a task in the task list
     */
    class PinButtonTogglePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(NotesTaskFavoriteButton), nameof(NotesTaskFavoriteButton.ToggleFavorite));
        }

        [PatchPostfix]
        public static void PatchPostfix(NotesTaskFavoriteButton __instance)
        {
            QuestsTracker.PinsChanged(__instance._favoriteQuests);

            NotesTask notesTask = __instance.GetComponentInParent<NotesTask>();
            if (notesTask != null)
            {
                QuestLabels.UpdateTaskStatus(notesTask);
                QuestLabels.UpdateObjectives(notesTask.gameObject);
            }
        }
    }

    /**
     * Store the vendor quest screen for mouse handling, and load the pinned tasks before the list is created
     */
    class QuestsScreenShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestsScreen), nameof(QuestsScreen.Show));
        }

        [PatchPrefix]
        public static void PatchPrefix(QuestsScreen __instance, QuestController questController)
        {
            QuestClickComponent.QuestsScreen = __instance;
            QuestsTracker.Init(questController);
        }
    }

    /**
     * Mark tracked quests in the vendor quest list. There's no status text in this list, so use the title
     */
    class QuestListItemUpdateViewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestListItemView), nameof(QuestListItemView.UpdateView));
        }

        [PatchPostfix]
        public static void PatchPostfix(QuestListItemView __instance)
        {
            // The game sets the title and its color on every update, so there's nothing to undo for untracked quests
            if (QuestsTracker.IsTracked(__instance.Quest))
            {
                __instance._title.text = $"{__instance._title.text} {QuestLabels.TrackedSuffix}";
                __instance._title.color = QuestLabels.TrackedColor;
            }
        }
    }

    /**
     * Add the text "(Tracked!)" to the condition description if it's tracked
     */
    class QuestObjectiveViewShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(QuestObjectiveView), nameof(QuestObjectiveView.Show));
        }

        [PatchPostfix]
        public static void PatchPostfix(QuestObjectiveView __instance)
        {
            QuestLabels.UpdateObjective(__instance);
        }
    }

    /**
     * Add the component every time a match starts
     */
    class NewGamePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(GameWorld), nameof(GameWorld.OnGameStarted));
        }

        [PatchPrefix]
        public static void PatchPrefix()
        {
            QuestTrackerComponent.Enable();
        }
    }
}
