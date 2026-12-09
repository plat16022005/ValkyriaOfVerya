using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Auth;

/// <summary>
/// [Service] Quản lý toàn bộ nghiệp vụ Hòm thư người chơi (Mailbox) trong Game:
/// - Đồng bộ danh sách thư Global &amp; Personal theo Server Shard hiện tại.
/// - Theo dõi trạng thái Đã đọc / Đã nhận quà (kết hợp Firestore MailState + bộ nhớ đệm cục bộ để phản hồi tức thì 0ms).
/// - Cung cấp sự kiện <see cref="OnMailboxUpdated"/> để cập nhật chấm đỏ thông báo (Letter/State) tại LobbyScene và giao diện PanelLetter.
/// - Giải quyết Sprite Icon cho tiền tệ (Vàng, Ngọc, Thể lực) và Vật phẩm đính kèm trong thư.
/// </summary>
public class MailService
{
    private static MailService instance;
    public static MailService Instance => instance ??= new MailService();

    private readonly List<SystemMailData> mails = new List<SystemMailData>();
    private readonly HashSet<string> localReadIds = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> localClaimedIds = new HashSet<string>(StringComparer.Ordinal);

    private Sprite cachedEnergySprite;
    private Sprite cachedGoldSprite;
    private Sprite cachedGemsSprite;

    private const float RefreshCooldownSeconds = 30f;
    private float lastFetchedAtRealtime = -999f;

    public bool IsLoading { get; private set; }
    public bool IsClaiming { get; private set; }
    public bool HasLoadedOnce { get; private set; }

    /// <summary>Danh sách thư hiện có của người chơi tại Server hiện tại.</summary>
    public IReadOnlyList<SystemMailData> Mails => mails;

    /// <summary>Có bất kỳ thư nào chưa đọc hoặc còn quà chưa nhận hay không (dùng để bật chấm đỏ trên nút Letter ở Lobby).</summary>
    public bool HasUnreadOrUnclaimedMail
    {
        get
        {
            for (int i = 0; i < mails.Count; i++)
            {
                if (mails[i] != null && mails[i].NeedsAttention) return true;
            }
            return false;
        }
    }

