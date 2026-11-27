using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Tiện ích nội bộ dùng chung cho nhóm View Trang bị:
/// tải Prefab/Font mặc định, gán lưới ItemEquipment theo kiểu object-pooling, định dạng 11 chỉ số và tạo UI fallback.
/// </summary>
internal static class EquipmentUiHelper
{
    public static GameObject ResolveItemEquipmentPrefab(GameObject current)
    {
        if (current != null) return current;
        current = Resources.Load<GameObject>("Prefabs/UI/ItemEquipment");
#if UNITY_EDITOR
        if (current == null)
        {
            current = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/ItemEquipment.prefab");
        }
#endif
        return current;
    }

    public static TMP_FontAsset ResolveFallbackFont(Transform root, TMP_FontAsset cached = null)
    {
        if (cached != null) return cached;
        if (root == null) return null;
        var existingTmp = root.GetComponentInChildren<TextMeshProUGUI>(true);
        return existingTmp != null ? existingTmp.font : null;
    }

    /// <summary>
    /// Điền danh sách trang bị vào ScrollView Content bằng tái sử dụng slot hiện có.
    /// </summary>
    public static int PopulateEquipmentGrid(
        RectTransform content,
        GameObject itemPrefab,
        List<EquipmentDisplayData> items,
        string selectedEquipUid,
        List<EquipmentSlotItemView> spawnedBuffer,
        Action<EquipmentDisplayData> onSelect)
    {
        if (content == null || itemPrefab == null) return 0;

        var existing = new List<EquipmentSlotItemView>();
        for (int i = 0; i < content.childCount; i++)
        {
            var child = content.GetChild(i);
            bool isForeignTemplate = child.gameObject == itemPrefab ||
                                     child.gameObject.name.Equals("Item", StringComparison.Ordinal);
            if (isForeignTemplate)
            {
                child.gameObject.SetActive(false);
                continue;
            }
            var slotView = child.GetComponent<EquipmentSlotItemView>() ?? child.gameObject.AddComponent<EquipmentSlotItemView>();
            existing.Add(slotView);
        }

        if (spawnedBuffer != null) spawnedBuffer.Clear();

        int count = items != null ? items.Count : 0;
        for (int i = 0; i < count; i++)
        {
            var eq = items[i];
            if (eq == null) continue;

            EquipmentSlotItemView slotView;
            if (i < existing.Count)
            {
                slotView = existing[i];
            }
            else
            {
                var go = UnityEngine.Object.Instantiate(itemPrefab, content);
                go.transform.localScale = Vector3.one;
                slotView = go.GetComponent<EquipmentSlotItemView>() ?? go.AddComponent<EquipmentSlotItemView>();
            }

            slotView.gameObject.SetActive(true);
            slotView.name = $"Equip_{eq.Slot}_{eq.EquipUid}";
            bool isSel = !string.IsNullOrEmpty(selectedEquipUid) && eq.EquipUid == selectedEquipUid;
            slotView.Bind(eq, onSelect, isSel);
            if (spawnedBuffer != null) spawnedBuffer.Add(slotView);
        }

        for (int i = count; i < existing.Count; i++)
        {
            existing[i].gameObject.SetActive(false);
        }

        return count;
    }

