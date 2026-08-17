using System;
using System.Collections;
using UnityEngine;
using Firebase;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Service] Singleton quản lý Firebase App và cung cấp <see cref="RemoteGameConfig"/> từ Firestore.
/// Sử dụng callback pattern để tránh memory leak và hỗ trợ retry an toàn.
/// Collection: GameInfo → Document: Information
/// </summary>
public class FirebaseService : MonoBehaviour
{
    // ── Singleton ────────────────────────────────────────────────────────────
    public static FirebaseService Instance { get; private set; }

    // ── Firestore path ───────────────────────────────────────────────────────
    private const string COLLECTION = "GameInfo";
    private const string DOCUMENT   = "Information";

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ── Public API ───────────────────────────────────────────────────────────
    /// <summary>
    /// Khởi tạo Firebase và tải <see cref="RemoteGameConfig"/> từ Firestore.
    /// Kết quả trả về thông qua callback, không dùng event để tránh memory leak khi retry.
    /// </summary>
    /// <param name="onSuccess">Callback nhận <see cref="RemoteGameConfig"/> khi thành công.</param>
    /// <param name="onFailure">Callback nhận thông báo lỗi khi thất bại.</param>
    public void FetchConfig(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        StartCoroutine(FetchRoutine(onSuccess, onFailure));
    }

    // ── Internal Coroutine ───────────────────────────────────────────────────
    private IEnumerator FetchRoutine(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        // ── 1. Kiểm tra Firebase dependencies ────────────────────────────────
        bool done = false;
        string error = null;

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result != DependencyStatus.Available)
                error = $"Firebase dependency error: {task.Result}";
            else
                Debug.Log("[FirebaseService] Dependencies OK.");
            done = true;
        });

        yield return new WaitUntil(() => done);

        if (error != null)
        {
            Debug.LogError($"[FirebaseService] {error}");
            onFailure?.Invoke(error);
            yield break;
        }

        // ── 2. Fetch document từ Firestore ────────────────────────────────────
        done  = false;
        error = null;
        RemoteGameConfig config = null;

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION)
            .Document(DOCUMENT)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    error = task.Exception?.Flatten().InnerException?.Message
                            ?? "Không thể tải dữ liệu từ Firestore.";
                }
                else
                {
                    DocumentSnapshot snap = task.Result;
                    if (snap.Exists)
                    {
                        config = new RemoteGameConfig
                        {
                            Version             = snap.TryGetValue("Version",             out string ver)    ? ver    : "1.0.0",
                            MinSupportedVersion = snap.TryGetValue("MinSupportedVersion",  out string minVer) ? minVer : "1.0.0",
                            SaveDataVersion     = snap.TryGetValue("SaveDataVersion",      out long   sv)     ? (int)sv : 1,
                            ConfigVersion       = snap.TryGetValue("ConfigVersion",        out long   cv)     ? (int)cv : 1,
                            Maintenance         = snap.TryGetValue("Maintenance",          out bool   maint)  ? maint  : false,
                            MaintenanceMessage  = snap.TryGetValue("MaintenanceMessage",   out string msg)    ? msg    : "Hệ thống đang bảo trì.",
                        };
                    }
                    else
                    {
                        error = "Document GameInfo/Information không tồn tại trên Firestore.";
                    }
                }
                done = true;
            });

        yield return new WaitUntil(() => done);

        if (error != null)
        {
            Debug.LogError($"[FirebaseService] Firestore error: {error}");
            onFailure?.Invoke(error);
            yield break;
        }

        Debug.Log($"[FirebaseService] Tải thành công. " +
                  $"Version={config.Version}, MinSupported={config.MinSupportedVersion}, Maintenance={config.Maintenance}");
        onSuccess?.Invoke(config);
    }
}
