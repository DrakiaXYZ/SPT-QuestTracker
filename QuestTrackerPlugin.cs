using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using DrakiaXYZ.QuestTracker.Components;
using DrakiaXYZ.QuestTracker.Helpers;
using DrakiaXYZ.QuestTracker.Patches;
using DrakiaXYZ.QuestTracker.VersionChecker;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrakiaXYZ.QuestTracker
{
    [BepInPlugin("xyz.drakia.questtracker", "DrakiaXYZ-QuestTracker", "1.8.0")]
    [BepInDependency("com.sptushonka.core", "~5.0.0")]
    public class QuestTrackerPlugin : BasePlugin
    {
        public static readonly string PluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static readonly string ConfigFolder = Path.Combine(PluginFolder, "config");

        internal static ManualLogSource LogSource { get; private set; }

        public override void Load()
        {
            LogSource = Log;

            if (!TarkovVersion.CheckEftVersion(Log, MetadataHelper.GetMetadata(this), Config))
            {
                // Don't throw here, BepInEx 6 drops a plugin that throws in Load and the config menu error would never be shown
                return;
            }

            Settings.Init(Config);
            Directory.CreateDirectory(ConfigFolder);

            // Without the UI there's nothing to show in raid, so don't enable anything else
            try
            {
                LoadBundle();
            }
            catch (Exception ex)
            {
                Log.LogError($"Error loading UI, plugin will be disabled: {ex}");
                return;
            }

            Il2CppInjection.RegisterAll(typeof(QuestTrackerPlugin).Assembly, Log);
            AddComponent<QuestClickComponent>();

            new NewGamePatch().Enable();

            // Player task list
            new TasksScreenShowPatch().Enable();
            new TasksPanelInitPatch().Enable();
            new NotesTaskStatusPatch().Enable();
            new PinButtonTogglePatch().Enable();

            // Vendor quest list
            new QuestsScreenShowPatch().Enable();
            new QuestListItemUpdateViewPatch().Enable();

            // Condition tracking
            new QuestObjectiveViewShowPatch().Enable();

            ModulePatch.Summarise("QuestTracker");
        }

        private static void LoadBundle()
        {
            var bundlePath = Path.Combine(PluginFolder, "questtrackerui.bundle");
            var bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null)
            {
                throw new Exception($"Error loading bundle: {bundlePath}");
            }

            QuestTrackerPanelComponent.QuestTrackerPanelPrefab = LoadPrefab(bundle, "Assets/QuestTrackerPanel.prefab");
            QuestTrackerPanelComponent.QuestEntryPrefab = LoadPrefab(bundle, "Assets/QuestEntry.prefab");
            QuestTrackerPanelComponent.QuestObjectivesPrefab = LoadPrefab(bundle, "Assets/QuestObjectives.prefab");
        }

        private static GameObject LoadPrefab(AssetBundle bundle, string assetPath)
        {
            GameObject prefab = Il2CppAssets.LoadAsset<GameObject>(bundle, assetPath);
            if (prefab == null)
            {
                throw new Exception($"Error loading asset {assetPath}");
            }

            return prefab.KeepLoaded();
        }
    }
}
