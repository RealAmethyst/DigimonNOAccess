using Il2Cpp;
using UnityEngine;

namespace DigimonNOAccess
{
    /// <summary>
    /// Handles accessibility for the training panel (gym training selection).
    /// Tracks two independent cursors (one per partner) and announces training details.
    /// </summary>
    public class TrainingPanelHandler : IAccessibilityHandler
    {
        public int Priority => 55;

        private uTrainingPanelCommand _panel;
        private bool _wasActive = false;
        private int _lastCursorRight = -1; // Partner 1 (Right) cursor position
        private int _lastCursorLeft = -1;  // Partner 2 (Left) cursor position
        private uTrainingPanelCommand.State _lastState = uTrainingPanelCommand.State.None;
        private bool _lastBonusTabShowing = false; // Track info tab: false=Stats, true=Bonus

        public bool IsOpen()
        {
            if (_panel == null)
            {
                _panel = Object.FindObjectOfType<uTrainingPanelCommand>();
            }

            if (_panel == null)
                return false;

            try
            {
                var state = _panel.m_state;
                return _panel.gameObject != null &&
                       _panel.gameObject.activeInHierarchy &&
                       state != uTrainingPanelCommand.State.None &&
                       state != uTrainingPanelCommand.State.Close;
            }
            catch
            {
                return false;
            }
        }

        public void Update()
        {
            bool isActive = IsOpen();

            if (isActive && !_wasActive)
            {
                OnOpen();
            }
            else if (!isActive && _wasActive)
            {
                OnClose();
            }
            else if (isActive)
            {
                CheckStateChange();
                CheckCursorChanges();
                CheckTabChange();
                CheckHotkeys();
            }

            _wasActive = isActive;
        }

        private void OnOpen()
        {
            _lastCursorRight = -1;
            _lastCursorLeft = -1;
            _lastState = uTrainingPanelCommand.State.None;
            _hasAnnouncedOpen = false;
            _lastBonusTabShowing = IsBonusTabShowing(); // Initialize to current state

            if (_panel == null)
                return;

            var state = _panel.m_state;
            DebugLogger.Log($"[TrainingPanel] Panel opened, state={state}");

            // If panel opens in Main state, announce immediately
            // Otherwise wait for state to become Main (handled in CheckStateChange)
            if (state == uTrainingPanelCommand.State.Main)
            {
                AnnounceFullStatus();
                _hasAnnouncedOpen = true;
            }

            _lastState = state;
        }

        private bool _hasAnnouncedOpen = false;

        private void AnnounceFullStatus()
        {
            if (_panel == null)
                return;

            // Get partner names
            string partner1Name = GetPartnerName(0);
            string partner2Name = GetPartnerName(1);

            // Get both cursor positions
            int cursorRight = GetCursorPosition(0); // Partner 1
            int cursorLeft = GetCursorPosition(1);  // Partner 2
            int totalTrainings = GetTrainingCount();

            string training1 = GetTrainingText(cursorRight);
            string training2 = GetTrainingText(cursorLeft);

            int index1 = cursorRight + 1;
            int index2 = cursorLeft + 1;

            string announcement = $"Training. {partner1Name} on {training1}, {index1} of {totalTrainings}. {partner2Name} on {training2}, {index2} of {totalTrainings}";
            ScreenReader.Say(announcement);

            DebugLogger.Log($"[TrainingPanel] Announced: cursor1={cursorRight}, cursor2={cursorLeft}");
            _lastCursorRight = cursorRight;
            _lastCursorLeft = cursorLeft;
        }

        private void OnClose()
        {
            _panel = null;
            _lastCursorRight = -1;
            _lastCursorLeft = -1;
            _lastState = uTrainingPanelCommand.State.None;
            _lastBonusTabShowing = false;
            DebugLogger.Log("[TrainingPanel] Panel closed");
        }

