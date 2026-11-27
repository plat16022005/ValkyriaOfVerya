using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Nghiệp vụ Hệ thống Trang bị (6 ô, đa phẩm chất, cường hóa, khóa, phân giải, so sánh chỉ số).
/// Chỉ giao tiếp dữ liệu Server qua <see cref="EquipmentRepository"/> và đồng bộ cache <see cref="PlayerDataManager"/>.
/// </summary>
public class EquipmentService
{
    private static EquipmentService instance;
    public static EquipmentService Instance => instance ??= new EquipmentService();

    /// <summary>Kích hoạt sau mỗi thay đổi trang bị thành công hoặc khi dữ liệu từ server đồng bộ về.</summary>
    public event Action OnEquipmentStateChanged;

    public void NotifyChanged() => OnEquipmentStateChanged?.Invoke();

    private static string GetServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrEmpty(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
    }

    // ── Truy vấn & Chuyển đổi DisplayData ─────────────────────────────────────

    /// <summary>Đóng gói dữ liệu hiển thị cho một UserEquipmentData.</summary>
    public EquipmentDisplayData BuildDisplayData(UserEquipmentData eq)
    {
        if (eq == null) return null;

        var db = ItemDatabaseSO.Instance;
        var config = db != null ? db.GetItem(eq.TemplateId) : null;
        var stats = EquipmentConfig.ComputeStats(eq);

        string heroName = "";
        if (eq.IsEquipped)
        {
            var heroStats = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.ResolveHeroStats(eq.EquippedHeroId) : null;
            heroName = heroStats != null && !string.IsNullOrEmpty(heroStats.HeroName) ? heroStats.HeroName : eq.EquippedHeroId;
        }

        return new EquipmentDisplayData
        {
            Data = eq,
            Config = config,
            Stats = stats,
            EquippedHeroName = heroName
        };
    }

    /// <summary>Lấy danh sách trang bị trong kho (lọc theo ô nếu slot != None).</summary>
    public List<EquipmentDisplayData> GetAllEquipments(EquipSlot filterSlot = EquipSlot.None)
    {
        var list = new List<EquipmentDisplayData>();
        var doc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Equipments : null;
        if (doc == null || doc.Items == null) return list;

        foreach (var kv in doc.Items)
        {
            var eq = kv.Value;
            if (eq == null) continue;
            if (filterSlot != EquipSlot.None && eq.Slot != (int)filterSlot) continue;

            var disp = BuildDisplayData(eq);
            if (disp != null) list.Add(disp);
        }

        list.Sort((a, b) => CompareDisplayOrder(a, b, targetHeroId: null));
        return list;
    }

    /// <summary>
    /// Lấy danh sách trang bị cho màn hình đang chọn một Tướng (ưu tiên món đang mặc của tướng này -> đồ rảnh -> đồ tướng khác mặc).
    /// </summary>
    public List<EquipmentDisplayData> GetEquipmentsForHero(string heroId, EquipSlot filterSlot = EquipSlot.None)
    {
        var list = GetAllEquipments(filterSlot);
        list.Sort((a, b) => CompareDisplayOrder(a, b, heroId));
        return list;
    }

    /// <summary>Lấy bản đồ 6 ô trang bị hiện tại của một Tướng.</summary>
    public Dictionary<EquipSlot, EquipmentDisplayData> GetHeroEquippedSlots(string heroId)
    {
        var result = new Dictionary<EquipSlot, EquipmentDisplayData>();
        foreach (var slot in EquipSlotUtil.All)
        {
            result[slot] = null;
        }

        var playerMgr = PlayerDataManager.Instance;
        var hero = playerMgr != null ? playerMgr.GetHero(heroId) : null;
        if (hero == null || hero.EquippedSlots == null || playerMgr.Equipments == null) return result;

        foreach (var slot in EquipSlotUtil.All)
        {
            string uid = hero.GetEquippedUid(slot);
            if (string.IsNullOrEmpty(uid)) continue;
            var eq = playerMgr.Equipments.GetByUid(uid);
            if (eq != null && eq.Slot == (int)slot)
            {
                result[slot] = BuildDisplayData(eq);
            }
        }
        return result;
    }

    /// <summary>Tổng chỉ số cộng thêm từ toàn bộ trang bị đang mặc trên Tướng.</summary>
    public EquipmentStatBonus GetHeroTotalBonus(string heroId)
    {
        var playerMgr = PlayerDataManager.Instance;
        var hero = playerMgr != null ? playerMgr.GetHero(heroId) : null;
        return HeroStatService.ComputeEquippedBonus(hero);
    }