    /// <summary>
    /// Định dạng bảng 11 chỉ số cho Popup Chi Tiết (so với đồ đang mặc) hoặc Trang Cường Hóa (hiện tại -> cấp kế tiếp).
    /// </summary>
    public static string FormatStatsComparison(
        EquipmentStatBonus current,
        EquipmentStatBonus other,
        bool isEnhancePreview,
        bool showDeltaOrAfter)
    {
        var sb = new StringBuilder(256);

        void AppendStat(string label, float val, float rhs, bool isPct)
        {
            float diff = isEnhancePreview ? (rhs - val) : rhs;
            if (val <= 0f && (!showDeltaOrAfter || Math.Abs(diff) < 0.001f)) return;

            string fmt = isPct ? "0.##" : "N0";
            string unit = isPct ? "%" : "";
            sb.Append($"<b>{label}:</b> +{val.ToString(fmt)}{unit}");

            if (showDeltaOrAfter)
            {
                if (isEnhancePreview && rhs > val + 0.001f)
                {
                    float gain = rhs - val;
                    sb.Append($"  <color=#8CD6FF>→ +{rhs.ToString(fmt)}{unit}</color> <color=#6BFF8D>(+{gain.ToString(fmt)}{unit})</color>");
                }
                else if (!isEnhancePreview && Math.Abs(rhs) >= 0.01f)
                {
                    string color = rhs > 0 ? "#6BFF8D" : "#FF6B6B";
                    string sign = rhs > 0 ? "+" : "";
                    sb.Append($"  <color={color}>[{sign}{rhs.ToString(fmt)}{unit}]</color>");
                }
            }

            sb.AppendLine();
        }

        AppendStat("HP", current.Hp, other.Hp, false);
        AppendStat("HP%", current.HpPercent, other.HpPercent, true);
        AppendStat("ATK", current.Atk, other.Atk, false);
        AppendStat("ATK%", current.AtkPercent, other.AtkPercent, true);
        AppendStat("DEF", current.Def, other.Def, false);
        AppendStat("DEF%", current.DefPercent, other.DefPercent, true);
        AppendStat("Speed", current.Speed, other.Speed, false);
        AppendStat("Crit Rate", current.CritRate, other.CritRate, true);
        AppendStat("Crit Damage", current.CritDamage, other.CritDamage, true);
        AppendStat("Né tránh", current.DodgeRate, other.DodgeRate, true);
        AppendStat("Đỡ đòn", current.ParryRate, other.ParryRate, true);

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Tạo chuỗi thông tin đầy đủ (phẩm chất, ô, cấp cường hóa, chủ sở hữu, chỉ số chính & dòng phụ) cho popup/panel chi tiết.
    /// </summary>
    public static string BuildDetailMetaAndStatsText(EquipmentDisplayData item, bool includeDescription = false)
    {
        if (item == null) return string.Empty;

        string slotName = EquipSlotUtil.GetDisplayName(item.Slot);
        string owner = item.IsEquipped ? $"Đang mặc: {item.EquippedHeroName}" : "Trong kho";
        string locked = item.IsLocked ? " | Đã khóa" : "";

        var sb = new StringBuilder(256);
        sb.AppendLine($"{item.RarityName} • {slotName} • +{item.EnhanceLevel}/{item.MaxEnhanceLevel} | {owner}{locked}");

        if (item.IsDynamic)
        {
            var mainType = item.MainStat.TypeEnum;
            sb.AppendLine();
            sb.AppendLine($"<color=#FFD166><b>Chính:</b> {EquipStatUtil.GetDisplayName(mainType)} {EquipStatUtil.FormatValue(mainType, item.MainStatEffectiveValue)}</color>");

            if (item.SubStats != null && item.SubStats.Count > 0)
            {
                sb.AppendLine("<b>Phụ:</b>");
                foreach (var sub in item.SubStats)
                {
                    if (sub == null) continue;
                    var st = sub.TypeEnum;
                    string buffTag = sub.UpgradeCount > 0 ? $" <color=#FFD166>[+{sub.UpgradeCount}]</color>" : "";
                    sb.AppendLine($"• {EquipStatUtil.GetDisplayName(st)}: {EquipStatUtil.FormatValue(st, sub.Value)}{buffTag}");
                }
            }
            else
            {
                sb.AppendLine("<color=#A8B0C2>Phụ: Không có</color>");
            }
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine(item.FormatStatsSummary());
        }

        if (includeDescription && !string.IsNullOrWhiteSpace(item.Description))
        {
            sb.AppendLine();
            sb.Append($"<color=#B8C4D0>{item.Description}</color>");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Tính toán chỉ số thực tế (có/không trang bị), lực chiến và định dạng nội dung chi tiết sức mạnh tướng.
    /// Dùng chung cho PanelEquipment và PaneHeroHUD.
    /// </summary>
    public static string BuildHeroPowerDetailText(HeroDisplayData hero, float fontScale = 1f)
    {
        if (hero == null) return "Chưa chọn tướng.";

        UserHeroData userHero = hero.HeroData;
        HeroStats config = hero.ConfigStats;
        if (config == null && PlayerDataManager.Instance != null)
        {
            config = PlayerDataManager.Instance.ResolveHeroStats(hero.HeroId);
        }

        HeroRuntimeStats totalStats = null;
        HeroRuntimeStats baseStatsNoEquip = null;
        long totalCp = hero.CombatPower;
        long baseCpNoEquip = hero.CombatPower;

        if (config != null)
        {
            UserHeroData heroWithEquip = userHero ?? new UserHeroData(hero.HeroId, hero.Level, hero.Star, 0, hero.Quality);
            UserHeroData heroNoEquip = new UserHeroData(
                heroWithEquip.HeroId,
                heroWithEquip.Level,
                heroWithEquip.Star,
                0,
                heroWithEquip.Quality)
            {
                SkillLvs = heroWithEquip.SkillLvs != null
                    ? new List<int>(heroWithEquip.SkillLvs)
                    : new List<int> { 1, 1, 1 }
            };

            totalStats = HeroStatService.CreateRuntimeStats(config, heroWithEquip);
            baseStatsNoEquip = HeroStatService.CreateRuntimeStats(config, heroNoEquip);

            if (PlayerDataManager.Instance != null)
            {
                totalCp = PlayerDataManager.Instance.CalculateHeroCombatPower(
                    heroWithEquip,
                    totalStats.MaxHp,
                    totalStats.Atk,
                    totalStats.Def,
                    totalStats.Speed,
                    totalStats.CritRate,
                    totalStats.CritDamage);
                baseCpNoEquip = PlayerDataManager.Instance.CalculateHeroCombatPower(
                    heroNoEquip,
                    baseStatsNoEquip.MaxHp,
                    baseStatsNoEquip.Atk,
                    baseStatsNoEquip.Def,
                    baseStatsNoEquip.Speed,
                    baseStatsNoEquip.CritRate,
                    baseStatsNoEquip.CritDamage);
            }
            else
            {
                baseCpNoEquip = (long)(baseStatsNoEquip.MaxHp * 0.2f +
                                       baseStatsNoEquip.Atk * 5f +
                                       baseStatsNoEquip.Def * 3f +
                                       baseStatsNoEquip.Speed * 15f);
            }
        }

        var equippedSlots = EquipmentService.Instance.GetHeroEquippedSlots(hero.HeroId);
        EquipmentStatBonus equipBonus = EquipmentService.Instance.GetHeroTotalBonus(hero.HeroId);
        int equippedCount = equippedSlots != null ? equippedSlots.Count : 0;

        return BuildHeroPowerDetailText(
            hero,
            totalStats,
            baseStatsNoEquip,
            equipBonus,
            totalCp,
            baseCpNoEquip,
            equippedCount,
            fontScale);
    }

    /// <summary>
    /// Tạo nội dung chi tiết lực chiến và chỉ số chiến đấu của tướng (kèm phần cộng từ trang bị đang mặc).
    /// </summary>
    public static string BuildHeroPowerDetailText(
        HeroDisplayData hero,
        HeroRuntimeStats totalStats,
        HeroRuntimeStats baseStatsWithoutEquip,
        EquipmentStatBonus equipBonus,
        long totalCp,
        long baseCpWithoutEquip,
        int equippedCount,
        float fontScale = 1f)
    {
        if (hero == null) return "Chưa chọn tướng.";

        int Sz(int basePt) => Mathf.Max(14, Mathf.RoundToInt(basePt * fontScale));
        int szCp = Sz(42);
        int szSub = Sz(30);
        int szGap = Sz(16);
        int szHeader = Sz(36);
        int szStat = Sz(35);
        int szEquipHdr = Sz(33);
        int szDelta = Sz(34);

        var sb = new StringBuilder(512);
        long cpDelta = Math.Max(0L, totalCp - baseCpWithoutEquip);
        string cpDeltaTag = cpDelta > 0 ? $" <size={szDelta}><color=#6BFF8D>(+{cpDelta:N0})</color></size>" : "";
        sb.AppendLine($"<size={szCp}><color=#FFD166><b>Lực chiến:</b> {totalCp:N0}</color>{cpDeltaTag}</size>");
        sb.AppendLine($"<size={szSub}><color=#B8C4D0>Lv.{hero.Level}/{hero.MaxLevel}  •  {hero.QualityName}  •  {hero.Star}/5 Sao  •  {hero.Role}</color></size>");

        if (totalStats != null)
        {
            sb.AppendLine($"<size={szGap}> </size>");
            sb.AppendLine($"<size={szHeader}><color=#FFD166><b>CHỈ SỐ CHIẾN ĐẤU</b></color></size>");

            void AppendIntStat(string label, float totalVal, float baseVal)
            {
                int t = Mathf.RoundToInt(totalVal);
                int b = baseStatsWithoutEquip != null ? Mathf.RoundToInt(baseVal) : t;
                int diff = t - b;
                string diffTag = diff > 0
                    ? $"  <color=#6BFF8D>(+{diff:N0})</color>"
                    : (diff < 0 ? $"  <color=#FF6B6B>({diff:N0})</color>" : "");
                sb.AppendLine($"<size={szStat}><b>{label}:</b> {t:N0}{diffTag}</size>");
            }

            void AppendFloatStat(string label, float totalVal, float baseVal, string unit = "")
            {
                float diff = baseStatsWithoutEquip != null ? (totalVal - baseVal) : 0f;
                string diffTag = diff > 0.005f
                    ? $"  <color=#6BFF8D>(+{diff:0.##}{unit})</color>"
                    : (diff < -0.005f ? $"  <color=#FF6B6B>({diff:0.##}{unit})</color>" : "");
                sb.AppendLine($"<size={szStat}><b>{label}:</b> {totalVal:0.##}{unit}{diffTag}</size>");
            }

            AppendIntStat("Sinh lực (HP)", totalStats.MaxHp, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.MaxHp : totalStats.MaxHp);
            AppendIntStat("Tấn công (ATK)", totalStats.Atk, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.Atk : totalStats.Atk);
            AppendIntStat("Phòng thủ (DEF)", totalStats.Def, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.Def : totalStats.Def);
            AppendFloatStat("Tốc độ (SPD)", totalStats.Speed, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.Speed : totalStats.Speed);
            AppendFloatStat("Tỷ lệ bạo kích", totalStats.CritRate, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.CritRate : totalStats.CritRate, "%");
            AppendFloatStat("ST bạo kích", totalStats.CritDamage, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.CritDamage : totalStats.CritDamage, "%");
            AppendFloatStat("Né tránh", totalStats.DodgeRate, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.DodgeRate : totalStats.DodgeRate, "%");
            AppendFloatStat("Đỡ đòn", totalStats.ParryRate, baseStatsWithoutEquip != null ? baseStatsWithoutEquip.ParryRate : totalStats.ParryRate, "%");
            sb.AppendLine($"<size={szStat}><b>Nộ tối đa:</b> {totalStats.MaxRage:0.#}</size>");
        }

        sb.AppendLine($"<size={szGap}> </size>");
        sb.AppendLine($"<size={szEquipHdr}><color=#8CD6FF><b>TRANG BỊ ĐANG MẶC ({equippedCount}/6)</b></color></size>");

        var bonusParts = new List<string>(11);
        void AddBonusPart(string label, float val, bool isInt, bool isPct)
        {
            if (Mathf.Abs(val) < 0.005f) return;
            string num = isInt ? Mathf.RoundToInt(val).ToString("N0") : val.ToString("0.##");
            string unit = isPct ? "%" : "";
            string sign = val > 0 ? "+" : "";
            bonusParts.Add($"{label} {sign}{num}{unit}");
        }

        AddBonusPart("HP", equipBonus.Hp, true, false);
        AddBonusPart("HP%", equipBonus.HpPercent, false, true);
        AddBonusPart("ATK", equipBonus.Atk, true, false);
        AddBonusPart("ATK%", equipBonus.AtkPercent, false, true);
        AddBonusPart("DEF", equipBonus.Def, true, false);
        AddBonusPart("DEF%", equipBonus.DefPercent, false, true);
        AddBonusPart("SPD", equipBonus.Speed, false, false);
        AddBonusPart("Bạo", equipBonus.CritRate, false, true);
        AddBonusPart("ST Bạo", equipBonus.CritDamage, false, true);
        AddBonusPart("Né", equipBonus.DodgeRate, false, true);
        AddBonusPart("Đỡ", equipBonus.ParryRate, false, true);

        if (bonusParts.Count > 0)
        {
            sb.Append($"<size={szSub}><color=#D8E6F3>{string.Join("  •  ", bonusParts)}</color></size>");
        }
        else
        {
            string emptyMsg = equippedCount > 0 ? "Không có chỉ số cộng thêm." : "Chưa mặc trang bị nào.";
            sb.Append($"<size={szSub}><color=#A8B0C2>{emptyMsg}</color></size>");
        }

        return sb.ToString().TrimEnd();
    }

    public static Sprite GetEnhanceStoneIcon()
    {
        var db = ItemDatabaseSO.Instance;
        var stone = db != null ? db.GetItem(EquipmentConfig.ENHANCE_STONE_ITEM_ID) : null;
        return stone != null ? stone.Icon : null;
    }

    public static Button FindButtonByNames(Transform root, params string[] names)
    {
        if (root == null || names == null) return null;
        foreach (string n in names)
        {
            var t = root.Find(n);
            if (t != null)
            {
                var btn = t.GetComponent<Button>();
                if (btn != null) return btn;
            }
        }
        return null;
    }

    public static TextMeshProUGUI EnsureButtonLabel(Button btn, TextMeshProUGUI current)
    {
        if (current != null) return current;
        return btn != null ? btn.GetComponentInChildren<TextMeshProUGUI>(true) : null;
    }

    public static TextMeshProUGUI CreateTmp(
        Transform parent,
        string name,
        float fontSize,
        FontStyles style,
        TextAlignmentOptions align,
        TMP_FontAsset font,
        float minHeight = -1f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.richText = true;
        tmp.raycastTarget = false;

        if (minHeight > 0f)
        {
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;
        }
        return tmp;
    }

    public static Transform CreateHorizontalRow(Transform parent, string name, float height, float spacing = 12f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var hlg = go.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        var le = go.GetComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        return go.transform;
    }

    public static (Button btn, TextMeshProUGUI label) CreateButton(
        Transform parent,
        string name,
        string text,
        Color bg,
        TMP_FontAsset font,
        float fontSize = 22f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = bg;
        var btn = go.GetComponent<Button>();

        var lbl = CreateTmp(go.transform, "Text", fontSize, FontStyles.Bold, TextAlignmentOptions.Center, font);
        var rt = lbl.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(6f, 4f);
        rt.offsetMax = new Vector2(-6f, -4f);
        lbl.text = text;
        return (btn, lbl);
    }
}