        private void CheckStateChange()
        {
            if (_panel == null)
                return;

            var state = _panel.m_state;
            if (state != _lastState)
            {
                DebugLogger.Log($"[TrainingPanel] State changed to {state}");

                // When entering Main state for first time, announce full status
                if (state == uTrainingPanelCommand.State.Main && !_hasAnnouncedOpen)
                {
                    AnnounceFullStatus();
                    _hasAnnouncedOpen = true;
                }
                // Don't announce Dialog state - YesNo handler handles that

                _lastState = state;
            }
        }

        private void CheckCursorChanges()
        {
            if (_panel == null)
                return;

            // Only check cursor changes when in Main state (interactive)
            var state = _panel.m_state;
            if (state != uTrainingPanelCommand.State.Main)
                return;

            int cursorRight = GetCursorPosition(0); // Partner 1
            int cursorLeft = GetCursorPosition(1);  // Partner 2
            int totalTrainings = GetTrainingCount();

            bool changed = false;
            string announcement = "";

            // Check if Partner 1 cursor moved
            if (cursorRight != _lastCursorRight && cursorRight >= 0)
            {
                string partnerName = GetPartnerName(0);
                string trainingText = GetTrainingText(cursorRight);
                int displayIndex = cursorRight + 1; // 1-based for user
                announcement = $"{partnerName}: {trainingText}. {displayIndex} of {totalTrainings}";
                changed = true;
                DebugLogger.Log($"[TrainingPanel] Partner 1 cursor: {trainingText} ({displayIndex}/{totalTrainings})");
                _lastCursorRight = cursorRight;
            }

            // Check if Partner 2 cursor moved
            if (cursorLeft != _lastCursorLeft && cursorLeft >= 0)
            {
                string partnerName = GetPartnerName(1);
                string trainingText = GetTrainingText(cursorLeft);
                int displayIndex = cursorLeft + 1; // 1-based for user

                if (changed)
                {
                    // Both moved at once (unlikely but handle it)
                    announcement += $". {partnerName}: {trainingText}. {displayIndex} of {totalTrainings}";
                }
                else
                {
                    announcement = $"{partnerName}: {trainingText}. {displayIndex} of {totalTrainings}";
                    changed = true;
                }
                DebugLogger.Log($"[TrainingPanel] Partner 2 cursor: {trainingText} ({displayIndex}/{totalTrainings})");
                _lastCursorLeft = cursorLeft;
            }

            if (changed)
            {
                ScreenReader.Say(announcement);
            }
        }

        private void CheckTabChange()
        {
            if (_panel == null)
                return;

            // Only check tab changes when in Main state
            var state = _panel.m_state;
            if (state != uTrainingPanelCommand.State.Main)
                return;

            bool bonusShowing = IsBonusTabShowing();
            if (bonusShowing != _lastBonusTabShowing)
            {
                string tabName = GetTrainingCaption(bonusShowing ? "Bonus" : "Stats");
                ScreenReader.Say(tabName);
                DebugLogger.Log($"[TrainingPanel] Tab changed to: {tabName}");
                _lastBonusTabShowing = bonusShowing;
            }
        }

