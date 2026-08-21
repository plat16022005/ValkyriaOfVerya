using System;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore để lấy cấu hình game từ document "GameInfo/Information".
/// </summary>
public class GameConfigRepository : IGameConfigRepository
{
    // ── Firestore path constants ─────────────────────────────────────────────
    private const string COLLECTION_GAME_INFO = "GameInfo";
    private const string DOCUMENT_INFORMATION = "Information";

    // ── Singleton Instance ───────────────────────────────────────────────────
    public static GameConfigRepository Instance { get; } = new GameConfigRepository();

    /// <summary>
    /// Lấy dữ liệu cấu hình <see cref="RemoteGameConfig"/> từ Firestore.
    /// </summary>
    public void GetRemoteConfig(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_GAME_INFO)
            .Document(DOCUMENT_INFORMATION)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? "Không thể tải dữ liệu cấu hình từ Firestore.";
                    Debug.LogError($"[GameConfigRepository] GetRemoteConfig Error: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (!snap.Exists)
                {
                    string error = "Document GameInfo/Information không tồn tại trên Firestore.";
                    Debug.LogError($"[GameConfigRepository] {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                RemoteGameConfig config = new RemoteGameConfig
                {
                    Version             = snap.TryGetValue("Version",             out string ver)    ? ver    : "1.0.0",
                    MinSupportedVersion = snap.TryGetValue("MinSupportedVersion",  out string minVer) ? minVer : "1.0.0",
                    SaveDataVersion     = snap.TryGetValue("SaveDataVersion",      out long   sv)     ? (int)sv : 1,
                    ConfigVersion       = snap.TryGetValue("ConfigVersion",        out long   cv)     ? (int)cv : 1,
                    Maintenance         = snap.TryGetValue("Maintenance",          out bool   maint)  ? maint  : false,
                    MaintenanceMessage  = snap.TryGetValue("MaintenanceMessage",   out string msg)    ? msg    : "Hệ thống đang bảo trì.",
                };

                Debug.Log($"[GameConfigRepository] Tải cấu hình thành công. Version={config.Version}, Maintenance={config.Maintenance}");
                onSuccess?.Invoke(config);
            });
    }
}
