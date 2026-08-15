using Il2Cpp;
using UnityEngine;

namespace DigimonNOAccess
{
    /// <summary>
    /// Handles accessibility for the partner status panel (Digimon stats, moves, tactics, history)
    /// </summary>
    public class PartnerPanelHandler : IAccessibilityHandler
    {
        public int Priority => 68;

        private uPartnerPanel _panel;
        private bool _wasActive = false;
        private uPartnerPanel.State _lastState = uPartnerPanel.State.None;
        private int _lastSelectPartner = -1;
        private int _lastTopCommand = -1;
        private uPartnerTopPanel.PartnerTopState _lastTopPanelState = uPartnerTopPanel.PartnerTopState.None;

        // Cursor tracking for subpanels
        private int _lastAttackCursor = -1;
        private int _lastTacticsCursorX = -1;
        private int _lastTacticsCursorY = -1;
        private int _lastHistoryCursorX = -1;
        private int _lastHistoryCursorY = -1;
        private bool _lastSelectEvoAfter = false;

        // Skill select submenu tracking
        private uPartnerAttackPanel.PartnerAttackState _lastAttackPanelState = uPartnerAttackPanel.PartnerAttackState.None;
        private int _lastSelectSkillX = -1;
        private int _lastSelectSkillY = -1;

        private const int TOP_COMMAND_COUNT = 4; // Status, Moves, Tactics, History

        public bool IsOpen()
        {
            try
            {
                return uPartnerPanel.IsActive();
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
                CheckPartnerChange();
                CheckTopPanelStateChange();
                CheckTopCommandChange();
                CheckSubpanelCursorChange();
            }

            _wasActive = isActive;
        }

        private void OnOpen()
        {
            _lastState = uPartnerPanel.State.None;
            _lastSelectPartner = -1;
            ResetSubpanelCursors();

            _panel = uPartnerPanel.Ref;
            if (_panel == null)
                return;

            var state = _panel.m_State;
            _lastState = state;
            int partner = _panel.m_SelectPartner;
            _lastSelectPartner = partner;

            // Initialize top command and top panel state so checks
            // don't immediately interrupt this announcement
            _lastTopCommand = -1;
            _lastTopPanelState = uPartnerTopPanel.PartnerTopState.None;
            if (state == uPartnerPanel.State.Top)
            {
                try
                {
                    var topPanel = _panel.m_TopPanel;
                    if (topPanel != null)
                    {
                        _lastTopCommand = topPanel.GetSelectCommand();
                        _lastTopPanelState = topPanel.m_State;
                    }
                }
                catch { }
            }

            string announcement;
            string panelTitle = GetPanelTitle();
            if (state == uPartnerPanel.State.Top)
            {
                // At Top level, announce panel name and current cursor position
                string cmdName = GetCommandName(_lastTopCommand >= 0 ? _lastTopCommand : 0);
                announcement = $"{panelTitle}. {cmdName}, {(_lastTopCommand >= 0 ? _lastTopCommand : 0) + 1} of {TOP_COMMAND_COUNT}";
            }
            else
            {
                // Opening directly into a subpanel - include digimon name
                string tabName = GetTabName(state);
                string partnerName = GetPartnerName();
                announcement = $"{panelTitle}, {tabName}";
                if (!string.IsNullOrEmpty(partnerName))
                    announcement += $". {partnerName}";
            }

            ScreenReader.Say(announcement);
            DebugLogger.Log($"[PartnerPanel] Opened, state={state}, partner={partner}");
        }

        private void OnClose()
        {
            _panel = null;
            _lastState = uPartnerPanel.State.None;
            _lastSelectPartner = -1;
            _lastTopCommand = -1;
            _lastTopPanelState = uPartnerTopPanel.PartnerTopState.None;
            ResetSubpanelCursors();
            DebugLogger.Log("[PartnerPanel] Closed");
        }

        private void ResetSubpanelCursors()
        {
            _lastAttackCursor = -1;
            _lastTacticsCursorX = -1;
            _lastTacticsCursorY = -1;
            _lastHistoryCursorX = -1;
            _lastHistoryCursorY = -1;
            _lastSelectEvoAfter = false;
            _lastAttackPanelState = uPartnerAttackPanel.PartnerAttackState.None;
            _lastSelectSkillX = -1;
            _lastSelectSkillY = -1;
        }

        private void CheckStateChange()
        {
            _panel = uPartnerPanel.Ref;
            if (_panel == null)
                return;

            var currentState = _panel.m_State;

            if (currentState != _lastState && currentState != uPartnerPanel.State.None)
            {
                string tabName = GetTabName(currentState);
                string partnerName = GetPartnerName();

                string announcement;

                if (_lastState == uPartnerPanel.State.Top && currentState != uPartnerPanel.State.Top)
                {
                    // Entering a subpanel from Top - announce digimon name and tab
                    if (!string.IsNullOrEmpty(partnerName))
                        announcement = $"{partnerName}, {tabName}";
                    else
                        announcement = tabName;

                    // Add content summary for the tab
                    string content = GetTabContent(currentState);
                    if (!string.IsNullOrEmpty(content))
                        announcement += $". {content}";
                }
                else if (currentState == uPartnerPanel.State.Top)
                {
                    // Returning to Top from a subpanel - user is at partner selection
                    if (!string.IsNullOrEmpty(partnerName))
                        announcement = partnerName;
                    else
                        announcement = "Partner 1";

                    // Sync top panel state so CheckTopPanelStateChange doesn't double-announce
                    try
                    {
                        var topPanel = _panel.m_TopPanel;
                        if (topPanel != null)
                        {
                            _lastTopCommand = topPanel.GetSelectCommand();
                            _lastTopPanelState = topPanel.m_State;
                        }
                    }
                    catch { }
                }
                else
                {
                    // Switching between subpanels
                    announcement = tabName;
                    if (!string.IsNullOrEmpty(partnerName))
                        announcement += $", {partnerName}";

                    string content = GetTabContent(currentState);
                    if (!string.IsNullOrEmpty(content))
                        announcement += $". {content}";
                }

                ScreenReader.Say(announcement);
                DebugLogger.Log($"[PartnerPanel] State changed to {tabName}, announcement: {announcement}");
                _lastState = currentState;
                if (currentState != uPartnerPanel.State.Top)
                    _lastTopCommand = -1;
                ResetSubpanelCursors();
            }
        }