        private string GetTrainingCaption(string fallback)
        {
            try
            {
                if (_panel == null)
                {
                    DebugLogger.Log("[TrainingPanel] Tab caption: training command panel was null");
                    return fallback;
                }

                var trainingCaption = _panel.m_trainingCaption;
                if (trainingCaption == null)
                {
                    DebugLogger.Log("[TrainingPanel] Tab caption: m_trainingCaption was null");
                    return fallback;
                }

                var caption = trainingCaption.m_caption;
                if (caption == null)
                {
                    DebugLogger.Log("[TrainingPanel] Tab caption: m_trainingCaption.m_caption was null");
                    return fallback;
                }

                var captionText = caption.m_text;
                if (captionText == null)
                {
                    DebugLogger.Log("[TrainingPanel] Tab caption: m_trainingCaption.m_caption.m_text was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(captionText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[TrainingPanel] Tab caption: m_trainingCaption.m_caption.m_text.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Tab caption read failed: {ex.Message}");
                return fallback;
            }
        }

        private void CheckHotkeys()
        {
            if (_panel == null) return;
            if (_panel.m_state != uTrainingPanelCommand.State.Main) return;

            bool onBonusTab = IsBonusTabShowing();

            if (ModInputManager.IsActionTriggered("TrainingP1Info"))
            {
                if (onBonusTab) AnnounceBonus(0);
                else AnnounceStats(0);
            }

            if (ModInputManager.IsActionTriggered("TrainingP2Info"))
            {
                if (onBonusTab) AnnounceBonus(1);
                else AnnounceStats(1);
            }
        }

        private void AnnounceStats(int partnerIndex)
        {
            try
            {
                var infos = _panel?.m_trainingInformations;
                if (infos == null || partnerIndex >= infos.Length) return;

                var info = infos[partnerIndex];
                if (info == null) return;

                string name = GetPartnerName(partnerIndex);
                var parts = new System.Collections.Generic.List<string>();

                string hp = info._refStatus_Hp_Value?.text;
                if (!string.IsNullOrEmpty(hp)) parts.Add($"HP {hp}");

                string mp = info._refStatus_Mp_Value?.text;
                if (!string.IsNullOrEmpty(mp)) parts.Add($"MP {mp}");

                string atk = info._refStatus_Attack_Value?.text;
                if (!string.IsNullOrEmpty(atk)) parts.Add($"Strength {atk}");

                string def = info._refStatus_Defence_Value?.text;
                if (!string.IsNullOrEmpty(def)) parts.Add($"Stamina {def}");

                string wis = info._refStatus_Wisdom_Value?.text;
                if (!string.IsNullOrEmpty(wis)) parts.Add($"Wisdom {wis}");

                string spd = info._refStatus_Speed_Value?.text;
                if (!string.IsNullOrEmpty(spd)) parts.Add($"Speed {spd}");

                string wt = info._refStatus_Weight_Value?.text;
                if (!string.IsNullOrEmpty(wt)) parts.Add($"Weight {wt}");

                var tirednessSlider = info._refStatus_Tiredness_Tiredness_Plus;
                if (tirednessSlider != null && tirednessSlider.maxValue > 0)
                {
                    int tirednessPercent = (int)((tirednessSlider.value / tirednessSlider.maxValue) * 100f);
                    parts.Add($"Tiredness {tirednessPercent}%");
                }

                if (parts.Count > 0)
                {
                    string announcement = $"{name} stats: {string.Join(", ", parts)}";
                    ScreenReader.Say(announcement);
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error reading stats for partner {partnerIndex}: {ex.Message}");
            }
        }

        private void AnnounceBonus(int partnerIndex)
        {
            try
            {
                var infos = _panel?.m_trainingInformations;
                if (infos == null || partnerIndex >= infos.Length) return;

                var info = infos[partnerIndex];
                if (info == null) return;

                string name = GetPartnerName(partnerIndex);
                var bonusTexts = info._refTextValue_Bonus;

                if (bonusTexts == null || bonusTexts.Length == 0)
                {
                    ScreenReader.Say($"{name}: No bonuses");
                    return;
                }

                var parts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < bonusTexts.Length; i++)
                {
                    var text = bonusTexts[i];
                    if (text != null && !string.IsNullOrEmpty(text.text))
                        parts.Add(text.text);
                }

                if (parts.Count > 0)
                {
                    string announcement = $"{name} bonuses: {string.Join(", ", parts)}";
                    ScreenReader.Say(announcement);
                }
                else
                {
                    ScreenReader.Say($"{name}: No bonuses");
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error reading bonus for partner {partnerIndex}: {ex.Message}");
            }
        }

        private bool IsBonusTabShowing()
        {
            try
            {
                var infos = _panel?.m_trainingInformations;
                if (infos != null && infos.Length > 0)
                {
                    var info = infos[0]; // Check first partner's info panel
                    if (info != null)
                    {
                        var bonusInfo = info.m_bonusInformation;
                        if (bonusInfo != null)
                        {
                            return bonusInfo.isShow;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error checking tab: {ex.Message}");
            }
            return false;
        }

        private int GetCursorPosition(int cursorIndex)
        {
            try
            {
                var cursors = _panel?.m_trainingCursors;
                if (cursors != null && cursorIndex < cursors.Length)
                {
                    var cursor = cursors[cursorIndex];
                    if (cursor != null)
                    {
                        return (int)cursor.index;
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error getting cursor {cursorIndex}: {ex.Message}");
            }
            return 0;
        }

        private string GetPartnerName(int partnerIndex)
        {
            try
            {
                // Get from TrainingInformation panel's name text field
                var infos = _panel?.m_trainingInformations;
                if (infos != null && partnerIndex < infos.Length)
                {
                    var info = infos[partnerIndex];
                    if (info != null)
                    {
                        // TrainingInformation has _refTextValue_Name which shows the partner name
                        var nameText = info._refTextValue_Name;
                        if (nameText != null)
                        {
                            string name = nameText.text;
                            if (!string.IsNullOrEmpty(name))
                                return name;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error getting partner name: {ex.Message}");
            }

            return PartnerUtilities.GetPartnerLabel(partnerIndex);
        }

        private string GetTrainingText(int index)
        {
            try
            {
                var contents = _panel?.m_trainingContents;
                if (contents != null && index >= 0 && index < contents.Length)
                {
                    var content = contents[index];
                    if (content != null)
                    {
                        int level = content.level;
                        var trainingIndex = content.index;
                        int bonusCount = content.bonusCount;

                        string trainingName = GetTrainingTypeName(trainingIndex);

                        // Build announcement with level and bonus info
                        string result = trainingName;

                        if (level > 0)
                        {
                            result += $", Level {level}";
                        }

                        if (bonusCount > 0)
                        {
                            result += $", {bonusCount} bonus{(bonusCount > 1 ? "es" : "")}";

                            // Try to read bonus types
                            string bonusTypes = GetBonusTypes(content);
                            if (!string.IsNullOrEmpty(bonusTypes))
                            {
                                result += $": {bonusTypes}";
                            }
                        }

                        return result;
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error reading training text: {ex.Message}");
            }

            return AnnouncementBuilder.FallbackItem("Training", index);
        }

        private string GetBonusTypes(TrainingContent content)
        {
            try
            {
                var bonuses = content?.bounses;
                if (bonuses == null || bonuses.Length == 0)
                    return "";

                var bonusNames = new System.Collections.Generic.List<string>();
                foreach (var bonus in bonuses)
                {
                    string name = GetBonusTypeName(bonus);
                    if (!string.IsNullOrEmpty(name))
                        bonusNames.Add(name);
                }

                return string.Join(", ", bonusNames);
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error in GetBonusTypes: {ex.Message}");
                return "";
            }
        }

        /// <summary>
        /// Name of a training bonus.
        ///
        /// The game has a proper localized accessor for these:
        /// ParameterTrainingData.GetCorrectionName(index) resolves each case through
        /// Language.GetString, verified by decompiling it (@ 1802160d0). Use it, so
        /// these read correctly in every language.
        ///
        /// The English names below only cover the accessor returning nothing, which
        /// it does when the language entry is missing.
        /// </summary>
        private string GetBonusTypeName(ParameterTrainingData.TrainingCorrectionKindIndex bonus)
        {
            try
            {
                string name = TextUtilities.StripRichTextTags(
                    ParameterTrainingData.GetCorrectionName(bonus))?.Trim();
                if (!string.IsNullOrWhiteSpace(name))
                    return name;

                DebugLogger.Log($"[TrainingPanel] ParameterTrainingData.GetCorrectionName({bonus}) returned empty");
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] GetCorrectionName({bonus}) failed: {ex.Message}");
            }

            switch (bonus)
            {
                case ParameterTrainingData.TrainingCorrectionKindIndex.FriendBonus:
                    return "Friend";
                case ParameterTrainingData.TrainingCorrectionKindIndex.RivalBonus:
                    return "Rival";
                case ParameterTrainingData.TrainingCorrectionKindIndex.GrowthBonus:
                    return "Growth";
                case ParameterTrainingData.TrainingCorrectionKindIndex.DayBonus:
                    return "Day";
                case ParameterTrainingData.TrainingCorrectionKindIndex.PlayerSkillBonus:
                    return "Skill";
                case ParameterTrainingData.TrainingCorrectionKindIndex.MealBonus:
                    return "Meal";
                case ParameterTrainingData.TrainingCorrectionKindIndex.TimeZoonBonus:
                    return "Time";
                case ParameterTrainingData.TrainingCorrectionKindIndex.MoodBonus:
                    return "Mood";
                default:
                    return "";
            }
        }

        private string GetTrainingTypeName(ParameterTrainingData.TrainingKindIndex index)
        {
            switch (index)
            {
                case ParameterTrainingData.TrainingKindIndex.Hp:
                    return "HP Training";
                case ParameterTrainingData.TrainingKindIndex.Mp:
                    return "MP Training";
                case ParameterTrainingData.TrainingKindIndex.Forcefulness:
                    return "Strength Training";
                case ParameterTrainingData.TrainingKindIndex.Robustness:
                    return "Stamina Training";
                case ParameterTrainingData.TrainingKindIndex.Cleverness:
                    return "Wisdom Training";
                case ParameterTrainingData.TrainingKindIndex.Rapidity:
                    return "Speed Training";
                case ParameterTrainingData.TrainingKindIndex.Rest:
                    return "Rest";
                default:
                    return AnnouncementBuilder.FallbackItem("Training", (int)index);
            }
        }

        private int GetTrainingCount()
        {
            try
            {
                var contents = _panel?.m_trainingContents;
                if (contents != null)
                {
                    return contents.Length;
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[TrainingPanel] Error in GetTrainingCount: {ex.Message}");
            }
            return 7; // Default: HP, MP, STR, STA, WIS, SPD, Rest
        }

        private string GetStateText(uTrainingPanelCommand.State state)
        {
            switch (state)
            {
                case uTrainingPanelCommand.State.Main:
                    return "Select training";
                case uTrainingPanelCommand.State.Dialog:
                    return "Confirm selection";
                case uTrainingPanelCommand.State.ChangeStateDigimonHistory:
                    return "Digimon history";
                case uTrainingPanelCommand.State.ChangeStateBonus:
                    return "Bonus details";
                case uTrainingPanelCommand.State.Wait:
                    return "Please wait";
                case uTrainingPanelCommand.State.Tutorial:
                    return "Tutorial";
                default:
                    return "Training";
            }
        }

        public void AnnounceStatus()
        {
            if (!IsOpen())
                return;

            var state = _panel.m_state;
            string stateText = GetStateText(state);

            // Get partner names and positions
            string partner1Name = GetPartnerName(0);
            string partner2Name = GetPartnerName(1);
            int cursorRight = GetCursorPosition(0);
            int cursorLeft = GetCursorPosition(1);
            int totalTrainings = GetTrainingCount();
            string training1 = GetTrainingText(cursorRight);
            string training2 = GetTrainingText(cursorLeft);

            int index1 = cursorRight + 1;
            int index2 = cursorLeft + 1;

            string announcement = $"Training. {stateText}. {partner1Name} on {training1}, {index1} of {totalTrainings}. {partner2Name} on {training2}, {index2} of {totalTrainings}";
            ScreenReader.Say(announcement);
        }
    }
}
