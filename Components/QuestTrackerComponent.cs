using BepInEx.Configuration;
using Comfort.Common;
using DrakiaXYZ.QuestTracker.Helpers;
using EFT;
using EFT.Quests;
using EFT.UI;
using Il2CppInterop.Runtime.Attributes;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using UnityEngine;
using KeyboardShortcut = BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;

namespace DrakiaXYZ.QuestTracker.Components
{
    internal class QuestTrackerComponent : MonoBehaviour
    {
        private QuestTrackerPanelComponent panel;

        private float lastUpdate;
        private float updateFrequency = 0.1f;
        private int lastQuestsHash;
        private string locationId;
        private float hideTime;

        private GameWorld gameWorld;
        private Player player;
        private AbstractGame abstractGame;
        private QuestController questController;

        private List<Quest> mapQuests = new List<Quest>();
        private Dictionary<string, Quest> trackedQuests = new Dictionary<string, Quest>();
        private CommonUI commonUi;

        public QuestTrackerComponent(IntPtr pointer) : base(pointer)
        {
        }

        public void Awake()
        {
            // Unity never sees an exception thrown here, so it wouldn't disable the component for us
            try
            {
                Init();
            }
            catch (Exception ex)
            {
                QuestTrackerPlugin.LogSource.LogError(ex);
                Destroy(this);
                enabled = false;
            }
        }

        [HideFromIl2Cpp]
        private void Init()
        {
#if DEBUG
            QuestTrackerPlugin.LogSource.LogInfo("QuestTrackerComponent Awake");
#endif

            // Setup access to game objects
            gameWorld = Singleton<GameWorld>.Instance;
            abstractGame = Singleton<AbstractGame>.Instance;
            player = gameWorld?.MainPlayer;
            commonUi = MonoBehaviourSingleton<CommonUI>.Instance;

            if (gameWorld == null || abstractGame == null || player == null)
            {
                throw new Exception("Error creating QuestTrackerComponent, gameWorld, botGame or player was null");
            }
            if (player.Profile == null || player.Profile.QuestsData == null)
            {
                throw new Exception("Error creating QuestTrackerComponent, profile or QuestData null");
            }
            if (commonUi == null)
            {
                throw new Exception("Error creating QuestTrackerComponent, commonUi was null");
            }

            questController = player.QuestController;
            if (questController == null)
            {
                throw new Exception("Error creating QuestTrackerComponent, questController was null");
            }

            // Add the panel to the BattleUiScreen
            panel = commonUi.EftBattleUIScreen.gameObject.AddComponent<QuestTrackerPanelComponent>();
            panel.Visible = Settings.VisibleAtRaidStart.Value;
            if (panel.Visible && Settings.AutoHide.Value)
            {
                hideTime = Time.time + Settings.AutoHideTimer.Value;
            }

            AttachEvents();

            // Add any current map quests
            locationId = abstractGame.LocationObjectId;
            foreach (var quest in player.Profile.QuestsData)
            {
                if (quest == null) continue;

                if (quest.Template == null)
                {
                    continue;
                }

                EQuestStatus status = quest.Status;
                if ((status == EQuestStatus.Started ||
                    status == EQuestStatus.AvailableForFinish ||
                    status == EQuestStatus.MarkedAsFailed) &&
                    IsSameMap(quest.Template.LocationId, locationId))
                {
                    Quest questInstance = questController.Quests.GetConditional(quest.Id);
                    if (questInstance == null)
                    {
                        QuestTrackerPlugin.LogSource.LogWarning($"Quest instance null {quest.Id}");
                        continue;
                    }
                    mapQuests.Add(questInstance);
                }
            }

            // Load the pinned quests, they're reloaded if the task list is opened during the raid
            QuestsTracker.Init(questController);

            // Cache the quest data, this also sends it off to the panel
            CacheQuests();

            // Store the current hash so we don't treat startup as an objective change
            HaveQuestsChanged();
        }

        [HideFromIl2Cpp]
        private bool IsSameMap(string questLocationId, string mapLocationId)
        {
            // Exact match, obviously
            if (questLocationId == mapLocationId)
            {
                return true;
            }

            // Include factory4_night for factory4_day quests, but not the other way around
            const string factory4_day = "55f2d3fd4bdc2d5f408b4567";
            const string factory4_night = "59fc81d786f774390775787e";
            if (questLocationId == factory4_day && mapLocationId == factory4_night)
            {
                return true;
            }

            // Include Sandbox_high for Sandbox quests, but not the other way around
            const string sandbox = "653e6760052c01c1c805532f";
            const string sandbox_high = "65b8d6f5cdde2479cb2a3125";
            if (questLocationId == sandbox && mapLocationId == sandbox_high)
            {
                return true;
            }

            return false;
        }

        [HideFromIl2Cpp]
        private void SettingsChanged(object sender, EventArgs args)
        {
            SettingChangedEventArgs e = (SettingChangedEventArgs)args;

            if (e.ChangedSetting.Definition.Section == Settings.DisplaySectionTitle)
            {
                GuiSettingsChanged(sender, args);
                return;
            }

            // If an AutoHide setting was changed, update the hide time
            if (e.ChangedSetting == Settings.AutoHide || e.ChangedSetting == Settings.AutoHideTimer)
            {
                // If the panel is already visible, set the hide time
                if (panel.Visible && Settings.AutoHide.Value)
                {
                    hideTime = Time.time + Settings.AutoHideTimer.Value;
                }
                else
                {
                    hideTime = 0;
                }
            }

            // Force a refresh
            CacheQuests();
        }

