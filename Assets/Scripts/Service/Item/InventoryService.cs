using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Quản lý toàn bộ nghiệp vụ Túi đồ (Inventory), Vật phẩm, Nguyên liệu và Trang bị (Clean Architecture / MVC).
/// <para>
/// Trách nhiệm:
/// 1. Đọc dữ liệu vật phẩm từ PlayerDataManager.Instance.Inventory.
/// 2. Ánh xạ dữ liệu số lượng với cấu hình tĩnh ItemConfigSO từ ItemDatabaseSO để xuất ra ItemDisplayData cho UI.
/// 3. Lọc và phân loại vật phẩm theo danh mục (Tất cả, Trang bị, Tiêu hao, Nguyên liệu, Mảnh).
/// 4. Xử lý dùng vật phẩm (UseItem) và mặc/tháo trang bị (Equip/Unequip) qua FirebaseFunctionsCaller (Tuân thủ rule Anti-Cheat).
/// </para>
/// </summary>
public class InventoryService
{
    private static InventoryService instance;
    public static InventoryService Instance => instance ??= new InventoryService();

    // ── Sự Kiện (Events) Để UI Lắng Nghe & Cập Nhật Tự Động ──────────────────
    /// <summary>Kích hoạt khi số lượng bất kỳ vật phẩm nào trong túi thay đổi</summary>
    public event Action OnInventoryChanged;

    /// <summary>Kích hoạt khi sử dụng thành công 1 vật phẩm (ItemId, Số lượng đã dùng)</summary>
    public event Action<string, int> OnItemUsed;

    /// <summary>Kích hoạt khi Tướng thay đổi trang bị (HeroId, ItemId)</summary>
    public event Action<string, string> OnEquipmentChanged;

    /// <summary>Phát sự kiện đồng bộ lại danh sách vật phẩm sau khi Server Transaction hoàn tất.</summary>
    public void NotifyInventoryChanged() => OnInventoryChanged?.Invoke();

    /// <summary>
    /// Lấy toàn bộ danh sách vật phẩm người chơi đang sở hữu, sắp xếp theo Phẩm chất giảm dần.
    /// </summary>
    public List<ItemDisplayData> GetAllOwnedItems()
    {
        var result = new List<ItemDisplayData>();
        var inventoryDoc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Inventory : null;
        if (inventoryDoc == null || inventoryDoc.Items == null) return result;

        var database = ItemDatabaseSO.Instance;

        foreach (var kvp in inventoryDoc.Items)
        {
            string itemId = kvp.Key;
            int quantity = kvp.Value;
            if (quantity <= 0) continue;

            ItemConfigSO config = database != null ? database.GetItem(itemId) : null;

            // Failsafe nếu chưa tạo ScriptableObject trong Database: Tự tạo cấu hình giả định để UI không bị crash
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ItemConfigSO>();
                // Gán tạm tên từ itemId (VD: item_exp_book_small -> Exp Book Small)
                config.name = itemId;
            }

            result.Add(new ItemDisplayData
            {
                ItemId = itemId,
                Quantity = quantity,
                Config = config
            });
        }

        // Sắp xếp: Phẩm chất cao nhất lên đầu -> sau đó theo Loại -> sau đó theo Tên
        result.Sort((a, b) =>
        {
            int rarityCompare = b.Rarity.CompareTo(a.Rarity);
            if (rarityCompare != 0) return rarityCompare;

            int typeCompare = a.Type.CompareTo(b.Type);
            if (typeCompare != 0) return typeCompare;

            return string.Compare(a.ItemName, b.ItemName, StringComparison.OrdinalIgnoreCase);
        });

