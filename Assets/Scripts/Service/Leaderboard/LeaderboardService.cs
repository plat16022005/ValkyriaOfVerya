using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Quản lý nghiệp vụ Bảng Xếp Hạng: cache theo danh mục, tải từ Server và cung cấp fallback cục bộ tức thì.
/// </summary>
public class LeaderboardService
{
    private static LeaderboardService instance;
    public static LeaderboardService Instance => instance ?? (instance = new LeaderboardService());

    private const float CacheFreshSeconds = 60f;
    private const float ManualRefreshCooldownSeconds = 5f;

    private readonly LeaderboardRepository repository;
    private readonly Dictionary<LeaderboardCategory, LeaderboardPageData> cachedPages = new Dictionary<LeaderboardCategory, LeaderboardPageData>();
    private readonly Dictionary<LeaderboardCategory, float> lastFetchedAt = new Dictionary<LeaderboardCategory, float>();
    private readonly Dictionary<LeaderboardCategory, float> lastManualRefreshAt = new Dictionary<LeaderboardCategory, float>();

    public bool IsBusy { get; private set; }

    public event Action<LeaderboardCategory, LeaderboardPageData> OnLeaderboardUpdated;
    public event Action<bool> OnBusyStateChanged;
    public event Action<string> OnStatusMessage;

    public LeaderboardService() : this(LeaderboardRepository.Instance)
    {
    }

    public LeaderboardService(LeaderboardRepository customRepo)
    {
        repository = customRepo ?? LeaderboardRepository.Instance;
    }

    public LeaderboardPageData GetCachedOrFallback(LeaderboardCategory category)
    {
        if (cachedPages.TryGetValue(category, out var page) && page != null)
        {
            return page;
        }
        return LeaderboardFallbackBuilder.CreateLocalFallback(category);
    }

    public bool HasFreshCache(LeaderboardCategory category)
    {
        return cachedPages.ContainsKey(category) &&
               lastFetchedAt.TryGetValue(category, out float t) &&
               (Time.realtimeSinceStartup - t) < CacheFreshSeconds;
    }

    public void InvalidateCache()
    {
        cachedPages.Clear();
        lastFetchedAt.Clear();
        lastManualRefreshAt.Clear();
    }

    public void FetchLeaderboard(
        LeaderboardCategory category,
        bool forceRefresh = false,
        int limit = 50,
        Action<LeaderboardPageData> onComplete = null)
    {
        if (forceRefresh)
        {
            if (lastManualRefreshAt.TryGetValue(category, out float lastManual) &&
                (Time.realtimeSinceStartup - lastManual) < ManualRefreshCooldownSeconds)
            {
                OnStatusMessage?.Invoke("Vui lòng chờ vài giây trước khi làm mới lại.");
                if (cachedPages.TryGetValue(category, out var existingPage) && existingPage != null)
                {
                    OnLeaderboardUpdated?.Invoke(category, existingPage);
                    onComplete?.Invoke(existingPage);
                }
                else
                {
                    var fb = GetCachedOrFallback(category);
                    onComplete?.Invoke(fb);
                }
                return;
            }

            lastManualRefreshAt[category] = Time.realtimeSinceStartup;
        }
        else if (HasFreshCache(category))
        {
            var cached = cachedPages[category];
            OnLeaderboardUpdated?.Invoke(category, cached);
            onComplete?.Invoke(cached);
            return;
        }

        IsBusy = true;
        OnBusyStateChanged?.Invoke(true);

        repository.GetLeaderboard(
            ResolveServerId(),
            category,
            limit,
            onSuccess: page =>
            {
                IsBusy = false;
                OnBusyStateChanged?.Invoke(false);

                if (page != null)
                {
                    cachedPages[category] = page;
                    lastFetchedAt[category] = Time.realtimeSinceStartup;
                    OnLeaderboardUpdated?.Invoke(category, page);
                    onComplete?.Invoke(page);
                }
                else
                {
                    var fb = GetCachedOrFallback(category);
                    OnLeaderboardUpdated?.Invoke(category, fb);
                    onComplete?.Invoke(fb);
                }
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnBusyStateChanged?.Invoke(false);
                OnStatusMessage?.Invoke(string.IsNullOrWhiteSpace(err) ? "Chưa thể kết nối máy chủ." : err);

                var fb = GetCachedOrFallback(category);
                OnLeaderboardUpdated?.Invoke(category, fb);
                onComplete?.Invoke(fb);
            });
    }

    private static string ResolveServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
    }
}