        [HideFromIl2Cpp]
        private void GuiSettingsChanged(object sender, EventArgs args)
        {
            SettingChangedEventArgs e = (SettingChangedEventArgs)args;

            if (e.ChangedSetting == Settings.MainFontSize)
            {
                panel.SetMainFontSize(Settings.MainFontSize.Value);
            }

            if (e.ChangedSetting == Settings.SubFontSize)
            {
                panel.SetSubFontSize(Settings.SubFontSize.Value);
            }

            if (e.ChangedSetting == Settings.Transparency)
            {
                panel.SetTransparency(Settings.Transparency.Value);
            }

            if (e.ChangedSetting == Settings.Alignment)
            {
                panel.SetAlignment(Settings.Alignment.Value);
            }

            if (e.ChangedSetting == Settings.MaxWidth)
            {
                panel.SetWidth(Settings.MaxWidth.Value);
            }
        }

        [HideFromIl2Cpp]
        private void CacheQuests()
        {
            trackedQuests.Clear();

            foreach (string questId in QuestsTracker.GetPinnedQuestIds())
            {
                Quest quest = questController.Quests.GetConditional(questId);
                if (quest == null)
                {
#if DEBUG
                    QuestTrackerPlugin.LogSource.LogDebug($"Skipping {questId} because it's not in quest controller");
#endif
                    continue;
                }

                if (!Settings.ExcludeOtherMapQuests.Value
                    || quest.Template.LocationId == locationId
                    || quest.Template.LocationId.ToLower() == "any"
                    || quest.Template.LocationId.ToLower() == "marathon")
                {
                    trackedQuests.Add(questId, quest);
                }
            }

            // Flag that an update check is needed
            lastUpdate = 0;
            panel.SetQuests(trackedQuests, mapQuests);
        }

        public void Update()
        {
            // Check for the toggle button
            if (IsKeyPressed(Settings.PanelToggleKey.Value))
            {
                panel.Visible = !panel.Visible;

                if (panel.Visible && Settings.AutoHide.Value)
                {
                    hideTime = Time.time + Settings.AutoHideTimer.Value;
                }
            }

            // Handle auto hiding
            if (hideTime > 0 && Time.time > hideTime)
            {
                panel.Visible = false;
                hideTime = 0;
            }

            // Only update quest data at the set frequency
            if (Time.time < (lastUpdate + updateFrequency))
            {
                return;
            }
            lastUpdate = Time.time;

            if (HaveQuestsChanged())
            {
                panel.SetQuests(trackedQuests, mapQuests);

                // If show on objective is true, and the panel is hidden or already on a timer, update the timer
                if (Settings.ShowOnObjective.Value && (!panel.Visible || hideTime > 0))
                {
                    hideTime = Time.time + Settings.AutoHideTimer.Value;
                    panel.Visible = true;
                }
            }
        }

        [HideFromIl2Cpp]
        private bool HaveQuestsChanged()
        {
            int questsHash = 17;
            foreach (var quest in trackedQuests.Values)
            {
                questsHash = AddQuestHash(questsHash, quest);
            }

            if (Settings.IncludeMapQuests.Value)
            {
                foreach (var quest in mapQuests)
                {
                    questsHash = AddQuestHash(questsHash, quest);
                }
            }

            if (questsHash != lastQuestsHash)
            {
                lastQuestsHash = questsHash;
                return true;
            }
            return false;
        }

        [HideFromIl2Cpp]
        private static int AddQuestHash(int hash, Quest quest)
        {
            var progress = quest.Progress;
            return HashCode.Combine(hash, quest.Id, progress.Item1, progress.Item2);
        }

        public static void Enable()
        {
            if (Singleton<AbstractGame>.Instantiated)
            {
                var gameWorld = Singleton<GameWorld>.Instance;
                if (gameWorld.gameObject.GetComponent<QuestTrackerComponent>() == null)
                {
                    gameWorld.gameObject.AddComponent<QuestTrackerComponent>();
                }
            }
        }

        public void OnDestroy()
        {
#if DEBUG
            QuestTrackerPlugin.LogSource.LogInfo("QuestTrackerComponent OnDestroy");
#endif
            DetachEvents();
            if (panel != null)
            {
                Destroy(panel);
            }
        }

        [HideFromIl2Cpp]
        private void AttachEvents()
        {
            Settings.Config.SettingChanged += SettingsChanged;

            QuestsTracker.Changed += CacheQuests;
        }

        [HideFromIl2Cpp]
        private void DetachEvents()
        {
            Settings.Config.SettingChanged -= SettingsChanged;

            QuestsTracker.Changed -= CacheQuests;
        }

        /**
         * Custom KeyPressed check that handles modifiers, but also lets you hit more than one key at a time
         */
        [HideFromIl2Cpp]
        bool IsKeyPressed(KeyboardShortcut key)
        {
            if (!Input.GetKeyDown(key.MainKey))
            {
                return false;
            }

            foreach (var modifier in key.Modifiers)
            {
                if (!Input.GetKey(modifier))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
