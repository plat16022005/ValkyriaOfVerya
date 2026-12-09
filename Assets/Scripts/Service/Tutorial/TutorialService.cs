using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Auth;

/// <summary>
/// [Service] Quản lý kịch bản Tutorial, tiến độ hoàn thành (kết hợp Firestore <c>Progress.CompletedTutorials</c> + PlayerPrefs)
/// và phát sự kiện gameplay cho <see cref="TutorialController"/>.
/// </summary>
public class TutorialService
{
    private static TutorialService instance;
    public static TutorialService Instance => instance ?? (instance = new TutorialService());

    private readonly List<TutorialSequenceSO> sequences = new List<TutorialSequenceSO>();
    private readonly HashSet<string> localCompletedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> sessionCompletedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private bool sequencesLoaded;
    private string loadedPrefsKey = "";

    public event Action<string> OnGameEvent;

    public IReadOnlyList<TutorialSequenceSO> Sequences
    {
        get
        {
            EnsureSequencesLoaded();
            return sequences;
        }
    }

    public void EnsureSequencesLoaded()
    {
        if (sequencesLoaded) return;
        sequencesLoaded = true;
        sequences.Clear();

        TutorialSequenceSO[] loaded = Resources.LoadAll<TutorialSequenceSO>("Tutorial");
        if (loaded != null && loaded.Length > 0)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && !string.IsNullOrWhiteSpace(loaded[i].TutorialId))
                {
                    sequences.Add(loaded[i]);
                }
            }
        }

        sequences.Sort((a, b) => a.Order.CompareTo(b.Order));
    }

    public bool IsCompleted(string tutorialId)
    {
        if (string.IsNullOrWhiteSpace(tutorialId)) return true;
        string clean = tutorialId.Trim();

        if (sessionCompletedIds.Contains(clean)) return true;
        return IsPersistedCompleted(clean);
    }

    public bool IsPersistedCompleted(string tutorialId)
    {
        if (string.IsNullOrWhiteSpace(tutorialId)) return true;
        string clean = tutorialId.Trim();

        EnsureLocalCacheSynced();
        if (localCompletedIds.Contains(clean)) return true;

        var progress = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Progress : null;
        if (progress != null && progress.IsTutorialCompleted(clean))
        {
            localCompletedIds.Add(clean);
            SaveLocalCache();
            return true;
        }

        return false;
    }

    public TutorialSequenceSO GetNextEligibleSequence(string sceneName)
    {
        return GetNextEligibleSequenceInternal(sceneName, null);
    }

    public TutorialSequenceSO GetNextEligibleSequenceForEvent(string eventKey, string sceneName = null)
    {
        if (string.IsNullOrWhiteSpace(eventKey)) return null;
        return GetNextEligibleSequenceInternal(sceneName, eventKey);
    }

    private TutorialSequenceSO GetNextEligibleSequenceInternal(string sceneName, string eventKey)
    {
        EnsureSequencesLoaded();
        EnsureLocalCacheSynced();

        string cleanScene = string.IsNullOrWhiteSpace(sceneName) ? "" : sceneName.Trim();
        string cleanEventKey = string.IsNullOrWhiteSpace(eventKey) ? "" : eventKey.Trim();

        var mgr = PlayerDataManager.Instance;
        int currentLevel = mgr != null && mgr.Profile != null ? Mathf.Max(1, mgr.Profile.Level) : 1;
        string currentMaxStage = mgr != null && mgr.Progress != null
            ? mgr.Progress.MaxStage
            : "1-1";
        int currentStageOrder = ParseStageOrder(currentMaxStage);

        for (int i = 0; i < sequences.Count; i++)
        {
            var seq = sequences[i];
            if (seq == null || string.IsNullOrWhiteSpace(seq.TutorialId)) continue;

            string seqEvent = string.IsNullOrWhiteSpace(seq.TriggerEventKey) ? "" : seq.TriggerEventKey.Trim();
            if (string.IsNullOrEmpty(cleanEventKey))
            {
                if (!string.IsNullOrEmpty(seqEvent)) continue;
            }
            else
            {
                if (!string.Equals(seqEvent, cleanEventKey, StringComparison.OrdinalIgnoreCase)) continue;
            }

            if (!string.IsNullOrEmpty(seq.TriggerSceneName) &&
                !string.IsNullOrEmpty(cleanScene) &&
                !string.Equals(seq.TriggerSceneName.Trim(), cleanScene, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsCompleted(seq.TutorialId)) continue;

            if (!string.IsNullOrWhiteSpace(seq.SkipIfMaxStageAtLeast))
            {
                int skipThreshold = ParseStageOrder(seq.SkipIfMaxStageAtLeast);
                if (skipThreshold > 0 && currentStageOrder >= skipThreshold)
                {
                    MarkCompletedLocallyOnly(seq.TutorialId);
                    continue;
                }
            }

            if (!string.IsNullOrWhiteSpace(seq.SkipIfStageCleared) &&
                CampaignService.Instance.IsStageCleared(seq.SkipIfStageCleared))
            {
                MarkCompletedLocallyOnly(seq.TutorialId);
                continue;
            }

            if (seq.RequiredMinPlayerLevel > 0 && currentLevel < seq.RequiredMinPlayerLevel)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(seq.RequiredMinMaxStage))
            {
                int minStageOrder = ParseStageOrder(seq.RequiredMinMaxStage);
                if (minStageOrder > 0 && currentStageOrder < minStageOrder)
                {
                    continue;
                }
            }

            if (!string.IsNullOrWhiteSpace(seq.RequiredStageCleared) &&
                !CampaignService.Instance.IsStageCleared(seq.RequiredStageCleared))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(seq.RequiredBattleStageId))
            {
                string activeBattleStageId = ResolveActiveBattleStageId();

                if (!string.Equals(
                    CampaignDatabaseSO.NormalizeStageId(activeBattleStageId),
                    CampaignDatabaseSO.NormalizeStageId(seq.RequiredBattleStageId),
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            if (!string.IsNullOrWhiteSpace(seq.RequiredPreviousTutorialId) &&
                !IsCompleted(seq.RequiredPreviousTutorialId))
            {
                continue;
            }

            return seq;
        }

        return null;
    }

    public static string ResolveActiveBattleStageId()
    {
        if (CampaignBattleContext.HasActiveCampaignStage && !string.IsNullOrWhiteSpace(CampaignBattleContext.ActiveStageId))
        {
            return CampaignBattleContext.ActiveStageId;
        }
        if (BattleResultController.Instance != null && !string.IsNullOrWhiteSpace(BattleResultController.Instance.ActiveStageId))
        {
            return BattleResultController.Instance.ActiveStageId;
        }
        return CampaignBattleContext.ActiveStageId ?? "";
    }

    public void MarkCompleted(string tutorialId)
    {
        if (string.IsNullOrWhiteSpace(tutorialId)) return;
        string clean = tutorialId.Trim();
        sessionCompletedIds.Remove(clean);
        if (IsPersistedCompleted(clean)) return;

        MarkCompletedLocallyOnly(clean);
        TutorialRepository.Instance.CompleteTutorials(ResolveServerId(), new[] { clean });
    }

    public void MarkSequenceCompleted(TutorialSequenceSO sequence)
    {
        if (sequence == null || string.IsNullOrWhiteSpace(sequence.TutorialId)) return;
        string clean = sequence.TutorialId.Trim();
        string deferTarget = string.IsNullOrWhiteSpace(sequence.DeferPersistUntilTutorialId)
            ? ""
            : sequence.DeferPersistUntilTutorialId.Trim();

        if (!string.IsNullOrEmpty(deferTarget) && !IsPersistedCompleted(deferTarget))
        {
            sessionCompletedIds.Add(clean);
            return;
        }

        EnsureSequencesLoaded();
        var toPersist = new List<string>();
        if (!IsPersistedCompleted(clean))
        {
            toPersist.Add(clean);
        }
        sessionCompletedIds.Remove(clean);

        for (int i = 0; i < sequences.Count; i++)
        {
            var other = sequences[i];
            if (other == null || string.IsNullOrWhiteSpace(other.TutorialId) || string.IsNullOrWhiteSpace(other.DeferPersistUntilTutorialId))
            {
                continue;
            }

            if (string.Equals(other.DeferPersistUntilTutorialId.Trim(), clean, StringComparison.OrdinalIgnoreCase))
            {
                string otherId = other.TutorialId.Trim();
                sessionCompletedIds.Remove(otherId);
                if (!IsPersistedCompleted(otherId) && !toPersist.Contains(otherId))
                {
                    toPersist.Add(otherId);
                }
            }
        }

        if (toPersist.Count == 0) return;

        for (int i = 0; i < toPersist.Count; i++)
        {
            MarkCompletedLocallyOnly(toPersist[i]);
        }

        TutorialRepository.Instance.CompleteTutorials(ResolveServerId(), toPersist);
    }

    public void ClearDeferredSessionCompletionsFor(string companionTutorialId)
    {
        if (string.IsNullOrWhiteSpace(companionTutorialId)) return;
        string clean = companionTutorialId.Trim();
        EnsureSequencesLoaded();

        for (int i = 0; i < sequences.Count; i++)
        {
            var other = sequences[i];
            if (other == null || string.IsNullOrWhiteSpace(other.TutorialId) || string.IsNullOrWhiteSpace(other.DeferPersistUntilTutorialId))
            {
                continue;
            }

            if (string.Equals(other.DeferPersistUntilTutorialId.Trim(), clean, StringComparison.OrdinalIgnoreCase))
            {
                sessionCompletedIds.Remove(other.TutorialId.Trim());
            }
        }
    }

    public void SkipAllRemaining()
    {
        EnsureSequencesLoaded();
        var toComplete = new List<string>();
        for (int i = 0; i < sequences.Count; i++)
        {
            var seq = sequences[i];
            if (seq == null || string.IsNullOrWhiteSpace(seq.TutorialId)) continue;
            string clean = seq.TutorialId.Trim();
            if (!IsCompleted(clean))
            {
                MarkCompletedLocallyOnly(clean);
                toComplete.Add(clean);
            }
        }

        if (toComplete.Count > 0)
        {
            TutorialRepository.Instance.CompleteTutorials(ResolveServerId(), toComplete);
        }
    }

    public void NotifyEvent(string eventKey)
    {
        if (string.IsNullOrWhiteSpace(eventKey)) return;
        OnGameEvent?.Invoke(eventKey.Trim());
    }

    public void GrantAndDeployTutorialHero(string heroId, bool autoDeployToFormation, int preferredSlotIndex = 1)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        string cleanHeroId = heroId.Trim();

        PlayerDataManager.Instance?.GrantHeroAndAutoDeployLocally(cleanHeroId, autoDeployToFormation, preferredSlotIndex);
        RewardToastPopup.ShowHero(cleanHeroId, 1, isNew: true);

        TutorialRepository.Instance.ClaimTutorialHeroReward(
            ResolveServerId(),
            cleanHeroId,
            autoDeployToFormation,
            preferredSlotIndex,
            onSuccess: (heroes, formation, totalCp) =>
            {
                if (PlayerDataManager.Instance == null) return;
                if (heroes != null) PlayerDataManager.Instance.ApplyHeroes(heroes);
                if (formation != null) PlayerDataManager.Instance.ApplyFormation(formation);
                if (PlayerDataManager.Instance.Profile != null && totalCp > 0L)
                {
                    PlayerDataManager.Instance.Profile.TotalCombatPower = totalCp;
                    PlayerDataManager.Instance.ApplyProfile(PlayerDataManager.Instance.Profile);
                }
            });
    }

    public void GrantTutorialItemReward(string rewardKey)
    {
        if (string.IsNullOrWhiteSpace(rewardKey)) return;
        string cleanKey = rewardKey.Trim();

        bool optimisticShown = false;
        if (PlayerDataManager.Instance != null && InventoryService.Instance != null)
        {
            var invDoc = PlayerDataManager.Instance.Inventory;
            if (string.Equals(cleanKey, "tut_irina_shards", StringComparison.OrdinalIgnoreCase) &&
                invDoc != null && invDoc.Items != null)
            {
                bool alreadyOwned = InventoryService.Instance.IsHeroOwned("hero_irina");
                int curShards = InventoryService.Instance.GetItemCount("shard_hero_irina");
                var toastEntries = new List<RewardToastEntry>();

                if (!alreadyOwned && curShards < 30)
                {
                    invDoc.Items["shard_hero_irina"] = curShards + 30;
                    toastEntries.Add(BuildTutorialItemToastEntry("shard_hero_irina", 30));
                    optimisticShown = true;
                }

                int curExp2 = InventoryService.Instance.GetItemCount("item_02");
                if (curExp2 < 1)
                {
                    invDoc.Items["item_02"] = 1;
                    toastEntries.Add(BuildTutorialItemToastEntry("item_02", 1));
                }

                if (toastEntries.Count > 0)
                {
                    PlayerDataManager.Instance.ApplyInventory(invDoc);
                    InventoryService.Instance.NotifyInventoryChanged();
                    RewardToastPopup.ShowBatch(toastEntries);
                }
            }
            else if (string.Equals(cleanKey, "tut_gacha_ayu_ticket", StringComparison.OrdinalIgnoreCase) &&
                     invDoc != null && invDoc.Items != null)
            {
                bool alreadyOwnedAyu = InventoryService.Instance.IsHeroOwned("hero_ayu");
                int curTickets = InventoryService.Instance.GetItemCount(GachaBannerService.ITEM_ID_STANDARD_TICKET);
                if (!alreadyOwnedAyu && curTickets < 1)
                {
                    invDoc.Items[GachaBannerService.ITEM_ID_STANDARD_TICKET] = curTickets + 1;
                    PlayerDataManager.Instance.ApplyInventory(invDoc);
                    InventoryService.Instance.NotifyInventoryChanged();
                    RewardToastPopup.ShowItem(GachaBannerService.ITEM_ID_STANDARD_TICKET, 1);
                    optimisticShown = true;
                }
            }
        }

        TutorialRepository.Instance.ClaimTutorialItemReward(
            ResolveServerId(),
            cleanKey,
            onSuccess: res =>
            {
                if (PlayerDataManager.Instance == null || res == null) return;
                if (res.Inventory != null)
                {
                    PlayerDataManager.Instance.ApplyInventory(res.Inventory);
                    InventoryService.Instance?.NotifyInventoryChanged();
                }
                if (res.Wallet != null)
                {
                    PlayerDataManager.Instance.ApplyWallet(res.Wallet);
                }
                if (res.Equipments != null)
                {
                    PlayerDataManager.Instance.ApplyEquipments(res.Equipments);
                }

                if (!optimisticShown && res.NewlyGranted)
                {
                    var batch = new List<RewardToastEntry>();
                    if (res.GrantedItems != null)
                    {
                        for (int i = 0; i < res.GrantedItems.Count; i++)
                        {
                            batch.Add(BuildTutorialItemToastEntry(res.GrantedItems[i].itemId, res.GrantedItems[i].qty));
                        }
                    }
                    if (res.GrantedEquipments != null && EquipmentService.Instance != null)
                    {
                        for (int i = 0; i < res.GrantedEquipments.Count; i++)
                        {
                            var disp = EquipmentService.Instance.BuildDisplayData(res.GrantedEquipments[i]);
                            if (disp != null)
                            {
                                batch.Add(new RewardToastEntry
                                {
                                    Kind = RewardToastKind.Equipment,
                                    Icon = disp.Icon,
                                    Title = disp.Name,
                                    Subtitle = $"Trang bị • {disp.RarityName}",
                                    Quantity = 1L,
                                    AccentColor = disp.RarityColor
                                });
                            }
                        }
                    }
                    if (batch.Count > 0)
                    {
                        RewardToastPopup.ShowBatch(batch);
                    }
                }
            });
    }

    private static RewardToastEntry BuildTutorialItemToastEntry(string itemId, int qty)
    {
        ItemConfigSO cfg = !string.IsNullOrEmpty(itemId) && ItemDatabaseSO.Instance != null
            ? ItemDatabaseSO.Instance.GetItem(itemId)
            : null;
        return new RewardToastEntry
        {
            Kind = RewardToastKind.Item,
            Icon = cfg != null ? cfg.Icon : null,
            Title = cfg != null && !string.IsNullOrWhiteSpace(cfg.ItemName) ? cfg.ItemName : itemId,
            Subtitle = cfg != null && cfg.Type == ItemType.Shard ? "Mảnh Tướng" : string.Empty,
            Quantity = Math.Max(1, qty),
            AccentColor = new Color(0.28f, 0.68f, 1f, 1f)
        };
    }

    public void ResetLocalProgress()
    {
        sessionCompletedIds.Clear();
        localCompletedIds.Clear();
        string key = BuildPrefsKey();
        if (!string.IsNullOrEmpty(key))
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
        var progress = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Progress : null;
        if (progress != null && progress.CompletedTutorials != null)
        {
            progress.CompletedTutorials.Clear();
        }
        loadedPrefsKey = "";
    }

    private void MarkCompletedLocallyOnly(string tutorialId)
    {
        EnsureLocalCacheSynced();
        localCompletedIds.Add(tutorialId);
        SaveLocalCache();

        var progress = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Progress : null;
        if (progress != null)
        {
            if (progress.CompletedTutorials == null)
            {
                progress.CompletedTutorials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
            progress.CompletedTutorials.Add(tutorialId);
        }
    }

    private void EnsureLocalCacheSynced()
    {
        string key = BuildPrefsKey();
        if (string.IsNullOrEmpty(key)) return;
        if (string.Equals(loadedPrefsKey, key, StringComparison.Ordinal)) return;

        loadedPrefsKey = key;
        localCompletedIds.Clear();

        string raw = PlayerPrefs.GetString(key, "");
        if (!string.IsNullOrEmpty(raw))
        {
            string[] parts = raw.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(parts[i]))
                {
                    localCompletedIds.Add(parts[i].Trim());
                }
            }
        }

        var progress = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Progress : null;
        if (progress != null && progress.CompletedTutorials != null)
        {
            foreach (var id in progress.CompletedTutorials)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    localCompletedIds.Add(id.Trim());
                }
            }
        }
    }

    private void SaveLocalCache()
    {
        string key = BuildPrefsKey();
        if (string.IsNullOrEmpty(key)) return;
        PlayerPrefs.SetString(key, string.Join("|", localCompletedIds));
        PlayerPrefs.Save();
    }

    private static string BuildPrefsKey()
    {
        string uid = ResolveCurrentUserId();
        if (string.IsNullOrEmpty(uid)) return "";
        return $"VoV_Tut_{ResolveServerId()}_{uid}";
    }

    private static string ResolveCurrentUserId()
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

    private static string ResolveServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId.Trim().ToLowerInvariant()
            : "server-1";
    }

    private static int ParseStageOrder(string stageId)
    {
        if (string.IsNullOrWhiteSpace(stageId)) return 0;
        string normalized = CampaignDatabaseSO.NormalizeStageId(stageId);
        string[] parts = normalized.Split('-');
        if (parts.Length >= 2 &&
            int.TryParse(parts[0], out int chapter) &&
            int.TryParse(parts[1], out int stage))
        {
            return Mathf.Max(1, chapter) * 1000 + Mathf.Max(1, stage);
        }
        return 0;
    }
}