        private string GetTabContent(uPartnerPanel.State state)
        {
            try
            {
                switch (state)
                {
                    case uPartnerPanel.State.Status:
                        return GetStatusContent();
                    case uPartnerPanel.State.Attack:
                        return GetAttackContent();
                    case uPartnerPanel.State.Tactics:
                        return GetTacticsContent();
                    case uPartnerPanel.State.History:
                        return GetHistoryContent();
                    default:
                        return null;
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting tab content: {ex.Message}");
                return null;
            }
        }

        private string GetStatusContent()
        {
            var statusPanel = _panel?.m_StatusPanel;
            if (statusPanel == null)
                return null;

            var status = statusPanel.m_Status;
            if (status == null)
                return null;

            var parts = new System.Collections.Generic.List<string>();

            // Basic info section (top of screen)
            string growthStage = status.m_Growth_Stage?.text;
            if (!string.IsNullOrEmpty(growthStage))
                parts.Add(TextUtilities.StripRichTextTags(growthStage));

            string age = status.m_Age?.text;
            if (!string.IsNullOrEmpty(age))
                parts.Add($"Age {age}");

            string weight = status.m_Weight?.text;
            if (!string.IsNullOrEmpty(weight))
                parts.Add($"Weight {weight}");

            string nature = status.m_Nature?.text;
            if (!string.IsNullOrEmpty(nature))
                parts.Add($"Nature {TextUtilities.StripRichTextTags(nature)}");

            string property = status.m_Property?.text;
            if (!string.IsNullOrEmpty(property))
                parts.Add($"Attribute {TextUtilities.StripRichTextTags(property)}");

            string activeTime = status.m_ActiveTime?.text;
            if (!string.IsNullOrEmpty(activeTime))
                parts.Add($"Active {activeTime}");

            string personality = status.m_Personality?.text;
            if (!string.IsNullOrEmpty(personality))
                parts.Add($"Personality {TextUtilities.StripRichTextTags(personality)}");

            // HP/MP
            string hpCurrent = status.m_HPCurrent?.text;
            string hpMax = status.m_HPMax?.text;
            if (!string.IsNullOrEmpty(hpCurrent) && !string.IsNullOrEmpty(hpMax))
                parts.Add($"HP {hpCurrent} of {hpMax}");

            string mpCurrent = status.m_MPCurrent?.text;
            string mpMax = status.m_MPMax?.text;
            if (!string.IsNullOrEmpty(mpCurrent) && !string.IsNullOrEmpty(mpMax))
                parts.Add($"MP {mpCurrent} of {mpMax}");

            // Stats - m_Attack is STR (Strength), m_Defense is STA (Stamina)
            string str = status.m_Attack?.text;
            string sta = status.m_Defense?.text;
            string spd = status.m_Speed?.text;
            string wis = status.m_Wisdom?.text;

            if (!string.IsNullOrEmpty(str))
                parts.Add($"STR {str}");
            if (!string.IsNullOrEmpty(sta))
                parts.Add($"STA {sta}");
            if (!string.IsNullOrEmpty(wis))
                parts.Add($"WIS {wis}");
            if (!string.IsNullOrEmpty(spd))
                parts.Add($"SPD {spd}");

            // Care meters (bar section at bottom)
            string moodText = status.m_Mood?.text;
            if (!string.IsNullOrEmpty(moodText))
                parts.Add($"Happiness {moodText}");
            else
                AddSliderPercentage(parts, "Happiness", status.m_MoodPlus);

            string disciplineText = status.m_Upbringing?.text;
            if (!string.IsNullOrEmpty(disciplineText))
                parts.Add($"Discipline {disciplineText}");
            else
                AddSliderPercentage(parts, "Discipline", status.m_UpbringingPlus);

            string curseText = status.m_Curse?.text;
            if (!string.IsNullOrEmpty(curseText))
                parts.Add($"Curse {curseText}");
            else
                AddSliderPercentage(parts, "Curse", status.m_CurseSlider);

            // The game's own m_Tiredness text is a coarse word ("Exhausted", "At Limit")
            // that can stay pegged at its worst bucket long after HP/MP are fully restored -
            // fatigue and HP/MP recover through different mechanics, so the word alone reads
            // as contradictory. Speak the live percentage instead, same source and gauge
            // FieldHudHandler already uses for the F3/F4 status hotkey.
            try
            {
                var mgr = MainGameManager.Ref;
                var ss = mgr?.scenarioScript;
                if (ss != null)
                {
                    // m_SelectPartner index is inverted relative to GetPartnerCtrl (see GetPartnerName)
                    int partnerCtrlIndex = 1 - (_panel?.m_SelectPartner ?? 0);
                    var partnerNo = (AppInfo.PARTNER_NO)partnerCtrlIndex;
                    uint tiredness = ss._GetPartnerFatigue(partnerNo);
                    parts.Add(PartnerUtilities.FormatGauge("Tiredness", tiredness, PartnerUtilities.FatigueMin, PartnerUtilities.FatigueMax));
                }
                else
                {
                    AddSliderPercentage(parts, "Tiredness", status.m_TirednessSlider);
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error reading fatigue: {ex.Message}");
                AddSliderPercentage(parts, "Tiredness", status.m_TirednessSlider);
            }

            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }

        private void AddSliderPercentage(System.Collections.Generic.List<string> parts, string label, UnityEngine.UI.Slider slider)
        {
            try
            {
                if (slider != null)
                {
                    float val = slider.value;
                    float max = slider.maxValue;
                    if (max > 0)
                    {
                        int pct = (int)((val / max) * 100f);
                        parts.Add($"{label} {pct}%");
                    }
                }
            }
            catch { }
        }

        private string GetAttackContent()
        {
            var attackPanel = _panel?.m_AttackPanel;
            if (attackPanel == null)
                return null;

            var command = attackPanel.m_Command;
            if (command == null)
                return null;

            // Initialize cursor tracking
            int cursorIndex = 0;
            try
            {
                cursorIndex = command.m_SelectNo;
                _lastAttackCursor = cursorIndex;
            }
            catch { }

            // Get full info for current slot including Power/MP/Range
            uPartnerAttackPanelSkill selectedSkill = GetSelectedSkillRow(command, cursorIndex, "attack summary");
            if (selectedSkill != null)
            {
                string fullInfo = GetSkillFullInfo(selectedSkill);
                if (!string.IsNullOrEmpty(fullInfo))
                {
                    // Also include description from caption
                    string description = null;
                    var caption = command.m_Caption;
                    if (caption != null)
                    {
                        var captionText = caption.m_CaptionText?.text;
                        if (!string.IsNullOrEmpty(captionText))
                            description = TextUtilities.StripRichTextTags(captionText);
                    }
                    if (!string.IsNullOrEmpty(description))
                        return $"{fullInfo}. {description}";
                    return fullInfo;
                }
            }

            return GetNoSkillText(selectedSkill);
        }

        private string GetSkillName(Il2Cpp.uPartnerAttackPanelCommand command, int cursorIndex)
        {
            try
            {
                var skillCtrl = command?.m_SkillCtrl;
                if (skillCtrl == null)
                    return null;

                var skillArray = skillCtrl.m_Skill;
                if (skillArray == null || cursorIndex < 0 || cursorIndex >= skillArray.Length)
                    return null;

                var skillUI = skillArray[cursorIndex];
                if (skillUI == null)
                    return null;

                // Check if this slot actually has a skill assigned
                if (skillUI.m_SkillCode == 0)
                    return null;

                var nameText = skillUI.m_SkillName;
                if (nameText != null)
                {
                    string name = nameText.text;
                    if (!string.IsNullOrEmpty(name))
                    {
                        return TextUtilities.StripRichTextTags(name);
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting skill name: {ex.Message}");
            }
            return null;
        }

        private string GetSkillFullInfo(Il2Cpp.uPartnerAttackPanelSkill skillUI)
        {
            try
            {
                if (skillUI == null)
                    return null;

                uint code = skillUI.m_SkillCode;
                if (code == 0)
                    return null;

                string name = skillUI.m_SkillName?.text;
                if (string.IsNullOrEmpty(name))
                    return null;
                name = TextUtilities.StripRichTextTags(name);

                var parts = new System.Collections.Generic.List<string>();
                parts.Add(name);

                string power = skillUI.m_Power?.text;
                if (!string.IsNullOrEmpty(power))
                    parts.Add($"{GetSkillLabel(skillUI, true, "Power")} {power}");

                string mp = skillUI.m_MP?.text;
                if (!string.IsNullOrEmpty(mp))
                    parts.Add($"MP {mp}");

                // Get range from game data since it's displayed as an image
                try
                {
                    var attackData = Il2Cpp.ParameterAttackData.GetParam(code);
                    if (attackData != null)
                    {
                        string range = GetRangeLetter(attackData.m_range);
                        if (!string.IsNullOrEmpty(range))
                            parts.Add($"{GetSkillLabel(skillUI, false, "Range")} {range}");
                    }
                }
                catch { }

                return string.Join(", ", parts);
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting skill full info: {ex.Message}");
                return null;
            }
        }

        private string GetSkillLabel(uPartnerAttackPanelSkill skillUI, bool power, string fallback)
        {
            try
            {
                if (skillUI == null)
                {
                    DebugLogger.Log($"[PartnerPanel] {fallback} label: selected skill row was null");
                    return fallback;
                }

                var label = power ? skillUI.m_powerLangText : skillUI.m_rangeLangText;
                string fieldName = power ? "m_powerLangText" : "m_rangeLangText";
                if (label == null)
                {
                    DebugLogger.Log($"[PartnerPanel] {fallback} label: {fieldName} was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(label.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[PartnerPanel] {fallback} label: {fieldName}.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] {fallback} label read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetNoSkillText(uPartnerAttackPanelSkill skillUI)
        {
            const string fallback = "No skill set";

            try
            {
                if (skillUI == null)
                {
                    DebugLogger.Log("[PartnerPanel] No-skill label: selected skill row was null");
                    return fallback;
                }

                var noSetText = skillUI.m_NoSet;
                if (noSetText == null)
                {
                    DebugLogger.Log("[PartnerPanel] No-skill label: m_NoSet was null");
                }
                else
                {
                    string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(noSetText.text))?.Trim();
                    if (!string.IsNullOrWhiteSpace(rendered))
                        return rendered;

                    DebugLogger.Log("[PartnerPanel] No-skill label: m_NoSet.text was empty");
                }

                var noSkillText = skillUI.m_noskillText;
                if (noSkillText == null)
                {
                    DebugLogger.Log("[PartnerPanel] No-skill label: m_noskillText was null");
                    return fallback;
                }

                string noSkillRendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(noSkillText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(noSkillRendered) || TextUtilities.IsPlaceholderText(noSkillRendered))
                {
                    DebugLogger.Log($"[PartnerPanel] No-skill label: m_noskillText.text unusable: {TextUtilities.DescribeUnusable(noSkillRendered)}");
                    return fallback;
                }

                return noSkillRendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] No-skill label read failed: {ex.Message}");
                return fallback;
            }
        }

        private uPartnerAttackPanelSkill GetSelectedSkillRow(
            uPartnerAttackPanelCommand command,
            int index,
            string context)
        {
            try
            {
                if (command == null)
                {
                    DebugLogger.Log($"[PartnerPanel] No-skill row ({context}): attack command was null");
                    return null;
                }

                var skillCtrl = command.m_SkillCtrl;
                if (skillCtrl == null)
                {
                    DebugLogger.Log($"[PartnerPanel] No-skill row ({context}): m_SkillCtrl was null");
                    return null;
                }

                var skills = skillCtrl.m_Skill;
                if (skills == null)
                {
                    DebugLogger.Log($"[PartnerPanel] No-skill row ({context}): m_SkillCtrl.m_Skill was null");
                    return null;
                }

                if (index < 0 || index >= skills.Length)
                {
                    DebugLogger.Log($"[PartnerPanel] No-skill row ({context}): index {index} was outside m_SkillCtrl.m_Skill");
                    return null;
                }

                var skill = skills[index];
                if (skill == null)
                    DebugLogger.Log($"[PartnerPanel] No-skill row ({context}): m_SkillCtrl.m_Skill[{index}] was null");
                return skill;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] No-skill row ({context}) read failed: {ex.Message}");
                return null;
            }
        }

        private string GetRangeLetter(int rangeIndex)
        {
            return rangeIndex switch
            {
                0 => "E",
                1 => "D",
                2 => "C",
                3 => "B",
                4 => "A",
                5 => "S",
                _ => ""
            };
        }

        private string GetTacticsContent()
        {
            var tacticsPanel = _panel?.m_Tactics;
            if (tacticsPanel == null)
                return null;

            var order = tacticsPanel.m_Order;
            if (order == null)
                return null;

            // Initialize cursor tracking
            try
            {
                _lastTacticsCursorX = order.m_selectCursorX;
                _lastTacticsCursorY = order.m_selectCursorY;
            }
            catch { }

            // Get the description of the currently selected tactic
            var description = order.m_description;
            if (description != null)
            {
                string text = description.text;
                if (!string.IsNullOrEmpty(text))
                {
                    return TextUtilities.StripRichTextTags(text);
                }
            }

            return "Select a battle tactic";
        }

        private string GetHistoryContent()
        {
            var historyPanel = _panel?.m_HistoryPanel;
            if (historyPanel == null)
                return null;

            var genealogy = historyPanel.m_Genelogy;
            if (genealogy == null)
                return null;

            // Initialize cursor tracking
            try
            {
                _lastHistoryCursorX = genealogy.m_CursorX;
                _lastHistoryCursorY = genealogy.m_CursorY;
                _lastSelectEvoAfter = genealogy.m_SelectEvoAfter;
            }
            catch { }

            var parts = new System.Collections.Generic.List<string>();

            // Get current digimon info from the info panel
            string digimonInfo = GetHistoryDigimonInfo(genealogy);
            if (!string.IsNullOrEmpty(digimonInfo))
                parts.Add(digimonInfo);

            // Get generation info
            string gen = GetHistoryFieldText(genealogy, true, false, null);
            if (!string.IsNullOrEmpty(gen))
            {
                string generationUnit = GetHistoryFieldText(genealogy, true, true, "Generation");
                parts.Add($"{generationUnit} {gen}");
            }

            // Get time spent info
            string days = GetHistoryFieldText(genealogy, false, false, null);
            if (!string.IsNullOrEmpty(days))
            {
                string dayUnit = GetHistoryFieldText(genealogy, false, true, "days");
                parts.Add($"{days} {dayUnit}");
            }

            // Get evolution count
            int historyCount = genealogy.m_HistoryCnt;
            if (historyCount > 0)
            {
                parts.Add($"{historyCount} evolutions");
            }

            return parts.Count > 0 ? string.Join(", ", parts) : "Evolution history";
        }

        private string GetHistoryFieldText(uHistoryUI genealogy, bool generation, bool unit, string fallback)
        {
            string fieldName = generation
                ? (unit ? "m_GenerationUnit" : "m_GenerationText")
                : (unit ? "m_SpendDayUnit" : "m_SpendDayText");

            try
            {
                if (genealogy == null)
                {
                    DebugLogger.Log($"[PartnerPanel] History text {fieldName}: genealogy UI was null");
                    return fallback;
                }

                UnityEngine.UI.Text textComponent;
                if (generation)
                    textComponent = unit ? genealogy.m_GenerationUnit : genealogy.m_GenerationText;
                else
                    textComponent = unit ? genealogy.m_SpendDayUnit : genealogy.m_SpendDayText;

                if (textComponent == null)
                {
                    DebugLogger.Log($"[PartnerPanel] History text: {fieldName} was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(textComponent.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[PartnerPanel] History text: {fieldName}.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] History text {fieldName} read failed: {ex.Message}");
                return fallback;
            }
        }

        private void CheckPartnerChange()
        {
            _panel = uPartnerPanel.Ref;
            if (_panel == null)
                return;

            int currentPartner = _panel.m_SelectPartner;

            if (currentPartner != _lastSelectPartner && _lastSelectPartner >= 0)
            {
                string partnerName = GetPartnerName();
                string partnerLabel = currentPartner == 0 ? "Partner 1" : "Partner 2";

                string announcement = !string.IsNullOrEmpty(partnerName) ? partnerName : partnerLabel;

                // When in a subpanel (not Top), also re-announce content
                var state = _panel.m_State;
                if (state != uPartnerPanel.State.Top && state != uPartnerPanel.State.None)
                {
                    string content = GetTabContent(state);
                    if (!string.IsNullOrEmpty(content))
                    {
                        announcement += $". {content}";
                    }
                }

                ScreenReader.Say(announcement);
                DebugLogger.Log($"[PartnerPanel] Partner changed to {currentPartner}");
                _lastSelectPartner = currentPartner;
            }
            else if (_lastSelectPartner < 0)
            {
                _lastSelectPartner = currentPartner;
            }
        }

        private void CheckTopPanelStateChange()
        {
            _panel = uPartnerPanel.Ref;
            if (_panel == null || _panel.m_State != uPartnerPanel.State.Top)
                return;

            var topPanel = _panel.m_TopPanel;
            if (topPanel == null)
                return;

            try
            {
                var currentTopState = topPanel.m_State;

                if (currentTopState != _lastTopPanelState)
                {
                    // CommandSelect → PartnerSelect: user confirmed a command, now choosing partner
                    if (currentTopState == uPartnerTopPanel.PartnerTopState.PartnerSelect)
                    {
                        string partnerName = GetPartnerName();
                        if (!string.IsNullOrEmpty(partnerName))
                        {
                            ScreenReader.Say(partnerName);
                            DebugLogger.Log($"[PartnerPanel] Entered partner select: {partnerName}");
                        }
                    }
                    // PartnerSelect → CommandSelect: user backed out to command selection
                    else if (currentTopState == uPartnerTopPanel.PartnerTopState.CommandSelect &&
                             _lastTopPanelState == uPartnerTopPanel.PartnerTopState.PartnerSelect)
                    {
                        int currentCommand = topPanel.GetSelectCommand();
                        string commandName = GetCommandName(currentCommand);
                        string announcement = AnnouncementBuilder.CursorPosition(commandName, currentCommand, TOP_COMMAND_COUNT);
                        ScreenReader.Say(announcement);
                        DebugLogger.Log($"[PartnerPanel] Returned to command select: {commandName}");
                        // Sync to prevent CheckTopCommandChange from double-announcing
                        _lastTopCommand = currentCommand;
                    }

                    _lastTopPanelState = currentTopState;
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking top panel state: {ex.Message}");
            }
        }

        private void CheckTopCommandChange()
        {
            _panel = uPartnerPanel.Ref;
            if (_panel == null || _panel.m_State != uPartnerPanel.State.Top)
                return;

            var topPanel = _panel.m_TopPanel;
            if (topPanel == null)
                return;

            try
            {
                int currentCommand = topPanel.GetSelectCommand();

                if (currentCommand != _lastTopCommand)
                {
                    string commandName = GetCommandName(currentCommand);
                    // Add position announcement
                    string announcement = AnnouncementBuilder.CursorPosition(commandName, currentCommand, TOP_COMMAND_COUNT);
                    ScreenReader.Say(announcement);
                    DebugLogger.Log($"[PartnerPanel] Command changed to {commandName}");
                }
                _lastTopCommand = currentCommand;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking command: {ex.Message}");
            }
        }

        private void CheckSubpanelCursorChange()
        {
            _panel = uPartnerPanel.Ref;
            if (_panel == null)
                return;

            var state = _panel.m_State;

            switch (state)
            {
                case uPartnerPanel.State.Attack:
                    CheckAttackCursorChange();
                    break;
                case uPartnerPanel.State.Tactics:
                    CheckTacticsCursorChange();
                    break;
                case uPartnerPanel.State.History:
                    CheckHistoryCursorChange();
                    break;
            }
        }

        private void CheckAttackCursorChange()
        {
            var attackPanel = _panel?.m_AttackPanel;
            if (attackPanel == null)
                return;

            var command = attackPanel.m_Command;
            if (command == null)
                return;

            try
            {
                // Check for attack panel state changes (Normal vs SelectSkill)
                var currentAttackState = attackPanel.m_State;
                if (currentAttackState != _lastAttackPanelState)
                {
                    if (currentAttackState == uPartnerAttackPanel.PartnerAttackState.SelectSkill)
                    {
                        // Entered skill select mode - initialize cursor tracking
                        try
                        {
                            _lastSelectSkillX = command.m_SelectSkillX;
                            _lastSelectSkillY = command.m_SelectSkillY;
                        }
                        catch { _lastSelectSkillX = 0; _lastSelectSkillY = 0; }

                        // Force caption update and read initial skill name
                        try { command.SetSelectSkillCaption(); } catch { }
                        string skillName = GetSelectSkillName(command);

                        // Check if current slot already has a skill (replacing) or is empty (assigning)
                        bool isReplacing = false;
                        try
                        {
                            int slotIndex = command.m_SelectNo;
                            var skillCtrl = command.m_SkillCtrl;
                            if (skillCtrl != null)
                            {
                                uint slotCode = skillCtrl.GetSkillCode(slotIndex);
                                isReplacing = slotCode > 0;
                            }
                        }
                        catch { }

                        string announcement = isReplacing ? "Select replacement skill" : "Select skill";
                        if (!string.IsNullOrEmpty(skillName))
                        {
                            int entryCol = _lastSelectSkillX + 1;
                            int entryRow = _lastSelectSkillY + 1;
                            announcement += $". {skillName}, row {entryRow} of 7, column {entryCol} of 9";
                        }
                        ScreenReader.Say(announcement);
                        DebugLogger.Log($"[PartnerPanel] Entered skill select mode: {skillName}");
                    }
                    else if (_lastAttackPanelState == uPartnerAttackPanel.PartnerAttackState.SelectSkill &&
                             (currentAttackState == uPartnerAttackPanel.PartnerAttackState.Nomal ||
                              currentAttackState == uPartnerAttackPanel.PartnerAttackState.NomalPrepare))
                    {
                        // Exited skill select mode back to normal - re-announce current slot
                        _lastSelectSkillX = -1;
                        _lastSelectSkillY = -1;

                        try
                        {
                            int slotIndex = command.m_SelectNo;
                            var skillCtrl = command.m_SkillCtrl;
                            int totalSlots = 4;
                            try
                            {
                                if (skillCtrl?.m_Skill != null)
                                    totalSlots = skillCtrl.m_Skill.Length;
                            }
                            catch { }

                            string fullInfo = null;
                            uPartnerAttackPanelSkill selectedSkill = GetSelectedSkillRow(command, slotIndex, "skill selection exit");
                            if (selectedSkill != null)
                            {
                                fullInfo = GetSkillFullInfo(selectedSkill);
                            }

                            string slotAnnouncement;
                            if (!string.IsNullOrEmpty(fullInfo))
                            {
                                slotAnnouncement = $"{fullInfo}, {slotIndex + 1} of {totalSlots}";
                                string desc = null;
                                var caption = command.m_Caption;
                                if (caption != null)
                                {
                                    var captionText = caption.m_CaptionText?.text;
                                    if (!string.IsNullOrEmpty(captionText))
                                        desc = TextUtilities.StripRichTextTags(captionText);
                                }
                                if (!string.IsNullOrEmpty(desc))
                                    slotAnnouncement += $". {desc}";
                            }
                            else
                            {
                                slotAnnouncement = $"{GetNoSkillText(selectedSkill)}, {slotIndex + 1} of {totalSlots}";
                            }
                            ScreenReader.Say(slotAnnouncement);
                        }
                        catch { }

                        DebugLogger.Log("[PartnerPanel] Exited skill select mode");
                    }
                    _lastAttackPanelState = currentAttackState;
                }

                // If in SelectSkill state, track cursor position changes
                if (currentAttackState == uPartnerAttackPanel.PartnerAttackState.SelectSkill)
                {
                    int curX = command.m_SelectSkillX;
                    int curY = command.m_SelectSkillY;

                    if (curX != _lastSelectSkillX || curY != _lastSelectSkillY)
                    {
                        if (_lastSelectSkillX >= 0)
                        {
                            // Force the game to update the caption for the new cursor position
                            try { command.SetSelectSkillCaption(); } catch { }

                            string currentSkillName = GetSelectSkillName(command) ?? "";
                            if (!string.IsNullOrEmpty(currentSkillName))
                            {
                                string posInfo = $"row {curY + 1} of 7, column {curX + 1} of 9";
                                ScreenReader.Say($"{currentSkillName}, {posInfo}");
                                DebugLogger.Log($"[PartnerPanel] Skill select cursor ({curX},{curY}): {currentSkillName}");
                            }
                        }
                        _lastSelectSkillX = curX;
                        _lastSelectSkillY = curY;
                    }
                    return; // Don't check normal cursor when in skill select mode
                }

                // Normal mode cursor tracking
                int currentCursor = command.m_SelectNo;

                if (currentCursor != _lastAttackCursor && _lastAttackCursor >= 0)
                {
                    // Get total slots
                    int totalSlots = 4;
                    var skillCtrl = command.m_SkillCtrl;
                    try
                    {
                        if (skillCtrl?.m_Skill != null)
                            totalSlots = skillCtrl.m_Skill.Length;
                    }
                    catch { }

                    // Get full skill info with Power/MP/Range
                    string fullInfo = null;
                    uPartnerAttackPanelSkill selectedSkill = GetSelectedSkillRow(command, currentCursor, "attack cursor");
                    if (selectedSkill != null)
                    {
                        fullInfo = GetSkillFullInfo(selectedSkill);
                    }

                    string content;
                    if (!string.IsNullOrEmpty(fullInfo))
                    {
                        content = $"{fullInfo}, {currentCursor + 1} of {totalSlots}";

                        // Add caption description
                        string description = null;
                        var caption = command.m_Caption;
                        if (caption != null)
                        {
                            var captionText = caption.m_CaptionText?.text;
                            if (!string.IsNullOrEmpty(captionText))
                                description = TextUtilities.StripRichTextTags(captionText);
                        }
                        if (!string.IsNullOrEmpty(description))
                            content += $". {description}";
                    }
                    else
                    {
                        // Check if slot has a lock message (like "Unlocked by Acquiring Third Order")
                        string lockMsg = null;
                        var caption = command.m_Caption;
                        if (caption != null)
                        {
                            var captionText = caption.m_CaptionText?.text;
                            if (!string.IsNullOrEmpty(captionText))
                                lockMsg = TextUtilities.StripRichTextTags(captionText);
                        }
                        string noSkillText = GetNoSkillText(selectedSkill);
                        if (!string.IsNullOrEmpty(lockMsg))
                            content = $"{noSkillText}, {currentCursor + 1} of {totalSlots}. {lockMsg}";
                        else
                            content = $"{noSkillText}, {currentCursor + 1} of {totalSlots}";
                    }

                    ScreenReader.Say(content);
                    DebugLogger.Log($"[PartnerPanel] Attack cursor changed to {currentCursor}: {content}");
                }
                _lastAttackCursor = currentCursor;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking attack cursor: {ex.Message}");
            }
        }

        private string GetSelectSkillName(Il2Cpp.uPartnerAttackPanelCommand command)
        {
            try
            {
                // m_SelectSkillCaption holds the selected skill details in the selection grid
                var selectSkillCaption = command?.m_SelectSkillCaption;
                if (selectSkillCaption == null) return null;

                uint skillCode = selectSkillCaption.m_SkillCode;
                if (skillCode == 0) return "Empty";

                // Read the caption description - the game shows "???" for locked/unknown skills
                // and the actual description for available ones
                string captionDesc = null;
                try
                {
                    var caption = command.m_Caption;
                    if (caption != null)
                    {
                        var captionText = caption.m_CaptionText?.text;
                        if (!string.IsNullOrEmpty(captionText))
                            captionDesc = TextUtilities.StripRichTextTags(captionText);
                    }
                }
                catch { }

                // "???" means the skill is locked/unknown
                if (string.IsNullOrEmpty(captionDesc) || captionDesc == "???")
                    return "Locked";

                var skillNameText = selectSkillCaption.m_SkillName;
                if (skillNameText == null) return null;
                string name = skillNameText.text;
                if (string.IsNullOrEmpty(name)) return null;
                name = TextUtilities.StripRichTextTags(name);

                // Check if the current digimon can use this skill
                // The attack flag is indexed by grid position in column-major order (column * 7 + row)
                bool canUse = false;
                try
                {
                    int partner = command.m_SelectPartner;
                    Il2Cpp.CBitFlag attackFlag = partner == 0 ? command.m_L_AttackFlag : command.m_R_AttackFlag;
                    if (attackFlag != null)
                    {
                        uint gridIndex = (uint)(command.m_SelectSkillX * 7 + command.m_SelectSkillY);
                        canUse = attackFlag[gridIndex];
                    }
                }
                catch { }

                if (!canUse)
                    return $"{name}, not usable. {captionDesc}";

                return $"{name}. {captionDesc}";
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting select skill name: {ex.Message}");
            }
            return null;
        }

        private void CheckTacticsCursorChange()
        {
            var tacticsPanel = _panel?.m_Tactics;
            if (tacticsPanel == null)
                return;

            var order = tacticsPanel.m_Order;
            if (order == null)
                return;

            try
            {
                int currentX = order.m_selectCursorX;
                int currentY = order.m_selectCursorY;

                if ((currentX != _lastTacticsCursorX || currentY != _lastTacticsCursorY) &&
                    _lastTacticsCursorX >= 0 && _lastTacticsCursorY >= 0)
                {
                    // Get the tactics description for the new cursor position
                    string content = GetTacticsContent();
                    if (!string.IsNullOrEmpty(content))
                    {
                        ScreenReader.Say(content);
                        DebugLogger.Log($"[PartnerPanel] Tactics cursor changed to ({currentX},{currentY}): {content}");
                    }
                }
                _lastTacticsCursorX = currentX;
                _lastTacticsCursorY = currentY;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking tactics cursor: {ex.Message}");
            }
        }

        private void CheckHistoryCursorChange()
        {
            var historyPanel = _panel?.m_HistoryPanel;
            if (historyPanel == null)
                return;

            var genealogy = historyPanel.m_Genelogy;
            if (genealogy == null)
                return;

            try
            {
                int currentX = genealogy.m_CursorX;
                int currentY = genealogy.m_CursorY;
                bool isEvoAfter = genealogy.m_SelectEvoAfter;

                bool cursorMoved = (currentX != _lastHistoryCursorX || currentY != _lastHistoryCursorY ||
                                    isEvoAfter != _lastSelectEvoAfter) &&
                                   _lastHistoryCursorX >= 0 && _lastHistoryCursorY >= 0;

                if (cursorMoved)
                {
                    string digimonInfo = GetHistoryDigimonInfo(genealogy);

                    var parts = new System.Collections.Generic.List<string>();

                    if (!string.IsNullOrEmpty(digimonInfo))
                    {
                        parts.Add(digimonInfo);
                    }

                    if (isEvoAfter)
                    {
                        // On an evolution target - show branch position and probability
                        int branch = currentY + 1;
                        int maxBranch = genealogy.m_CursorY_Max + 1;
                        if (maxBranch > 1)
                            parts.Add($"Evolution {branch} of {maxBranch}");

                        string probability = GetEvolutionProbability(genealogy);
                        if (!string.IsNullOrEmpty(probability))
                            parts.Add($"Probability {probability}");
                    }
                    else
                    {
                        // On the history timeline
                        int generation = currentX + 1;
                        int maxGen = genealogy.m_CursorX_Max + 1;
                        int branch = currentY + 1;
                        int maxBranch = genealogy.m_CursorY_Max + 1;

                        if (maxBranch > 1)
                            parts.Add($"Generation {generation} of {maxGen}, Branch {branch} of {maxBranch}");
                        else
                            parts.Add($"Generation {generation} of {maxGen}");
                    }

                    string announcement = string.Join(", ", parts);
                    ScreenReader.Say(announcement);
                    DebugLogger.Log($"[PartnerPanel] History cursor changed to ({currentX},{currentY}) evoAfter={isEvoAfter}: {digimonInfo}");
                }
                _lastHistoryCursorX = currentX;
                _lastHistoryCursorY = currentY;
                _lastSelectEvoAfter = isEvoAfter;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking history cursor: {ex.Message}");
            }
        }

        private bool IsValidHistoryPosition(Il2Cpp.uHistoryUI genealogy, out string name)
        {
            name = null;
            try
            {
                int cursorX = genealogy.m_CursorX;
                int historyCnt = genealogy.m_HistoryCnt;

                // Only positions 0..historyCnt-1 are valid (includes current digimon at historyCnt-1)
                // Positions >= historyCnt are future/unknown slots
                var history = genealogy.m_History;
                if (history != null && cursorX >= 0 && cursorX < historyCnt && cursorX < history.Length)
                {
                    uint digimonId = history[cursorX].m_DigimonID;
                    if (digimonId > 0)
                    {
                        var param = ParameterDigimonData.GetParam(digimonId);
                        if (param != null)
                        {
                            name = param.GetDefaultName();
                            return true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error checking history position: {ex.Message}");
            }
            return false;
        }

        private string GetHistoryDigimonInfo(Il2Cpp.uHistoryUI genealogy)
        {
            try
            {
                var genelogyInfo = genealogy?.m_GenelogyInfo;

                // Check if the game itself considers this position unknown
                try
                {
                    if (genelogyInfo?.m_Unknown != null && genelogyInfo.m_Unknown.activeInHierarchy)
                        return "Unknown";
                }
                catch { }

                bool isEvoAfter = genealogy.m_SelectEvoAfter;

                if (isEvoAfter)
                {
                    // On an evolution target - read from the Evo info fields
                    return GetEvoAfterDigimonInfo(genelogyInfo);
                }
                else
                {
                    // On the history timeline - validate position and read info
                    if (!IsValidHistoryPosition(genealogy, out string digimonName))
                        return "Unknown";

                    return GetHistoryPositionInfo(genelogyInfo, digimonName);
                }
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting history digimon info: {ex.Message}");
                return null;
            }
        }

        private string GetHistoryPositionInfo(Il2Cpp.uGenelogyInformationUI genelogyInfo, string digimonName)
        {
            var parts = new System.Collections.Generic.List<string>();

            if (!string.IsNullOrEmpty(digimonName))
                parts.Add(digimonName);

            if (genelogyInfo != null)
            {
                string nature = ReadTextSafe(genelogyInfo.m_Nature);
                if (!string.IsNullOrEmpty(nature))
                    parts.Add($"{GetGenealogyTitle(genelogyInfo, false, true, "Nature")} {nature}");

                string property = ReadTextSafe(genelogyInfo.m_Property);
                if (!string.IsNullOrEmpty(property))
                    parts.Add($"{GetGenealogyTitle(genelogyInfo, false, false, "Attribute")} {property}");

                string desc = ReadTextSafe(genelogyInfo.m_Description);
                if (!string.IsNullOrEmpty(desc))
                    parts.Add(desc);
            }

            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }

        private string GetEvoAfterDigimonInfo(Il2Cpp.uGenelogyInformationUI genelogyInfo)
        {
            var parts = new System.Collections.Generic.List<string>();

            if (genelogyInfo != null)
            {
                // Evolution target name
                string name = ReadTextSafe(genelogyInfo.m_DigimonName_Evo);
                if (!string.IsNullOrEmpty(name))
                    parts.Add(name);

                // Nature and attribute for the evo target
                string nature = ReadTextSafe(genelogyInfo.m_Nature_Evo);
                if (!string.IsNullOrEmpty(nature))
                    parts.Add($"{GetGenealogyTitle(genelogyInfo, true, true, "Nature")} {nature}");

                string property = ReadTextSafe(genelogyInfo.m_Property_Evo);
                if (!string.IsNullOrEmpty(property))
                    parts.Add($"{GetGenealogyTitle(genelogyInfo, true, false, "Attribute")} {property}");

                // Description (shared field)
                string desc = ReadTextSafe(genelogyInfo.m_Description);
                if (!string.IsNullOrEmpty(desc))
                    parts.Add(desc);

                // Evolution requirements
                string conditions = GetEvolutionConditions(genelogyInfo);
                if (!string.IsNullOrEmpty(conditions))
                    parts.Add(conditions);
            }

            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }

        private string GetGenealogyTitle(
            uGenelogyInformationUI genelogyInfo,
            bool evolution,
            bool nature,
            string fallback)
        {
            string fieldName = evolution
                ? (nature ? "m_NatureTitle_Evo" : "m_PropertyTitle_Evo")
                : (nature ? "m_NatureTitle" : "m_PropertyTitle");

            try
            {
                if (genelogyInfo == null)
                {
                    DebugLogger.Log($"[PartnerPanel] Genealogy label {fieldName}: m_GenelogyInfo was null");
                    return fallback;
                }

                UnityEngine.UI.Text title;
                if (evolution)
                    title = nature ? genelogyInfo.m_NatureTitle_Evo : genelogyInfo.m_PropertyTitle_Evo;
                else
                    title = nature ? genelogyInfo.m_NatureTitle : genelogyInfo.m_PropertyTitle;

                if (title == null)
                {
                    DebugLogger.Log($"[PartnerPanel] Genealogy label: {fieldName} was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(title.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[PartnerPanel] Genealogy label: {fieldName}.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Genealogy label {fieldName} read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetEvolutionConditions(Il2Cpp.uGenelogyInformationUI genelogyInfo)
        {
            try
            {
                var titles = genelogyInfo.m_ConditionsTitleText;
                var values = genelogyInfo.m_ConditionsValueText;
                var conditionObjects = genelogyInfo.m_ConditionsObject;
                var clearObjects = genelogyInfo.m_ClearObjects;

                if (titles == null || values == null || conditionObjects == null)
                    return null;

                var conditions = new System.Collections.Generic.List<string>();
                int count = System.Math.Min(titles.Length, values.Length);
                count = System.Math.Min(count, conditionObjects.Length);

                for (int i = 0; i < count; i++)
                {
                    // Only read visible conditions
                    if (conditionObjects[i] == null || !conditionObjects[i].activeInHierarchy)
                        continue;

                    string title = ReadTextSafe(titles[i]);
                    string value = ReadTextSafe(values[i]);

                    if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(value))
                        continue;

                    bool cleared = clearObjects != null && i < clearObjects.Length &&
                                   clearObjects[i] != null && clearObjects[i].activeInHierarchy;

                    string status = cleared ? "met" : "not met";
                    conditions.Add($"{title} {value} ({status})");
                }

                return conditions.Count > 0 ? "Requirements: " + string.Join(", ", conditions) : null;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error reading evolution conditions: {ex.Message}");
                return null;
            }
        }

        private string GetEvolutionProbability(Il2Cpp.uHistoryUI genealogy)
        {
            try
            {
                if (genealogy.m_Fix != null && genealogy.m_Fix.activeInHierarchy)
                    return "Guaranteed";
                if (genealogy.m_High != null && genealogy.m_High.activeInHierarchy)
                    return "High";
                if (genealogy.m_Mid != null && genealogy.m_Mid.activeInHierarchy)
                    return "Medium";
                if (genealogy.m_Low != null && genealogy.m_Low.activeInHierarchy)
                    return "Low";
            }
            catch { }
            return null;
        }

        private string ReadTextSafe(UnityEngine.UI.Text textComponent)
        {
            try
            {
                if (textComponent == null) return null;
                string text = textComponent.text;
                if (string.IsNullOrEmpty(text) || text.Contains("ランゲージ"))
                    return null;
                return TextUtilities.StripRichTextTags(text);
            }
            catch { return null; }
        }

        private string GetTabName(uPartnerPanel.State state)
        {
            return state switch
            {
                uPartnerPanel.State.Top => "Overview",
                uPartnerPanel.State.Status => GetCommandName(0),
                uPartnerPanel.State.Attack => GetCommandName(1),
                uPartnerPanel.State.Tactics => GetCommandName(2),
                uPartnerPanel.State.History => GetCommandName(3),
                _ => GetPanelTitle()
            };
        }

        private string GetCommandName(int commandIndex)
        {
            string fallback = commandIndex switch
            {
                0 => "Status",
                1 => "Moves",
                2 => "Tactics",
                3 => "History",
                _ => AnnouncementBuilder.FallbackItem("Option", commandIndex)
            };

            if (commandIndex < 0 || commandIndex >= TOP_COMMAND_COUNT)
            {
                DebugLogger.Log($"[PartnerPanel] Top command label: index {commandIndex} has no rendered command field");
                return fallback;
            }

            try
            {
                if (_panel == null)
                {
                    DebugLogger.Log($"[PartnerPanel] Top command label {commandIndex}: partner panel was null");
                    return fallback;
                }

                var topPanel = _panel.m_TopPanel;
                if (topPanel == null)
                {
                    DebugLogger.Log($"[PartnerPanel] Top command label {commandIndex}: m_TopPanel was null");
                    return fallback;
                }

                UnityEngine.UI.Text commandText;
                string fieldName;
                switch (commandIndex)
                {
                    case 0:
                        commandText = topPanel.m_statusLangText;
                        fieldName = "m_statusLangText";
                        break;
                    case 1:
                        commandText = topPanel.m_attackLangText;
                        fieldName = "m_attackLangText";
                        break;
                    case 2:
                        commandText = topPanel.m_tacticsLangText;
                        fieldName = "m_tacticsLangText";
                        break;
                    default:
                        commandText = topPanel.m_historyLangText;
                        fieldName = "m_historyLangText";
                        break;
                }

                if (commandText == null)
                {
                    DebugLogger.Log($"[PartnerPanel] Top command label {commandIndex}: {fieldName} was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(commandText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[PartnerPanel] Top command label {commandIndex}: {fieldName}.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Top command label {commandIndex} read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetPanelTitle()
        {
            const string fallback = "Partner";

            try
            {
                if (_panel == null)
                {
                    DebugLogger.Log("[PartnerPanel] Panel title: partner panel was null");
                    return fallback;
                }

                var topPanel = _panel.m_TopPanel;
                if (topPanel == null)
                {
                    DebugLogger.Log("[PartnerPanel] Panel title: m_TopPanel was null");
                    return fallback;
                }

                var headLine = topPanel.m_HeadLine;
                if (headLine == null)
                {
                    DebugLogger.Log("[PartnerPanel] Panel title: m_TopPanel.m_HeadLine was null");
                    return fallback;
                }

                var titleText = headLine.m_Text;
                if (titleText == null)
                {
                    DebugLogger.Log("[PartnerPanel] Panel title: m_TopPanel.m_HeadLine.m_Text was null");
                    return fallback;
                }

                string rendered = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(titleText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(rendered) || TextUtilities.IsPlaceholderText(rendered))
                {
                    DebugLogger.Log($"[PartnerPanel] Panel title: m_TopPanel.m_HeadLine.m_Text.text unusable: {TextUtilities.DescribeUnusable(rendered)}");
                    return fallback;
                }

                return rendered;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Panel title read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetPartnerName()
        {
            try
            {
                // m_SelectPartner index is inverted relative to GetPartnerCtrl
                int partner = _panel?.m_SelectPartner ?? 0;
                int partnerCtrlIndex = 1 - partner;
                var partnerCtrl = MainGameManager.GetPartnerCtrl(partnerCtrlIndex);
                if (partnerCtrl != null)
                {
                    var commonData = partnerCtrl.gameData?.m_commonData;
                    if (commonData != null)
                    {
                        string name = commonData.m_name;
                        if (!string.IsNullOrEmpty(name) && !name.Contains("ランゲージ"))
                        {
                            return name;
                        }
                    }
                }

                // Fallback to partner number
                return partner == 0 ? "Partner 1" : "Partner 2";
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[PartnerPanel] Error getting partner name: {ex.Message}");
                return "";
            }
        }

        public void AnnounceStatus()
        {
            if (!IsOpen())
                return;

            _panel = uPartnerPanel.Ref;
            if (_panel == null)
                return;

            var state = _panel.m_State;
            string tabName = GetTabName(state);
            string partnerName = GetPartnerName();

            string announcement = $"{GetPanelTitle()}, {tabName}";
            if (!string.IsNullOrEmpty(partnerName))
            {
                announcement += $". {partnerName}";
            }

            ScreenReader.Say(announcement);
        }
    }
}
