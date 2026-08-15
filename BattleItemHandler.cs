using Il2Cpp;
using UnityEngine;

namespace DigimonNOAccess
{
    /// <summary>
    /// Handles battle item menu accessibility.
    /// Announces selected items and target selection.
    /// </summary>
    public class BattleItemHandler : IAccessibilityHandler
    {
        public int Priority => 82;

        /// <summary>
        /// IAccessibilityHandler.IsOpen() - delegates to IsActive().
        /// </summary>
        public bool IsOpen() => IsActive();

        public void AnnounceStatus()
        {
            ScreenReader.Say(GetHeadlineText("Battle items"));
        }

        private uBattlePanelItemBox _cachedItemBox;
        private int _lastSelectNo = -1;
        private bool _wasActive = false;
        private bool _wasSelectingTarget = false;
        private MainGameManager.ORDER_UNIT _lastTarget;

        public void Update()
        {
            // Check if battle is active first
            var battlePanel = uBattlePanel.m_instance;
            if (battlePanel == null || !battlePanel.m_enabled)
            {
                ResetState();
                return;
            }

            // Get item box
            var itemBox = battlePanel.m_itemBox;
            if (itemBox == null || !itemBox.gameObject.activeInHierarchy || !itemBox.m_isVisible)
            {
                if (_wasActive)
                {
                    ResetState();
                }
                return;
            }

            _cachedItemBox = itemBox;

            // Panel just opened
            if (!_wasActive)
            {
                _wasActive = true;
                _lastSelectNo = itemBox.m_selectNo;
                _wasSelectingTarget = itemBox.m_isSelectTarget;
                _lastTarget = itemBox.m_target;

                if (_wasSelectingTarget)
                {
                    AnnounceTargetSelection();
                }
                else
                {
                    AnnounceMenuItem();
                    AnnounceCurrentItem(true);
                }
                return;
            }

            // Check if we just entered target selection mode
            if (itemBox.m_isSelectTarget && !_wasSelectingTarget)
            {
                _wasSelectingTarget = true;
                _lastTarget = itemBox.m_target;
                AnnounceTargetSelection();
                return;
            }

            // Check if we just exited target selection mode
            if (!itemBox.m_isSelectTarget && _wasSelectingTarget)
            {
                _wasSelectingTarget = false;
                AnnounceCurrentItem(false);
                return;
            }

            // In target selection mode - check for target change
            if (itemBox.m_isSelectTarget)
            {
                if (itemBox.m_target != _lastTarget)
                {
                    _lastTarget = itemBox.m_target;
                    AnnounceTargetSelection();
                }
                return;
            }

            // In item selection mode - check for cursor change. Also watch m_target
            // here, not just inside the m_isSelectTarget branch above: the quick
            // target-cycle input (Q/E) changes m_target while still browsing the
            // item list, without ever setting m_isSelectTarget, so a target switch
            // there would otherwise go unannounced.
            if (itemBox.m_selectNo != _lastSelectNo)
            {
                _lastSelectNo = itemBox.m_selectNo;
                _lastTarget = itemBox.m_target;
                AnnounceCurrentItem(false);
            }
            else if (itemBox.m_target != _lastTarget)
            {
                _lastTarget = itemBox.m_target;
                AnnounceTargetSelection();
            }
        }

        private void ResetState()
        {
            _cachedItemBox = null;
            _lastSelectNo = -1;
            _wasActive = false;
            _wasSelectingTarget = false;
        }

        private void AnnounceMenuItem()
        {
            ScreenReader.Say(GetHeadlineText("Battle Items"));
        }

        private void AnnounceCurrentItem(bool includePosition)
        {
            if (_cachedItemBox == null)
                return;

            string itemName = GetSelectedItemName();
            int cursor = _cachedItemBox.m_selectNo;

            if (includePosition)
            {
                ScreenReader.Say($"{itemName}, item {cursor + 1}");
            }
            else
            {
                ScreenReader.Say(itemName);
            }
        }

        private void AnnounceTargetSelection()
        {
            if (_cachedItemBox == null)
                return;

            var target = _cachedItemBox.m_target;
            string targetName = GetTargetName(target);
            string status = GetTargetStatus(target);

            string message = $"{GetCaptionText("Select target")}: {targetName}";
            if (!string.IsNullOrEmpty(status))
                message += $", {status}";

            ScreenReader.Say(message);
        }

        /// <summary>
        /// HP/MP for the item's current target, read from the battle HUD panel -
        /// same source BattleHudHandler uses for the F3/F4 partner status keys.
        /// </summary>
        private string GetTargetStatus(MainGameManager.ORDER_UNIT target)
        {
            switch (target)
            {
                case MainGameManager.ORDER_UNIT.Partner00:
                    return GetSinglePartnerStatus(0);
                case MainGameManager.ORDER_UNIT.Partner01:
                    return GetSinglePartnerStatus(1);
                case MainGameManager.ORDER_UNIT.PartnerAll:
                    string p0 = GetSinglePartnerStatus(0);
                    string p1 = GetSinglePartnerStatus(1);
                    if (p0 != null && p1 != null)
                        return $"{p0}; {p1}";
                    return p0 ?? p1;
                default:
                    return null;
            }
        }

