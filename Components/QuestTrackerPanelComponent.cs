using DrakiaXYZ.QuestTracker.Helpers;
using EFT.Quests;
using EFT.UI;
using Il2CppInterop.Runtime.Attributes;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DrakiaXYZ.QuestTracker.Components
{
    internal class QuestTrackerPanelComponent : MonoBehaviour
    {
        public static GameObject QuestTrackerPanelPrefab;
        public static GameObject QuestEntryPrefab;
        public static GameObject QuestObjectivesPrefab;

        // The regular font of the game's own UI
        private const string FontName = "Jovanny Lemonad - Bender Normal SDF";

        private TMP_FontAsset _font;
        private string _doneText;
        private string _failedText;

        private GameObject _panel;
        private Image _background;
        private LayoutElement _layoutElement;
        private VerticalLayoutGroup _layoutGroup;

        private List<GameObject> _questEntryObjects = new List<GameObject>();
        private List<GameObject> _questObjectiveObjects = new List<GameObject>();

        public bool Visible
        {
            get
            {
                return _panel.activeSelf;
            }
            set
            {
                _panel.SetActive(value);

                // Text that was added while the panel was hidden has no size until now
                if (value)
                {
                    SetWidth(Settings.MaxWidth.Value);
                }
            }
        }

        public QuestTrackerPanelComponent(IntPtr pointer) : base(pointer)
        {
        }

        public void Awake()
        {
#if DEBUG
            QuestTrackerPlugin.LogSource.LogInfo("QuestTrackerPanelComponent Awake");
#endif

            _font = FindFont();
            _doneText = GetMark('✓', "Done", "#00ff00ff");
            _failedText = GetMark('✗', "Failed", "#ff0000ff");

            // Create the Panel prefab, clear its children and add it to the parent object
            _panel = Instantiate(QuestTrackerPanelPrefab);
            _panel.transform.DestroyAllChildren();
            _panel.transform.SetParent(transform);

            _background = _panel.GetComponent<Image>();
            _layoutElement = _panel.GetComponent<LayoutElement>();
            _layoutGroup = _panel.GetComponent<VerticalLayoutGroup>();

            // Restore settings
            SetAlignment(Settings.Alignment.Value);
            SetTransparency(Settings.Transparency.Value);
            SetWidth(Settings.MaxWidth.Value);
        }

        [HideFromIl2Cpp]
        public void SetQuests(Dictionary<string, Quest> trackedQuests, List<Quest> mapQuests)
        {
            // Make sure we have enough QuestEntry objects
            int totalEntries = trackedQuests.Count;
            if (Settings.IncludeMapQuests.Value)
            {
                totalEntries += mapQuests.Count;
            }

            // Make sure we have enough QuestEntry objects
            CreatePrefabs(QuestEntryPrefab, _questEntryObjects, totalEntries, Settings.MainFontSize.Value);

            // Make sure we have enough QuestObjective objects if show objectives is enabled
            if (Settings.ShowObjectives.Value)
            {
                CreateObjectivePrefabs(trackedQuests, mapQuests);
            }

            // Setup the quests
            int questIndex = 0;
            int objectiveIndex = 0;
            int siblingIndex = 0;
            foreach (var quests in GetQuestGroups(trackedQuests, mapQuests))
            {
                questIndex = SetupQuestObject(quests, questIndex, ref siblingIndex);

                if (Settings.ShowObjectives.Value)
                {
                    foreach (var quest in quests)
                    {
                        // Quests that aren't tracked are only here for the current map, so show all of their objectives
                        var selectedConditions = trackedQuests.ContainsKey(quest.Id) ? QuestsTracker.GetObjectives(quest.Id) : null;
                        objectiveIndex = SetupQuestObjectiveObjects(quest, selectedConditions, objectiveIndex, ref siblingIndex);
                    }
                }
            }

            // Disable any remaining child elements
            while (questIndex < _questEntryObjects.Count)
            {
                _questEntryObjects[questIndex].SetActive(false);
                questIndex++;
            }
            while (objectiveIndex < _questObjectiveObjects.Count)
            {
                _questObjectiveObjects[objectiveIndex].SetActive(false);
                objectiveIndex++;
            }

            // Set the width with our new elements
            SetWidth(Settings.MaxWidth.Value);
        }

        /// <summary>
        /// The quests to show, tracked quests first. Story chapters are made up of many small quests, so those are
        /// grouped by chapter. Any other quest is in a group of its own
        /// </summary>
        [HideFromIl2Cpp]
        private List<List<Quest>> GetQuestGroups(Dictionary<string, Quest> trackedQuests, List<Quest> mapQuests)
        {
            IEnumerable<Quest> quests = trackedQuests.Values.OrderBy(quest => quest.Name);
            if (Settings.IncludeMapQuests.Value)
            {
                quests = quests.Concat(mapQuests.Where(quest => !trackedQuests.ContainsKey(quest.Id)).OrderBy(quest => quest.Name));
            }

            // GroupBy keeps the order that the groups were first seen in
            return quests.Where(ShouldShowQuest).GroupBy(GetGroupId).Select(group => group.ToList()).ToList();
        }

        [HideFromIl2Cpp]
        private static string GetGroupId(Quest quest)
        {
            return quest.TryCast<MainQuest>()?.Chapter?.Id ?? quest.Id;
        }

        [HideFromIl2Cpp]
        private static bool ShouldShowQuest(Quest quest)
        {
            // Filter out any quest that isn't currently started/done/failed
            if (!QuestsTracker.IsTrackable(quest))
            {
                return false;
            }

            // Skip quests that are ready to hand in if we're hiding completed quests
            return !Settings.HideCompletedQuests.Value || quest.QuestStatus != EQuestStatus.AvailableForFinish;
        }

        [HideFromIl2Cpp]
        public void SetWidth(int maxWidth)
        {
            // Force a rebuild of the layout so we get an accurate width
            LayoutRebuilder.ForceRebuildLayoutImmediate(_layoutGroup.RectTransform());

            if (_layoutGroup.preferredWidth > maxWidth)
            {
                _layoutElement.preferredWidth = maxWidth;
            }
            else
            {
                _layoutElement.preferredWidth = -1;
            }    
        }

        [HideFromIl2Cpp]
        public void SetMainFontSize(int fontSize)
        {
            foreach (var entry in _questEntryObjects)
            {
                foreach (var item in entry.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    item.fontSize = fontSize;
                }
            }

            SetWidth(Settings.MaxWidth.Value);
        }

        [HideFromIl2Cpp]
        public void SetSubFontSize(int fontSize)
        {
            foreach (var entry in _questObjectiveObjects)
            {
                foreach (var item in entry.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    item.fontSize = fontSize;
                }
            }

            SetWidth(Settings.MaxWidth.Value);
        }

        /// <summary>
        /// Use the same font asset as the game's UI, so we also get its fallback fonts for other languages
        /// </summary>
        [HideFromIl2Cpp]
        private static TMP_FontAsset FindFont()
        {
            TMP_FontAsset fallback = null;
            foreach (var label in MonoBehaviourSingleton<CommonUI>.Instance.GetComponentsInChildren<TMP_Text>(true))
            {
                TMP_FontAsset font = label.font;
                if (font == null) continue;

                string fontName = font.name;
                if (fontName == FontName)
                {
                    return font;
                }

                if (fallback == null && fontName.Contains("Bender"))
                {
                    fallback = font;
                }
            }

            if (fallback == null)
            {
                fallback = TMP_Settings.defaultFontAsset;
            }

            QuestTrackerPlugin.LogSource.LogWarning($"Font {FontName} not found, using {(fallback != null ? fallback.name : "none")}");
            return fallback;
        }

        /// <summary>
        /// Bender doesn't have these symbols, so use text if none of its fallback fonts do either
        /// </summary>
        [HideFromIl2Cpp]
        private string GetMark(char symbol, string text, string color)
        {
            bool hasSymbol = _font != null && _font.HasCharacter(symbol, true, true);
            return $"<color={color}>{(hasSymbol ? symbol.ToString() : text)}</color>";
        }

        [HideFromIl2Cpp]
        public void SetTransparency(float transparency)
        {
            Color newColor = _background.color;
            newColor.a = transparency;
            _background.color = newColor;
        }

        [HideFromIl2Cpp]
        public void SetAlignment(Settings.EAlignment alignment)
        {
            if (alignment == Settings.EAlignment.Left)
            {
                _panel.RectTransform().pivot = new Vector2(0f, 0.5f);
                _panel.transform.position = new Vector3(0, Screen.height / 2, 0);
            }
            else
            {
                _panel.RectTransform().pivot = new Vector2(1f, 0.5f);
                _panel.transform.position = new Vector3(Screen.width, Screen.height / 2, 0);
            }
        }

        [HideFromIl2Cpp]
        private int SetupQuestObject(List<Quest> quests, int questIndex, ref int siblingIndex)
        {
            // Story quests have no name in their template, this gives the name of their chapter instead
            string questName = $"{quests[0].Name}:";
            string questProgress;
            if (quests.All(quest => quest.QuestStatus == EQuestStatus.AvailableForFinish))
            {
                questProgress = _doneText;
            }
            else if (quests.All(quest => quest.QuestStatus == EQuestStatus.MarkedAsFailed))
            {
                questProgress = _failedText;
            }
            else
            {
                double current = 0;
                double max = 0;
                foreach (var quest in quests)
                {
                    // The game returns (absolute, current)
                    var progress = quest.Progress;
                    max += progress.Item1;
                    current += progress.Item2;
                }

                // No divide by zero errors here
                if (max.ApproxEquals(0f))
                {
                    questProgress = _doneText;
                }
                else if (Settings.ProgressAsPercent.Value)
                {
                    questProgress = $"{Mathf.FloorToInt((float)(current / max) * 100)}%";
                }
                else
                {
                    questProgress = $"{current} / {max}";
                }
            }

            SetQuestText(siblingIndex++, questIndex++, questName, questProgress);

            return questIndex;
        }

        [HideFromIl2Cpp]
        private int SetupQuestObjectiveObjects(Quest quest, HashSet<string> selectedConditions, int objectiveIndex, ref int siblingIndex)
        {
            // Filter out any quest that isn't currently started/done/failed
            EQuestStatus status = quest.QuestStatus;
            if (status != EQuestStatus.Started && status != EQuestStatus.AvailableForFinish && status != EQuestStatus.MarkedAsFailed)
            {
                return objectiveIndex;
            }

            var conditionHandlers = quest.ProgressCheckers;

            foreach (var condition in quest.NecessaryConditions.ToManagedList())
            {
                bool isConditionDone = quest.IsConditionDone(condition);

                if (Settings.HideCompletedObjectives.Value && isConditionDone)
                {
                    continue;
                }

                if (selectedConditions != null && !selectedConditions.Contains(condition.id))
                {
                    continue;
                }

                string description = condition.FormattedDescription;
                string progress = "";

                if (isConditionDone)
                {
                    progress = _doneText;
                }
                else
                {
                    var conditionHandler = conditionHandlers[condition];

                    if (conditionHandler.HasGetter())
                    {
                        float max = condition.value;
                        float current = Mathf.Min((float)conditionHandler.CurrentValue, max);

                        if (Settings.ObjectivesAsPercent.Value)
                        {
                            progress = $"{Mathf.FloorToInt((current / max) * 100)}%";
                        }
                        else
                        {
                            progress = $"{current} / {max}";
                        }
                    }
                }

                SetObjectiveText(siblingIndex++, objectiveIndex++, description, progress);
            }

            return objectiveIndex;
        }

        [HideFromIl2Cpp]
        private void SetQuestText(int siblingIndex, int questIndex, string questText, string progressText)
        {
            if (questIndex >= _questEntryObjects.Count)
            {
                throw new IndexOutOfRangeException("Quest index out of range");
            }

            Transform questTransform = _questEntryObjects.ElementAt(questIndex).transform;
            questTransform.SetSiblingIndex(siblingIndex);
            questTransform.gameObject.SetActive(true);

            questTransform.GetChild(0).GetComponent<TextMeshProUGUI>().text = questText;
            questTransform.GetChild(1).GetComponent<TextMeshProUGUI>().text = progressText;
        }

        [HideFromIl2Cpp]
        private void SetObjectiveText(int siblingIndex, int objectiveIndex, string objectiveText, string progressText)
        {
            if (objectiveIndex >= _questObjectiveObjects.Count)
            {
                throw new IndexOutOfRangeException("Quest index out of range");
            }

            Transform questTransform = _questObjectiveObjects.ElementAt(objectiveIndex).transform;
            questTransform.SetSiblingIndex(siblingIndex);
            questTransform.gameObject.SetActive(true);

            questTransform.GetChild(0).GetComponent<TextMeshProUGUI>().text = objectiveText;
            questTransform.GetChild(1).GetComponent<TextMeshProUGUI>().text = progressText;
        }

        [HideFromIl2Cpp]
        private void CreateObjectivePrefabs(Dictionary<string, Quest> trackedQuests, List<Quest> mapQuests)
        {
            int objectiveCount = 0;
            foreach (var quest in trackedQuests.Values)
            {
                objectiveCount += GetObjectiveCount(quest, QuestsTracker.GetObjectives(quest.Id));
            }

            if (Settings.IncludeMapQuests.Value)
            {
                foreach (var quest in mapQuests)
                {
                    if (quest.Template != null && trackedQuests.ContainsKey(quest.Id)) continue;

                    objectiveCount += GetObjectiveCount(quest, null);
                }
            }

            CreatePrefabs(QuestObjectivesPrefab, _questObjectiveObjects, objectiveCount, Settings.SubFontSize.Value);
        }

        [HideFromIl2Cpp]
        private int GetObjectiveCount(Quest quest, HashSet<string> selectedConditions)
        {
            // Filter out any quest that isn't currently started/done/failed
            EQuestStatus status = quest.QuestStatus;
            if (status != EQuestStatus.Started && status != EQuestStatus.AvailableForFinish && status != EQuestStatus.MarkedAsFailed)
            {
                return 0;
            }

            int objectiveCount = 0;
            foreach (var condition in quest.NecessaryConditions.ToManagedList())
            {
                if (Settings.HideCompletedObjectives.Value && quest.IsConditionDone(condition))
                {
                    continue;
                }

                // If we're tracking specific conditions, and this isn't one of them, skip
                if (selectedConditions != null && !selectedConditions.Contains(condition.id))
                {
                    continue;
                }

                objectiveCount++;
            }

            return objectiveCount;
        }

        [HideFromIl2Cpp]
        private void CreatePrefabs(GameObject prefab, List<GameObject> objectList, int maxPrefabs, int fontSize)
        {
            while (objectList.Count < maxPrefabs)
            {
                GameObject entry = Instantiate(prefab);
                objectList.Add(entry);

                entry.transform.SetParent(_panel.transform);

                // The first child is the name, which can wrap. The second is the progress, which always stays on one line
                ReplaceText(entry.transform.GetChild(0).gameObject, fontSize, TextAlignmentOptions.Left, TextWrappingModes.Normal);
                ReplaceText(entry.transform.GetChild(1).gameObject, fontSize, TextAlignmentOptions.Right, TextWrappingModes.NoWrap);
            }
        }

        /// <summary>
        /// The prefabs use the legacy Text component, which can't use the game's fonts
        /// </summary>
        [HideFromIl2Cpp]
        private void ReplaceText(GameObject textObject, int fontSize, TextAlignmentOptions alignment, TextWrappingModes wrappingMode)
        {
            // An object can only have one graphic, so the old one has to be gone before adding the new one
            DestroyImmediate(textObject.GetComponent<Text>());

            var text = textObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.textWrappingMode = wrappingMode;
            text.color = Color.white;
        }

        private void OnDestroy()
        {
#if DEBUG
            QuestTrackerPlugin.LogSource.LogInfo("QuestTrackerPanelComponent Destroy");
#endif
            if (_panel != null)
            {
                Destroy(_panel);
            }
        }
    }
}