    /// <summary>Kiểm tra có trang bị rảnh nào cùng ô mạnh hơn món đang mặc của Tướng không (hiện dấu chấm gợi ý).</summary>
    public bool HasBetterFreeEquipmentForSlot(string heroId, EquipSlot slot)
    {
        var slots = GetHeroEquippedSlots(heroId);
        long currentPower = slots.TryGetValue(slot, out var cur) && cur != null ? cur.Power : -1;

        var doc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Equipments : null;
        if (doc == null || doc.Items == null) return false;

        foreach (var eq in doc.Items.Values)
        {
            if (eq == null || eq.Slot != (int)slot || eq.IsEquipped) continue;
            var disp = BuildDisplayData(eq);
            if (disp != null && disp.Power > currentPower) return true;
        }
        return false;
    }

    // ── So sánh & Xem trước (Preview) ─────────────────────────────────────────

    /// <summary>Tính chênh lệch chỉ số & sức mạnh nếu mặc `candidateEquipUid` cho `heroId`.</summary>
    public EquipmentCompareResult CompareForHero(string heroId, string candidateEquipUid)
    {
        var playerMgr = PlayerDataManager.Instance;
        var eqDoc = playerMgr != null ? playerMgr.Equipments : null;
        var candidateRaw = eqDoc != null ? eqDoc.GetByUid(candidateEquipUid) : null;
        if (candidateRaw == null) return null;

        var candidate = BuildDisplayData(candidateRaw);
        var slot = candidate.Slot;
        var heroSlots = GetHeroEquippedSlots(heroId);
        heroSlots.TryGetValue(slot, out var current);

        EquipmentStatBonus currentStats = current != null ? current.Stats : EquipmentStatBonus.Zero;
        EquipmentStatBonus delta = candidate.Stats - currentStats;

        bool otherOwned = candidate.IsEquipped &&
                          !string.Equals(candidate.EquippedHeroId, heroId, StringComparison.OrdinalIgnoreCase);

        return new EquipmentCompareResult
        {
            Slot = slot,
            Current = current,
            Candidate = candidate,
            Delta = delta,
            DeltaPower = candidate.Power - (current != null ? current.Power : 0),
            CandidateOwnedByOtherHero = otherOwned,
            OtherHeroName = otherOwned ? candidate.EquippedHeroName : ""
        };
    }

    /// <summary>Xem trước chi phí và chỉ số sau khi cường hóa thêm `levels` cấp.</summary>
    public EquipmentEnhancePreview PreviewEnhance(string equipUid, int levels = 1)
    {
        var playerMgr = PlayerDataManager.Instance;
        var eq = playerMgr != null ? playerMgr.GetEquipment(equipUid) : null;
        if (eq == null)
        {
            return new EquipmentEnhancePreview { CanEnhance = false, Reason = "Không tìm thấy trang bị." };
        }

        int rarity = EquipmentConfig.ClampRarity(eq.Rarity);
        int maxLv = EquipmentConfig.GetMaxEnhance(rarity);
        int fromLv = EquipmentConfig.ClampEnhanceLevel(eq.EnhanceLevel, rarity);
        var before = EquipmentConfig.ComputeStatsAtLevel(eq, fromLv);

        long ownedGold = playerMgr.Wallet != null ? playerMgr.Wallet.Gold : 0;
        int ownedStones = playerMgr.GetItemQuantity(EquipmentConfig.ENHANCE_STONE_ITEM_ID);

        if (fromLv >= maxLv)
        {
            return new EquipmentEnhancePreview
            {
                CanEnhance = false,
                Reason = $"Đã đạt cấp tối đa +{maxLv}",
                FromLevel = fromLv,
                ToLevel = fromLv,
                MaxLevel = maxLv,
                OwnedGold = ownedGold,
                OwnedStones = ownedStones,
                StatsBefore = before,
                StatsAfter = before
            };
        }

        int toLv = Mathf.Min(fromLv + Mathf.Max(1, levels), maxLv);
        EquipmentConfig.GetEnhanceCost(rarity, fromLv, toLv, out long goldCost, out int stoneCost);
        var after = EquipmentConfig.ComputeStatsAtLevel(eq, toLv);

        bool enoughGold = ownedGold >= goldCost;
        bool enoughStones = ownedStones >= stoneCost;
        string reason = !enoughGold ? "Không đủ Vàng" : (!enoughStones ? "Không đủ Đá cường hóa" : "");

        return new EquipmentEnhancePreview
        {
            CanEnhance = enoughGold && enoughStones,
            Reason = reason,
            FromLevel = fromLv,
            ToLevel = toLv,
            MaxLevel = maxLv,
            MilestonesCrossed = EquipmentConfig.CountMilestonesCrossed(fromLv, toLv),
            GoldCost = goldCost,
            StoneCost = stoneCost,
            OwnedGold = ownedGold,
            OwnedStones = ownedStones,
            StatsBefore = before,
            StatsAfter = after
        };
    }