        return result;
    }

    /// <summary>
    /// Lấy danh sách vật phẩm người chơi sở hữu theo từng phân loại cụ thể (Consumable, Material, Shard,...).
    /// </summary>
    public List<ItemDisplayData> GetOwnedItemsByType(ItemType type)
    {
        var all = GetAllOwnedItems();
        return all.FindAll(item => item.Type == type);
    }

    /// <summary>
    /// Lấy danh sách các món Trang bị có thể mặc cho một vị trí cụ thể (Vũ khí, Giáp...).
    /// </summary>
    public List<ItemDisplayData> GetAvailableEquipmentsForSlot(EquipSlot slot)
    {
        var all = GetAllOwnedItems();
        return all.FindAll(item => item.Type == ItemType.Equipment && item.Slot == slot);
    }

    /// <summary>
    /// Lấy số lượng sở hữu hiện tại của một vật phẩm theo ItemId.
    /// </summary>
    public int GetItemCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        var inventoryDoc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Inventory : null;
        return inventoryDoc != null ? inventoryDoc.GetQuantity(itemId) : 0;
    }

    /// <summary>
    /// Kiểm tra người chơi có đủ số lượng vật phẩm yêu cầu hay không.
    /// </summary>
    public bool HasEnoughItem(string itemId, int requiredAmount)
    {
        return GetItemCount(itemId) >= requiredAmount;
    }

    private string GetCurrentServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrEmpty(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
    }

    /// <summary>
    /// Thêm vật phẩm vào túi đồ và lưu lên Firestore hoàn toàn qua Cloud Function 'addInventoryItems'.
    /// Tuân thủ quy chuẩn Anti-Cheat: Mọi thao tác ghi tài sản bắt buộc chạy qua Server.
    /// </summary>
    public void AddItemsAndSaveToFirestore(Dictionary<string, int> itemsToAdd, Action<bool, string> onComplete = null)
    {
        if (itemsToAdd == null || itemsToAdd.Count == 0)
        {
            onComplete?.Invoke(false, "Danh sách vật phẩm cần thêm đang rỗng.");
            return;
        }

        string serverId = GetCurrentServerId();

        // Chuẩn bị payload gửi lên Cloud Function 'addInventoryItems'
        var sb = new System.Text.StringBuilder();
        sb.Append($"{{\"serverId\":\"{serverId}\",\"items\":{{");
        bool isFirst = true;
        foreach (var kvp in itemsToAdd)
        {
            if (kvp.Value <= 0) continue;
            if (!isFirst) sb.Append(",");
            sb.Append($"\"{kvp.Key}\":{kvp.Value}");
            isFirst = false;
        }
        sb.Append("}}");
        string jsonPayload = sb.ToString();

        FirebaseFunctionsCaller.CallFunction("addInventoryItems", jsonPayload,
            onSuccess: (resp) =>
            {
                // Ưu tiên cập nhật theo dữ liệu Inventory chuẩn do Server trả về
                bool appliedFromServer = false;
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(resp) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("result", out var resObj) && resObj is Dictionary<string, object> res &&
                        res.TryGetValue("inventory", out var invObj) && invObj is Dictionary<string, object> invDict &&
                        PlayerDataManager.Instance != null)
                    {
                        PlayerDataManager.Instance.ApplyInventory(PlayerInventoryDocument.FromDictionary(invDict));
                        appliedFromServer = true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[InventoryService] Không thể phân giải inventory từ phản hồi server: {ex.Message}");
                }

                if (!appliedFromServer && PlayerDataManager.Instance != null && PlayerDataManager.Instance.Inventory != null)
                {
                    var inv = PlayerDataManager.Instance.Inventory;
                    foreach (var kvp in itemsToAdd)
                    {
                        inv.Items[kvp.Key] = inv.GetQuantity(kvp.Key) + kvp.Value;
                    }
                    PlayerDataManager.Instance.ApplyInventory(inv);
                }
                OnInventoryChanged?.Invoke();
                Debug.Log("<color=green><b>[InventoryService] Đã lưu vật phẩm lên Firestore qua Cloud Function addInventoryItems thành công!</b></color>");
                onComplete?.Invoke(true, "Lưu vật phẩm lên Firestore thành công!");
            },
            onFailure: (err) =>
            {
                Debug.LogError($"[InventoryService] Gọi Cloud Function 'addInventoryItems' thất bại: {err}.");
                onComplete?.Invoke(false, err);
            });
    }

    /// <summary>
    /// Sử dụng một vật phẩm tiêu hao (Bình thể lực, Sách Exp, Rương quà...).
    /// Gọi qua Firebase Cloud Function để đảm bảo an toàn tuyệt đối (Zero-Trust).
    /// </summary>
    /// <param name="itemId">Mã vật phẩm muốn dùng</param>
    /// <param name="amount">Số lượng muốn dùng</param>
    /// <param name="targetHeroId">Mã tướng đích (nếu dùng sách exp)</param>
    /// <param name="onComplete">Callback (isSuccess, message)</param>
    public void UseItem(string itemId, int amount, string targetHeroId, Action<bool, string> onComplete)
    {
        if (string.IsNullOrEmpty(itemId) || amount <= 0)
        {
            onComplete?.Invoke(false, "Vật phẩm hoặc số lượng không hợp lệ.");
            return;
        }

        if (!HasEnoughItem(itemId, amount))
        {
            onComplete?.Invoke(false, "Số lượng vật phẩm trong túi không đủ.");
            return;
        }

        var database = ItemDatabaseSO.Instance;
        var config = database != null ? database.GetItem(itemId) : null;

        // Chuẩn bị payload gửi lên Cloud Function
        var payload = new UseItemRequestPayload
        {
            serverId = GetCurrentServerId(),
            itemId = itemId,
            amount = amount,
            targetHeroId = targetHeroId ?? string.Empty
        };

        string jsonPayload = JsonUtility.ToJson(payload);

        // Gọi Cloud Function qua FirebaseFunctionsCaller
        FirebaseFunctionsCaller.CallFunction("useItem", jsonPayload,
            onSuccess: (responseJson) =>
            {
                bool appliedFromServer = false;
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("result", out var resObj) && resObj is Dictionary<string, object> res &&
                        res.TryGetValue("data", out var dataObj) && dataObj is Dictionary<string, object> data)
                    {
                        var playerMgr = PlayerDataManager.Instance;
                        if (playerMgr != null)
                        {
                            if (data.TryGetValue("remainingQty", out var remObj) && playerMgr.Inventory != null && playerMgr.Inventory.Items != null)
                            {
                                int rem = Convert.ToInt32(remObj);
                                if (rem > 0) playerMgr.Inventory.Items[itemId] = rem;
                                else playerMgr.Inventory.Items.Remove(itemId);
                            }

                            if (data.TryGetValue("effects", out var effObj) && effObj is Dictionary<string, object> effects)
                            {
                                if (effects.TryGetValue("newEnergy", out var neObj) && playerMgr.Wallet != null)
                                    playerMgr.Wallet.Energy = Convert.ToInt32(neObj);
                                if (effects.TryGetValue("newGold", out var ngObj) && playerMgr.Wallet != null)
                                    playerMgr.Wallet.Gold = Convert.ToInt64(ngObj);
                                if (effects.TryGetValue("newGems", out var ngmObj) && playerMgr.Wallet != null)
                                    playerMgr.Wallet.Gems = Convert.ToInt32(ngmObj);
                                if (!string.IsNullOrEmpty(targetHeroId) && playerMgr.Heroes != null)
                                {
                                    var hero = playerMgr.Heroes.GetHero(targetHeroId);
                                    if (hero != null)
                                    {
                                        if (effects.TryGetValue("newLevel", out var nlObj)) hero.Level = Convert.ToInt32(nlObj);
                                        if (effects.TryGetValue("newExp", out var nxObj)) hero.Exp = Convert.ToInt32(nxObj);
                                    }
                                }
                            }
                            appliedFromServer = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[InventoryService] Không thể phân giải kết quả useItem từ server: {ex.Message}");
                }

                if (!appliedFromServer)
                {
                    ApplyLocalItemDeduction(itemId, amount);
                    ApplyLocalUsageEffect(config, amount, targetHeroId);
                }

                OnInventoryChanged?.Invoke();
                OnItemUsed?.Invoke(itemId, amount);
                onComplete?.Invoke(true, "Sử dụng vật phẩm thành công!");
            },
            onFailure: (errorMessage) =>
            {
                onComplete?.Invoke(false, $"Lỗi từ máy chủ: {errorMessage}");
            });
    }

    /// <summary>
    /// Mặc một món trang bị cho Tướng.
    /// </summary>
    public void EquipItemToHero(string heroId, string equipmentItemId, Action<bool, string> onComplete)
    {
        if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(equipmentItemId))
        {
            onComplete?.Invoke(false, "Thông tin tướng hoặc trang bị không hợp lệ.");
            return;
        }

        var playerMgr = PlayerDataManager.Instance;
        var heroEntry = playerMgr != null && playerMgr.Heroes != null ? playerMgr.Heroes.GetHero(heroId) : null;
        if (heroEntry == null)
        {
            onComplete?.Invoke(false, "Không tìm thấy thông tin Tướng.");
            return;
        }

        var config = ItemDatabaseSO.Instance != null ? ItemDatabaseSO.Instance.GetItem(equipmentItemId) : null;
        if (config == null || config.Type != ItemType.Equipment)
        {
            onComplete?.Invoke(false, "Vật phẩm này không phải là trang bị.");
            return;
        }

        // Cập nhật danh sách trang bị của Tướng
        Action applyLocalEquip = () =>
        {
            if (heroEntry.EquippedItemIds == null)
            {
                heroEntry.EquippedItemIds = new List<string>();
            }

            if (!heroEntry.EquippedItemIds.Contains(equipmentItemId))
            {
                heroEntry.EquippedItemIds.Add(equipmentItemId);
            }

            OnEquipmentChanged?.Invoke(heroId, equipmentItemId);
        };

        var payload = new EquipItemRequestPayload
        {
            serverId = GetCurrentServerId(),
            heroId = heroId,
            equipmentItemId = equipmentItemId
        };

        string jsonPayload = JsonUtility.ToJson(payload);

        FirebaseFunctionsCaller.CallFunction("equipHeroItem", jsonPayload,
            onSuccess: (resp) =>
            {
                applyLocalEquip();
                onComplete?.Invoke(true, $"Đã mặc {config.ItemName} cho Tướng thành công!");
            },
            onFailure: (err) =>
            {
                onComplete?.Invoke(false, $"Lỗi từ máy chủ: {err}");
            });
    }

    /// <summary>
    /// Tháo một món trang bị khỏi người Tướng.
    /// </summary>
    public void UnequipItemFromHero(string heroId, string equipmentItemId, Action<bool, string> onComplete)
    {
        if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(equipmentItemId))
        {
            onComplete?.Invoke(false, "Thông tin không hợp lệ.");
            return;
        }

        var playerMgr = PlayerDataManager.Instance;
        var heroEntry = playerMgr != null && playerMgr.Heroes != null ? playerMgr.Heroes.GetHero(heroId) : null;
        if (heroEntry == null)
        {
            onComplete?.Invoke(false, "Không tìm thấy thông tin Tướng.");
            return;
        }

        Action applyLocalUnequip = () =>
        {
            if (heroEntry.EquippedItemIds != null)
            {
                heroEntry.EquippedItemIds.Remove(equipmentItemId);
                OnEquipmentChanged?.Invoke(heroId, equipmentItemId);
            }
        };

        var payload = new EquipItemRequestPayload
        {
            serverId = GetCurrentServerId(),
            heroId = heroId,
            equipmentItemId = equipmentItemId
        };

        string jsonPayload = JsonUtility.ToJson(payload);

        FirebaseFunctionsCaller.CallFunction("unequipHeroItem", jsonPayload,
            onSuccess: (resp) =>
            {
                applyLocalUnequip();
                onComplete?.Invoke(true, "Đã tháo trang bị thành công!");
            },
            onFailure: (err) =>
            {
                onComplete?.Invoke(false, $"Lỗi từ máy chủ: {err}");
            });
    }

    // ── Helper Xử Lý Cục Bộ ──────────────────────────────────────────────────
    private void ApplyLocalItemDeduction(string itemId, int amount)
    {
        var inv = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Inventory : null;
        if (inv != null && inv.Items != null && inv.Items.ContainsKey(itemId))
        {
            inv.Items[itemId] = Mathf.Max(0, inv.Items[itemId] - amount);
            if (inv.Items[itemId] == 0)
            {
                inv.Items.Remove(itemId);
            }
        }
    }

    private void ApplyLocalUsageEffect(ItemConfigSO config, int amount, string targetHeroId)
    {
        if (config == null) return;

        var playerMgr = PlayerDataManager.Instance;
        if (playerMgr == null) return;

        int totalEffectValue = config.EffectValue * amount;

        switch (config.ConsumableType)
        {
            case ConsumableEffectType.AddEnergyToPlayer:
                if (playerMgr.Wallet != null)
                {
                    playerMgr.Wallet.Energy = Mathf.Min(playerMgr.Wallet.MaxEnergy * 2, playerMgr.Wallet.Energy + totalEffectValue);
                }
                break;

            case ConsumableEffectType.AddGoldToPlayer:
                if (playerMgr.Wallet != null)
                {
                    playerMgr.Wallet.Gold += totalEffectValue;
                }
                break;

            case ConsumableEffectType.AddGemsToPlayer:
                if (playerMgr.Wallet != null)
                {
                    playerMgr.Wallet.Gems += totalEffectValue;
                }
                break;

            case ConsumableEffectType.AddExpToHero:
                if (!string.IsNullOrEmpty(targetHeroId) && playerMgr.Heroes != null)
                {
                    var hero = playerMgr.Heroes.GetHero(targetHeroId);
                    if (hero != null)
                    {
                        hero.Exp += totalEffectValue;
                        // Tính toán lên cấp nếu đủ Exp (thống nhất Level * 1000 với Server)
                        int requiredExp = hero.Level * 1000;
                        while (hero.Exp >= requiredExp && hero.Level < 100)
                        {
                            hero.Exp -= requiredExp;
                            hero.Level++;
                            requiredExp = hero.Level * 1000;
                        }
                    }
                }
                break;
        }
    }

    /// <summary>
    /// Tính toán mô phỏng (Preview) cấp độ và EXP dự kiến nếu sử dụng danh sách thẻ được chọn.
    /// Không làm thay đổi dữ liệu thật.
    /// </summary>
    public void SimulateLevelUp(string heroId, Dictionary<string, int> itemsToUse, out int targetLevel, out int targetExp, out int maxExp)
    {
        targetLevel = 1;
        targetExp = 0;
        maxExp = 1000;

        if (string.IsNullOrEmpty(heroId)) return;
        var hero = PlayerDataManager.Instance != null && PlayerDataManager.Instance.Heroes != null ? PlayerDataManager.Instance.Heroes.GetHero(heroId) : null;
        if (hero != null)
        {
            targetLevel = hero.Level;
            targetExp = hero.Exp;
        }

        if (itemsToUse == null || itemsToUse.Count == 0)
        {
            maxExp = Mathf.Max(500, targetLevel * 1000);
            return;
        }

        int totalExpGained = 0;
        foreach (var kvp in itemsToUse)
        {
            if (kvp.Value <= 0) continue;
            int expPerItem = GetExpValueForItem(kvp.Key);
            totalExpGained += expPerItem * kvp.Value;
        }

        int curExp = targetExp + totalExpGained;
        int curLevel = targetLevel;
        int req = curLevel * 1000;

        while (curExp >= req && curLevel < 100)
        {
            curExp -= req;
            curLevel++;
            req = curLevel * 1000;
        }

        targetLevel = curLevel;
        targetExp = curExp;
        maxExp = req;
    }

    /// <summary>
    /// Nâng cấp Tướng bằng loạt thẻ EXP (Batch Level Up) với một nút bấm Xác Nhận.
    /// Tự động trừ vật phẩm trong Singleton, ghi lên Firestore và trả về kết quả so sánh chỉ số.
    /// </summary>
    public void UseHeroExpBatch(string heroId, Dictionary<string, int> itemsToUse, Action<bool, HeroLevelUpResult, string> onComplete)
    {
        if (string.IsNullOrEmpty(heroId) || itemsToUse == null || itemsToUse.Count == 0)
        {
            onComplete?.Invoke(false, null, "Chưa chọn thẻ EXP hoặc tướng không hợp lệ.");
            return;
        }

        var playerMgr = PlayerDataManager.Instance;
        var hero = playerMgr != null && playerMgr.Heroes != null ? playerMgr.Heroes.GetHero(heroId) : null;
        if (hero == null)
        {
            onComplete?.Invoke(false, null, "Không tìm thấy dữ liệu Tướng.");
            return;
        }

        // Kiểm tra kho đồ
        foreach (var kvp in itemsToUse)
        {
            if (kvp.Value <= 0) continue;
            if (!HasEnoughItem(kvp.Key, kvp.Value))
            {
                onComplete?.Invoke(false, null, $"Số lượng thẻ {kvp.Key} trong túi không đủ.");
                return;
            }
        }

        int oldLevel = hero.Level;
        int oldExp = hero.Exp;
        long oldCp = playerMgr.GetHeroCombatPower(heroId);

        string serverId = GetCurrentServerId();

        // Chuẩn bị payload gửi lên Cloud Function (chỉ gửi serverId, targetHeroId, items; Server tự tính EXP từ Firestore)
        var sb = new System.Text.StringBuilder();
        sb.Append("{");
        sb.Append($"\"serverId\":\"{serverId}\",\"targetHeroId\":\"{heroId}\",\"items\":{{");
        bool isFirst = true;
        foreach (var kvp in itemsToUse)
        {
            if (kvp.Value <= 0) continue;
            if (!isFirst) sb.Append(",");
            sb.Append($"\"{kvp.Key}\":{kvp.Value}");
            isFirst = false;
        }
        sb.Append("}}");
        string jsonPayload = sb.ToString();

        FirebaseFunctionsCaller.CallFunction("useHeroExpBatch", jsonPayload,
            onSuccess: (resp) =>
            {
                // 1. Trừ vật phẩm đã dùng trong Singleton sau khi Server xác nhận thành công
                foreach (var kvp in itemsToUse)
                {
                    if (kvp.Value > 0)
                    {
                        ApplyLocalItemDeduction(kvp.Key, kvp.Value);
                    }
                }

                // 2. Đọc Level, EXP, TotalExpGained chuẩn xác từ phản hồi của Server
                int curLevel = oldLevel;
                int curExp = oldExp;
                int req = curLevel * 1000;
                int totalExpGained = 0;
                bool parsedServerData = false;

                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(resp) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("result", out var resObj) && resObj is Dictionary<string, object> res &&
                        res.TryGetValue("data", out var dataObj) && dataObj is Dictionary<string, object> data)
                    {
                        if (data.TryGetValue("newLevel", out var nl)) curLevel = Convert.ToInt32(nl);
                        if (data.TryGetValue("newExp", out var ne)) curExp = Convert.ToInt32(ne);
                        if (data.TryGetValue("maxExpForNewLevel", out var me)) req = Convert.ToInt32(me);
                        if (data.TryGetValue("totalExpGained", out var te)) totalExpGained = Convert.ToInt32(te);
                        parsedServerData = true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[InventoryService] Lỗi đọc dữ liệu phản hồi useHeroExpBatch: {ex.Message}");
                }

                if (!parsedServerData)
                {
                    foreach (var kvp in itemsToUse)
                    {
                        if (kvp.Value <= 0) continue;
                        totalExpGained += GetExpValueForItem(kvp.Key) * kvp.Value;
                    }
                    curExp = oldExp + totalExpGained;
                    req = curLevel * 1000;
                    while (curExp >= req && curLevel < 100)
                    {
                        curExp -= req;
                        curLevel++;
                        req = curLevel * 1000;
                    }
                }

                hero.Level = curLevel;
                hero.Exp = curExp;

                long newCp = playerMgr.GetHeroCombatPower(heroId);
                playerMgr.CalculateActiveTeamCombatPower();

                // Tính toán chỉ số HP, ATK, DEF cũ và mới từ HeroStatService để hiển thị UI
                var baseConfig = playerMgr.ResolveHeroStats(heroId);
                int star = hero != null ? hero.Star : 1;
                var oldUserData = new UserHeroData(heroId, oldLevel, star);
                var oldRuntime = baseConfig != null ? HeroStatService.CreateRuntimeStats(baseConfig, oldUserData) : null;
                var newRuntime = baseConfig != null ? HeroStatService.CreateRuntimeStats(baseConfig, hero) : null;

                var result = new HeroLevelUpResult
                {
                    IsSuccess = true,
                    Message = $"Thăng cấp thành công! (+{totalExpGained:N0} EXP)",
                    HeroId = heroId,
                    HeroName = baseConfig != null && !string.IsNullOrEmpty(baseConfig.HeroName) ? baseConfig.HeroName : heroId,
                    OldLevel = oldLevel,
                    NewLevel = curLevel,
                    OldExp = oldExp,
                    NewExp = curExp,
                    MaxExpForNewLevel = req,
                    TotalExpGained = totalExpGained,
                    OldCombatPower = oldCp,
                    NewCombatPower = newCp,
                    OldHp = oldRuntime != null ? oldRuntime.MaxHp : oldLevel * 100,
                    NewHp = newRuntime != null ? newRuntime.MaxHp : curLevel * 100,
                    OldAtk = oldRuntime != null ? oldRuntime.Atk : oldLevel * 20,
                    NewAtk = newRuntime != null ? newRuntime.Atk : curLevel * 20,
                    OldDef = oldRuntime != null ? oldRuntime.Def : oldLevel * 10,
                    NewDef = newRuntime != null ? newRuntime.Def : curLevel * 10
                };

                OnInventoryChanged?.Invoke();
                onComplete?.Invoke(true, result, result.Message);
            },
            onFailure: (err) =>
            {
                onComplete?.Invoke(false, null, $"Lỗi từ máy chủ: {err}");
            });
    }

    private int GetExpValueForItem(string itemId)
    {
        var config = ItemDatabaseSO.Instance != null ? ItemDatabaseSO.Instance.GetItem(itemId) : null;
        if (config != null && config.EffectValue > 0) return config.EffectValue;

        if (itemId == "item_01") return 200;
        if (itemId == "item_02") return 2000;
        if (itemId == "item_03") return 20000;
        if (itemId == "item_exp_book_large") return 2500;
        return 500;
    }

    [Serializable]
    private class UseItemRequestPayload
    {
        public string serverId;
        public string itemId;
        public int amount;
        public string targetHeroId;
    }

    [Serializable]
    private class UseHeroExpBatchPayload
    {
        public string serverId;
        public string targetHeroId;
        public Dictionary<string, int> items;
    }

    [Serializable]
    private class EquipItemRequestPayload
    {
        public string serverId;
        public string heroId;
        public string equipmentItemId;
    }
}