    /// <summary>Số lượng thư có đính kèm phần thưởng chưa nhận.</summary>
    public int UnclaimedRewardMailCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < mails.Count; i++)
            {
                if (mails[i] != null && mails[i].HasUnclaimedRewards) count++;
            }
            return count;
        }
    }

    /// <summary>Sự kiện phát ra mỗi khi danh sách thư hoặc trạng thái Đọc/Nhận thay đổi.</summary>
    public event Action OnMailboxUpdated;

    /// <summary>Sự kiện phát ra khi nhận quà thư thành công.</summary>
    public event Action<MailClaimOutcome> OnMailRewardsClaimed;

    private string GetCurrentUserId()
    {
        if (PlayerDataManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerDataManager.Instance.CurrentUserId))
        {
            return PlayerDataManager.Instance.CurrentUserId.Trim();
        }
        if (FirebaseAuth.DefaultInstance != null && FirebaseAuth.DefaultInstance.CurrentUser != null)
        {
            return FirebaseAuth.DefaultInstance.CurrentUser.UserId;
        }
        return "";
    }

    private string GetCurrentServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId.Trim().ToLowerInvariant()
            : "server-1";
    }

    private string GetPrefsKey(string suffix)
    {
        string uid = GetCurrentUserId();
        string sid = GetCurrentServerId();
        return $"VoV_Mail_{sid}_{uid}_{suffix}";
    }

    private void LoadLocalStateCache()
    {
        localReadIds.Clear();
        localClaimedIds.Clear();

        string uid = GetCurrentUserId();
        if (string.IsNullOrEmpty(uid)) return;

        string rawRead = PlayerPrefs.GetString(GetPrefsKey("Read"), "");
        if (!string.IsNullOrEmpty(rawRead))
        {
            string[] parts = rawRead.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(parts[i])) localReadIds.Add(parts[i].Trim());
            }
        }

        string rawClaimed = PlayerPrefs.GetString(GetPrefsKey("Claimed"), "");
        if (!string.IsNullOrEmpty(rawClaimed))
        {
            string[] parts = rawClaimed.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(parts[i])) localClaimedIds.Add(parts[i].Trim());
            }
        }
    }

    private void SaveLocalStateCache()
    {
        string uid = GetCurrentUserId();
        if (string.IsNullOrEmpty(uid)) return;

        PlayerPrefs.SetString(GetPrefsKey("Read"), string.Join("|", localReadIds));
        PlayerPrefs.SetString(GetPrefsKey("Claimed"), string.Join("|", localClaimedIds));
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Khởi tạo lắng nghe thời gian thực và tải danh sách thư cho người chơi hiện tại.
    /// </summary>
    public void InitializeAndFetch(Action<IReadOnlyList<SystemMailData>> onComplete = null, Action<string> onError = null)
    {
        string uid = GetCurrentUserId();
        string serverId = GetCurrentServerId();
        if (string.IsNullOrEmpty(uid))
        {
            onError?.Invoke("Chưa xác định được tài khoản người chơi.");
            return;
        }

        if (MailRepository.Instance.IsListeningFor(uid, serverId) && HasLoadedOnce)
        {
            onComplete?.Invoke(mails);
            return;
        }

        LoadLocalStateCache();
        IsLoading = true;
        Action<IReadOnlyList<SystemMailData>> pendingInitComplete = onComplete;

        bool started = MailRepository.Instance.StartRealtimeListeners(
            uid,
            serverId,
            onSnapshotUpdated: (fetchedList, stateDoc) =>
            {
                IsLoading = false;
                ApplyFetchedMailbox(fetchedList, stateDoc);
                if (pendingInitComplete != null)
                {
                    var cb = pendingInitComplete;
                    pendingInitComplete = null;
                    cb.Invoke(mails);
                }
            },
            onError: err =>
            {
                IsLoading = false;
                Debug.LogWarning($"[MailService] Lỗi listener Mailbox ({err}), fallback sang RefreshMailbox...");
                var cb = pendingInitComplete;
                pendingInitComplete = null;
                RefreshMailbox(cb, onError, force: true);
            });

        if (!started)
        {
            RefreshMailbox(onComplete, onError, force: true);
        }
    }

    /// <summary>
    /// Làm mới danh sách thư từ Server Shard hiện tại (bỏ qua nếu listener realtime đang hoạt động hoặc chưa hết cooldown 30s).
    /// </summary>
    public void RefreshMailbox(Action<IReadOnlyList<SystemMailData>> onComplete = null, Action<string> onError = null, bool force = false)
    {
        string uid = GetCurrentUserId();
        string serverId = GetCurrentServerId();
        if (string.IsNullOrEmpty(uid))
        {
            onError?.Invoke("Chưa đăng nhập.");
            return;
        }

        if (!force &&
            HasLoadedOnce &&
            (MailRepository.Instance.IsListeningFor(uid, serverId) ||
             (Time.realtimeSinceStartup - lastFetchedAtRealtime) < RefreshCooldownSeconds))
        {
            onComplete?.Invoke(mails);
            return;
        }

        LoadLocalStateCache();
        IsLoading = true;

        MailRepository.Instance.FetchPlayerMailbox(
            uid,
            serverId,
            onSuccess: (fetchedList, stateDoc) =>
            {
                IsLoading = false;
                ApplyFetchedMailbox(fetchedList, stateDoc);
                onComplete?.Invoke(mails);
            },
            onFailure: err =>
            {
                IsLoading = false;
                Debug.LogWarning($"[MailService] Không thể tải danh sách thư: {err}");
                OnMailboxUpdated?.Invoke();
                onError?.Invoke(err);
            });
    }

    private void ApplyFetchedMailbox(List<SystemMailData> fetchedList, PlayerMailStateDocument stateDoc)
    {
        HasLoadedOnce = true;
        lastFetchedAtRealtime = Time.realtimeSinceStartup;

        mails.Clear();
        if (fetchedList != null)
        {
            for (int i = 0; i < fetchedList.Count; i++)
            {
                var mail = fetchedList[i];
                if (mail == null) continue;

                if (localReadIds.Contains(mail.MailId))
                {
                    mail.IsRead = true;
                }
                if (localClaimedIds.Contains(mail.MailId))
                {
                    mail.IsClaimed = true;
                    mail.IsRead = true;
                }

                if (mail.IsRead) localReadIds.Add(mail.MailId);
                if (mail.IsClaimed) localClaimedIds.Add(mail.MailId);

                mails.Add(mail);
            }
        }

        MailRepository.SortMailList(mails);
        SaveLocalStateCache();
        OnMailboxUpdated?.Invoke();
    }

    /// <summary>
    /// Tìm một thư theo MailId trong bộ nhớ đệm.
    /// </summary>
    public SystemMailData GetMailById(string mailId)
    {
        if (string.IsNullOrWhiteSpace(mailId)) return null;
        for (int i = 0; i < mails.Count; i++)
        {
            if (mails[i] != null && string.Equals(mails[i].MailId, mailId.Trim(), StringComparison.Ordinal))
            {
                return mails[i];
            }
        }
        return null;
    }

    /// <summary>
    /// Đánh dấu thư đã đọc khi người chơi bấm xem chi tiết thư.
    /// Cập nhật ngay lập tức trên UI và gửi yêu cầu đồng bộ lên Cloud Function 'markMailRead'.
    /// </summary>
    public void MarkMailAsRead(SystemMailData mail)
    {
        if (mail == null || string.IsNullOrWhiteSpace(mail.MailId)) return;
        if (mail.IsRead && localReadIds.Contains(mail.MailId)) return;

        mail.IsRead = true;
        localReadIds.Add(mail.MailId);
        SaveLocalStateCache();
        OnMailboxUpdated?.Invoke();

        string serverId = !string.IsNullOrWhiteSpace(mail.ServerId) ? mail.ServerId : GetCurrentServerId();
        MailRepository.Instance.MarkMailRead(
            serverId,
            mail.MailId,
            onSuccess: () => { },
            onFailure: err =>
            {
                Debug.Log($"[MailService] Đồng bộ trạng thái đọc thư '{mail.MailId}': {err}");
            });
    }

    /// <summary>
    /// Nhận phần thưởng của một bức thư cụ thể qua Cloud Function 'claimMailReward'.
    /// </summary>
    public void ClaimMailReward(SystemMailData mail, Action<bool, string, MailClaimOutcome> onComplete = null)
    {
        if (mail == null || string.IsNullOrWhiteSpace(mail.MailId))
        {
            onComplete?.Invoke(false, "Chưa chọn thư cần nhận quà.", null);
            return;
        }

        if (!mail.HasRewards || mail.Rewards == null || !mail.Rewards.HasAnyReward)
        {
            MarkMailAsRead(mail);
            onComplete?.Invoke(false, "Thư này không có phần thưởng đính kèm.", null);
            return;
        }

        if (mail.IsClaimed)
        {
            onComplete?.Invoke(false, "Bạn đã nhận phần thưởng của thư này rồi.", null);
            return;
        }

        if (IsClaiming)
        {
            onComplete?.Invoke(false, "Đang xử lý nhận quà, vui lòng chờ giây lát...", null);
            return;
        }

        IsClaiming = true;
        string serverId = !string.IsNullOrWhiteSpace(mail.ServerId) ? mail.ServerId : GetCurrentServerId();

        MailRepository.Instance.ClaimMailReward(
            serverId,
            mail.MailId,
            onSuccess: outcome =>
            {
                IsClaiming = false;
                ApplyClaimedMailState(mail.MailId, outcome != null ? outcome.ClaimedAt : DateTime.UtcNow.ToString("o"));
                SaveLocalStateCache();
                OnMailboxUpdated?.Invoke();
                OnMailRewardsClaimed?.Invoke(outcome);
                onComplete?.Invoke(true, outcome != null && !string.IsNullOrEmpty(outcome.Message) ? outcome.Message : "Nhận quà thành công!", outcome);
            },
            onFailure: err =>
            {
                IsClaiming = false;
                Debug.LogWarning($"[MailService] Nhận quà thư '{mail.MailId}' thất bại: {err}");
                onComplete?.Invoke(false, err, null);
            });
    }

    /// <summary>
    /// Nhận tất cả phần thưởng từ mọi bức thư chưa nhận trong hòm thư qua Cloud Function 'claimAllMailRewards'.
    /// </summary>
    public void ClaimAllMailRewards(Action<bool, string, MailClaimOutcome> onComplete = null)
    {
        if (UnclaimedRewardMailCount <= 0)
        {
            onComplete?.Invoke(false, "Không có thư nào còn phần thưởng chưa nhận.", null);
            return;
        }

        if (IsClaiming)
        {
            onComplete?.Invoke(false, "Đang xử lý nhận quà, vui lòng chờ giây lát...", null);
            return;
        }

        IsClaiming = true;
        string serverId = GetCurrentServerId();

        MailRepository.Instance.ClaimAllMailRewards(
            serverId,
            onSuccess: outcome =>
            {
                IsClaiming = false;
                string claimedAt = outcome != null && !string.IsNullOrEmpty(outcome.ClaimedAt)
                    ? outcome.ClaimedAt
                    : DateTime.UtcNow.ToString("o");

                if (outcome != null && outcome.ClaimedMailIds != null && outcome.ClaimedMailIds.Count > 0)
                {
                    for (int i = 0; i < outcome.ClaimedMailIds.Count; i++)
                    {
                        ApplyClaimedMailState(outcome.ClaimedMailIds[i], claimedAt);
                    }
                }
                else
                {
                    for (int i = 0; i < mails.Count; i++)
                    {
                        if (mails[i] != null && mails[i].HasUnclaimedRewards)
                        {
                            ApplyClaimedMailState(mails[i].MailId, claimedAt);
                        }
                    }
                }

                SaveLocalStateCache();
                OnMailboxUpdated?.Invoke();
                OnMailRewardsClaimed?.Invoke(outcome);
                onComplete?.Invoke(true, outcome != null && !string.IsNullOrEmpty(outcome.Message) ? outcome.Message : "Đã nhận tất cả phần thưởng!", outcome);
            },
            onFailure: err =>
            {
                IsClaiming = false;
                Debug.LogWarning($"[MailService] Nhận tất cả quà thư thất bại: {err}");
                onComplete?.Invoke(false, err, null);
            });
    }

    private void ApplyClaimedMailState(string mailId, string claimedAt)
    {
        if (string.IsNullOrWhiteSpace(mailId)) return;
        string cleanId = mailId.Trim();
        localReadIds.Add(cleanId);
        localClaimedIds.Add(cleanId);

        var target = GetMailById(cleanId);
        if (target != null)
        {
            target.IsRead = true;
            target.IsClaimed = true;
            target.ClaimedAt = claimedAt ?? "";
        }
    }

    // ── Xây dựng danh sách ô hiển thị phần thưởng (Reward.prefab) ─────────────

    /// <summary>
    /// Chuyển đổi phần thưởng đính kèm của một bức thư thành danh sách các ô <see cref="MailRewardSlotDisplayData"/>
    /// để hiển thị trên ScrollView ngang của PanelLetter.
    /// </summary>
    public List<MailRewardSlotDisplayData> BuildRewardSlots(SystemMailData mail, Sprite defaultCurrencyRefSprite = null)
    {
        var result = new List<MailRewardSlotDisplayData>();
        if (mail == null || !mail.HasRewards || mail.Rewards == null) return result;

        EnsureCurrencySpritesLoaded(defaultCurrencyRefSprite);

        var r = mail.Rewards;

        if (r.Gold > 0)
        {
            result.Add(new MailRewardSlotDisplayData
            {
                IsCurrency = true,
                CurrencyType = "GOLD",
                ItemId = "currency_gold",
                DisplayName = "Vàng",
                Quantity = r.Gold,
                Rarity = ItemRarity.Rare,
                Icon = cachedGoldSprite != null ? cachedGoldSprite : defaultCurrencyRefSprite,
                IsClaimed = mail.IsClaimed
            });
        }

        if (r.Gems > 0)
        {
            result.Add(new MailRewardSlotDisplayData
            {
                IsCurrency = true,
                CurrencyType = "GEMS",
                ItemId = "currency_gems",
                DisplayName = "Ngọc",
                Quantity = r.Gems,
                Rarity = ItemRarity.Legendary,
                Icon = cachedGemsSprite != null ? cachedGemsSprite : defaultCurrencyRefSprite,
                IsClaimed = mail.IsClaimed
            });
        }

        if (r.Energy > 0)
        {
            result.Add(new MailRewardSlotDisplayData
            {
                IsCurrency = true,
                CurrencyType = "ENERGY",
                ItemId = "currency_energy",
                DisplayName = "Thể Lực",
                Quantity = r.Energy,
                Rarity = ItemRarity.Epic,
                Icon = cachedEnergySprite != null ? cachedEnergySprite : defaultCurrencyRefSprite,
                IsClaimed = mail.IsClaimed
            });
        }

        if (r.Items != null)
        {
            var itemDb = ItemDatabaseSO.Instance;
            for (int i = 0; i < r.Items.Count; i++)
            {
                var item = r.Items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId) || item.Quantity <= 0) continue;

                ItemConfigSO cfg = itemDb != null ? itemDb.GetItem(item.ItemId) : null;
                if (cfg == null && SystemConfigManager.HasInstance)
                {
                    cfg = SystemConfigManager.Instance.GetItemConfig(item.ItemId);
                }

                ItemRarity rarity = cfg != null
                    ? cfg.Rarity
                    : (ItemRarity)Mathf.Clamp(item.Rarity, 0, 4);

                Sprite icon = cfg != null && cfg.Icon != null ? cfg.Icon : null;
                string displayName = !string.IsNullOrWhiteSpace(item.ItemName)
                    ? item.ItemName
                    : (cfg != null && !string.IsNullOrWhiteSpace(cfg.ItemName) ? cfg.ItemName : item.ItemId);

                result.Add(new MailRewardSlotDisplayData
                {
                    IsCurrency = false,
                    CurrencyType = "",
                    ItemId = item.ItemId,
                    DisplayName = displayName,
                    Quantity = item.Quantity,
                    Rarity = rarity,
                    Icon = icon,
                    IsClaimed = mail.IsClaimed
                });
            }
        }

        return result;
    }

    /// <summary>
    /// Lấy Sprite biểu tượng tiền tệ ("GOLD", "GEMS", "ENERGY") dùng chung cho Hộp thư và Chiến dịch.
    /// </summary>
    public Sprite ResolveCurrencySprite(string currencyType, Sprite referenceSprite = null)
    {
        EnsureCurrencySpritesLoaded(referenceSprite);
        string key = (currencyType ?? "").Trim().ToUpperInvariant();
        switch (key)
        {
            case "GOLD":
                return cachedGoldSprite;
            case "GEMS":
                return cachedGemsSprite;
            case "ENERGY":
                return cachedEnergySprite;
            default:
                return null;
        }
    }

    /// <summary>
    /// Nạp 3 Sprite Tiền tệ từ SpriteSheet "Biểu tượng game tia sét, xu vàng và pha lê.png":
    /// - _0: Tia sét (Thể lực / Energy) - rect (41, 0, 683, 724)
    /// - _1: Xu vàng (Vàng / Gold)     - rect (724, 0, 689, 724)
    /// - _2: Pha lê (Ngọc / Gems)      - rect (1448, 0, 668, 724)
    /// </summary>
    private void EnsureCurrencySpritesLoaded(Sprite referenceSprite = null)
    {
        if (cachedEnergySprite != null && cachedGoldSprite != null && cachedGemsSprite != null)
        {
            return;
        }

#if UNITY_EDITOR
        UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(
            "Assets/Image/UI/Biểu tượng game tia sét, xu vàng và pha lê.png");
        if (assets != null)
        {
            foreach (var obj in assets)
            {
                if (obj is Sprite sp)
                {
                    AssignCurrencySpriteByName(sp);
                }
            }
        }
#endif

        if (cachedEnergySprite == null || cachedGoldSprite == null || cachedGemsSprite == null)
        {
            Sprite[] loadedSprites = Resources.FindObjectsOfTypeAll<Sprite>();
            if (loadedSprites != null)
            {
                for (int i = 0; i < loadedSprites.Length; i++)
                {
                    AssignCurrencySpriteByName(loadedSprites[i]);
                }
            }
        }

        // Fallback cắt trực tiếp từ Texture2D của Reward.prefab (vốn đang gắn sẵn _2) khi chạy bản Build
        Texture2D sheetTex = referenceSprite != null ? referenceSprite.texture : null;
        if (sheetTex == null && cachedGemsSprite != null) sheetTex = cachedGemsSprite.texture;
        if (sheetTex == null && cachedGoldSprite != null) sheetTex = cachedGoldSprite.texture;

        if (sheetTex != null && sheetTex.width >= 2116 && sheetTex.height >= 724)
        {
            if (cachedEnergySprite == null)
            {
                cachedEnergySprite = Sprite.Create(
                    sheetTex,
                    new Rect(41f, 0f, 683f, 724f),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
            if (cachedGoldSprite == null)
            {
                cachedGoldSprite = Sprite.Create(
                    sheetTex,
                    new Rect(724f, 0f, 689f, 724f),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
            if (cachedGemsSprite == null)
            {
                cachedGemsSprite = Sprite.Create(
                    sheetTex,
                    new Rect(1448f, 0f, 668f, 724f),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }
    }

    private void AssignCurrencySpriteByName(Sprite sp)
    {
        if (sp == null || string.IsNullOrEmpty(sp.name)) return;
        if (sp.name.EndsWith("pha lê_0", StringComparison.OrdinalIgnoreCase))
        {
            cachedEnergySprite = sp;
        }
        else if (sp.name.EndsWith("pha lê_1", StringComparison.OrdinalIgnoreCase))
        {
            cachedGoldSprite = sp;
        }
        else if (sp.name.EndsWith("pha lê_2", StringComparison.OrdinalIgnoreCase))
        {
            cachedGemsSprite = sp;
        }
    }
}