    /// <summary>Tính phần thưởng dự kiến khi phân giải một trang bị (hoặc danh sách).</summary>
    public EquipmentSalvageResult PreviewSalvage(IEnumerable<string> equipUids)
    {
        var res = new EquipmentSalvageResult();
        var eqDoc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Equipments : null;
        if (eqDoc == null || equipUids == null) return res;

        foreach (var uid in equipUids)
        {
            var eq = eqDoc.GetByUid(uid);
            if (eq == null || eq.IsLocked || eq.IsEquipped) continue;
            EquipmentConfig.GetSalvageReward(eq.Rarity, eq.EnhanceLevel, out long g, out int s);
            res.Count++;
            res.Gold += g;
            res.Stones += s;
        }
        return res;
    }

    // ── Các thao tác gọi Cloud Function (Zero-Trust) ─────────────────────────

    public void Equip(string heroId, string equipUid, Action<bool, string> onComplete = null)
    {
        if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(equipUid))
        {
            onComplete?.Invoke(false, "Thiếu thông tin tướng hoặc trang bị.");
            return;
        }

        EquipmentRepository.Instance.EquipHeroEquipment(GetServerId(), heroId, equipUid,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    public void Unequip(string heroId, EquipSlot slot, Action<bool, string> onComplete = null)
    {
        if (string.IsNullOrEmpty(heroId) || !EquipSlotUtil.IsValid((int)slot))
        {
            onComplete?.Invoke(false, "Thông tin ô trang bị không hợp lệ.");
            return;
        }

        EquipmentRepository.Instance.UnequipHeroEquipment(GetServerId(), heroId, slot,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    public void UnequipAll(string heroId, Action<bool, string> onComplete = null)
    {
        if (string.IsNullOrEmpty(heroId))
        {
            onComplete?.Invoke(false, "Thiếu mã tướng.");
            return;
        }

        EquipmentRepository.Instance.UnequipAllHeroEquipments(GetServerId(), heroId,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    public void AutoEquipBest(string heroId, Action<bool, string> onComplete = null)
    {
        if (string.IsNullOrEmpty(heroId))
        {
            onComplete?.Invoke(false, "Thiếu mã tướng.");
            return;
        }

        EquipmentRepository.Instance.AutoEquipBestHero(GetServerId(), heroId,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    public void Enhance(string equipUid, int levels, Action<bool, EquipmentEnhanceResult, string> onComplete = null)
    {
        var beforePreview = PreviewEnhance(equipUid, levels);
        if (!beforePreview.CanEnhance)
        {
            onComplete?.Invoke(false, null, beforePreview.Reason);
            return;
        }

        EquipmentRepository.Instance.EnhanceEquipment(GetServerId(), equipUid, levels,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                var updated = BuildDisplayData(PlayerDataManager.Instance?.GetEquipment(equipUid));
                var result = new EquipmentEnhanceResult
                {
                    EquipUid = equipUid,
                    OldLevel = resp.OldLevel,
                    NewLevel = resp.NewLevel,
                    GoldSpent = resp.GoldSpent,
                    StonesSpent = resp.StonesSpent,
                    StatsBefore = beforePreview.StatsBefore,
                    StatsAfter = updated != null ? updated.Stats : beforePreview.StatsAfter
                };
                onComplete?.Invoke(true, result, resp.Message);
            },
            err => onComplete?.Invoke(false, null, err));
    }

    public void ToggleLock(string equipUid, Action<bool, bool, string> onComplete = null)
    {
        if (string.IsNullOrEmpty(equipUid))
        {
            onComplete?.Invoke(false, false, "Thiếu mã trang bị.");
            return;
        }

        EquipmentRepository.Instance.ToggleEquipmentLock(GetServerId(), equipUid,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.IsLocked, resp.Message);
            },
            err => onComplete?.Invoke(false, false, err));
    }

    public void Salvage(List<string> equipUids, Action<bool, EquipmentSalvageResult, string> onComplete = null)
    {
        if (equipUids == null || equipUids.Count == 0)
        {
            onComplete?.Invoke(false, null, "Chưa chọn trang bị để phân giải.");
            return;
        }

        EquipmentRepository.Instance.SalvageEquipments(GetServerId(), equipUids,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                var res = new EquipmentSalvageResult
                {
                    Count = resp.RemovedEquipUids != null ? resp.RemovedEquipUids.Count : equipUids.Count,
                    Gold = resp.GoldGained,
                    Stones = resp.StonesGained
                };
                onComplete?.Invoke(true, res, resp.Message);
            },
            err => onComplete?.Invoke(false, null, err));
    }

    public void GrantTestEquipments(List<string> templateIds, Action<bool, string> onComplete = null)
    {
        if (templateIds == null || templateIds.Count == 0)
        {
            onComplete?.Invoke(false, "Danh sách templateIds đang rỗng.");
            return;
        }

        EquipmentRepository.Instance.GrantEquipments(GetServerId(), templateIds,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    public void GrantRandomTestEquipments(
        int count = 10,
        int minRarity = 0,
        int maxRarity = 4,
        List<int> slots = null,
        Action<bool, string> onComplete = null)
    {
        EquipmentRepository.Instance.GrantRandomEquipments(GetServerId(), count, minRarity, maxRarity, slots,
            resp =>
            {
                ApplyMutationToLocalState(resp);
                onComplete?.Invoke(true, resp.Message);
            },
            err => onComplete?.Invoke(false, err));
    }

    // ── Đồng bộ State vào PlayerDataManager ───────────────────────────────────

    private void ApplyMutationToLocalState(EquipmentMutationResponse resp)
    {
        if (resp == null || PlayerDataManager.Instance == null) return;
        var mgr = PlayerDataManager.Instance;

        bool equipsTouched = false;
        if (mgr.Equipments != null)
        {
            if (resp.Equipments != null && resp.Equipments.Count > 0)
            {
                foreach (var kv in resp.Equipments)
                {
                    mgr.Equipments.Upsert(kv.Value);
                }
                equipsTouched = true;
            }
            if (resp.RemovedEquipUids != null && resp.RemovedEquipUids.Count > 0)
            {
                foreach (var uid in resp.RemovedEquipUids)
                {
                    mgr.Equipments.Remove(uid);
                }
                equipsTouched = true;
            }
        }

        bool heroesTouched = false;
        if (mgr.Heroes != null && resp.HeroSlots != null && resp.HeroSlots.Count > 0)
        {
            foreach (var kv in resp.HeroSlots)
            {
                var hero = mgr.Heroes.GetHero(kv.Key);
                if (hero != null)
                {
                    hero.EquippedSlots = kv.Value ?? new Dictionary<int, string>();
                    heroesTouched = true;
                }
            }
        }

        if (resp.NewGold.HasValue && mgr.Wallet != null)
        {
            mgr.Wallet.Gold = resp.NewGold.Value;
            mgr.ApplyWallet(mgr.Wallet);
        }

        if (resp.RemainingStones.HasValue && mgr.Inventory != null && mgr.Inventory.Items != null)
        {
            if (resp.RemainingStones.Value > 0)
                mgr.Inventory.Items[EquipmentConfig.ENHANCE_STONE_ITEM_ID] = resp.RemainingStones.Value;
            else
                mgr.Inventory.Items.Remove(EquipmentConfig.ENHANCE_STONE_ITEM_ID);
            mgr.ApplyInventory(mgr.Inventory);
            InventoryService.Instance?.NotifyInventoryChanged();
        }

        if (equipsTouched) mgr.ApplyEquipments(mgr.Equipments);
        if (heroesTouched) mgr.ApplyHeroes(mgr.Heroes);

        if (resp.TotalCombatPower.HasValue && mgr.Profile != null)
        {
            mgr.Profile.TotalCombatPower = resp.TotalCombatPower.Value;
            mgr.ApplyProfile(mgr.Profile);
        }

        OnEquipmentStateChanged?.Invoke();
    }

    private static int CompareDisplayOrder(EquipmentDisplayData a, EquipmentDisplayData b, string targetHeroId)
    {
        // 1. Đang mặc bởi tướng đang chọn lên đầu
        if (!string.IsNullOrEmpty(targetHeroId))
        {
            bool aMine = string.Equals(a.EquippedHeroId, targetHeroId, StringComparison.OrdinalIgnoreCase);
            bool bMine = string.Equals(b.EquippedHeroId, targetHeroId, StringComparison.OrdinalIgnoreCase);
            if (aMine != bMine) return bMine.CompareTo(aMine);
        }

        // 2. Đồ chưa ai mặc ưu tiên trước đồ tướng khác đang mặc
        if (a.IsEquipped != b.IsEquipped) return a.IsEquipped.CompareTo(b.IsEquipped);

        // 3. Phẩm chất cao -> cấp cường hóa cao -> sức mạnh cao
        int r = b.RarityIndex.CompareTo(a.RarityIndex);
        if (r != 0) return r;
        int lv = b.EnhanceLevel.CompareTo(a.EnhanceLevel);
        if (lv != 0) return lv;
        return b.Power.CompareTo(a.Power);
    }
}