        private string GetSinglePartnerStatus(int partnerIndex)
        {
            try
            {
                var panels = uBattlePanel.m_instance?.m_digimon;
                if (panels == null || partnerIndex < 0 || partnerIndex >= panels.Length)
                    return null;

                var panel = panels[partnerIndex];
                if (panel == null)
                    return null;

                string name = MainGameManager.GetPartnerCtrl(partnerIndex)?.Name
                              ?? PartnerUtilities.GetPartnerLabel(partnerIndex);
                string hpText = panel.m_hpText?.text ?? panel.m_now_hp.ToString();
                string mpText = panel.m_mpText?.text ?? panel.m_now_mp.ToString();

                return $"{name}, HP {hpText}, MP {mpText}";
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[BattleItemHandler] Error reading target status for partner {partnerIndex}: {ex.Message}");
                return null;
            }
        }

        private string GetHeadlineText(string fallback)
        {
            try
            {
                if (_cachedItemBox == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Headline: cached item box was null");
                    return fallback;
                }

                var headlineText = _cachedItemBox.m_MainHeadLineText;
                if (headlineText == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Headline: m_MainHeadLineText was null");
                    return fallback;
                }

                string headline = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(headlineText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(headline) || TextUtilities.IsPlaceholderText(headline))
                {
                    DebugLogger.Log($"[BattleItemHandler] Headline: m_MainHeadLineText.text unusable: {TextUtilities.DescribeUnusable(headline)}");
                    return fallback;
                }

                return headline;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[BattleItemHandler] Headline read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetSelectedItemName()
        {
            const string fallback = "Unknown Item";

            try
            {
                if (_cachedItemBox == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Item name: cached item box was null");
                    return fallback;
                }

                var itemParam = _cachedItemBox.GetSelectItemParam();
                if (itemParam != null)
                {
                    string itemName = TextUtilities.StripRichTextTags(itemParam.GetName())?.Trim();
                    if (!string.IsNullOrWhiteSpace(itemName))
                        return itemName;

                    DebugLogger.Log("[BattleItemHandler] Item name: ParameterItemData.GetName returned empty");
                }
                else
                {
                    DebugLogger.Log("[BattleItemHandler] Item name: GetSelectItemParam returned null");
                }

                int logicalIndex = _cachedItemBox.m_selectNo;
                var itemParts = _cachedItemBox.GetSelectItemParts(logicalIndex);
                if (itemParts == null)
                {
                    DebugLogger.Log($"[BattleItemHandler] Item name: GetSelectItemParts({logicalIndex}) returned null");
                    return fallback;
                }

                var nameText = itemParts.m_name;
                if (nameText == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Item name: selected uItemParts.m_name was null");
                    return fallback;
                }

                string renderedName = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(nameText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(renderedName) || TextUtilities.IsPlaceholderText(renderedName))
                {
                    DebugLogger.Log($"[BattleItemHandler] Item name: selected uItemParts.m_name.text unusable: {TextUtilities.DescribeUnusable(renderedName)}");
                    return fallback;
                }

                return renderedName;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[BattleItemHandler] Item name read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetCaptionText(string fallback)
        {
            try
            {
                if (_cachedItemBox == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Target caption: cached item box was null");
                    return fallback;
                }

                var captionText = _cachedItemBox.m_CaptionText;
                if (captionText == null)
                {
                    DebugLogger.Log("[BattleItemHandler] Target caption: m_CaptionText was null");
                    return fallback;
                }

                string caption = TextUtilities.StripRichTextTags(ButtonHintCache.Filter(captionText.text))?.Trim();
                if (string.IsNullOrWhiteSpace(caption) || TextUtilities.IsPlaceholderText(caption))
                {
                    DebugLogger.Log($"[BattleItemHandler] Target caption: m_CaptionText.text unusable: {TextUtilities.DescribeUnusable(caption)}");
                    return fallback;
                }

                return caption;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log($"[BattleItemHandler] Target caption read failed: {ex.Message}");
                return fallback;
            }
        }

        private string GetTargetName(MainGameManager.ORDER_UNIT target)
        {
            return target switch
            {
                MainGameManager.ORDER_UNIT.Partner00 => "Partner 1",
                MainGameManager.ORDER_UNIT.Partner01 => "Partner 2",
                MainGameManager.ORDER_UNIT.PartnerAll => "Both Partners",
                MainGameManager.ORDER_UNIT.Non => "No Target",
                _ => "Unknown"
            };
        }

        public bool IsActive()
        {
            return _wasActive && _cachedItemBox != null;
        }
    }
}
