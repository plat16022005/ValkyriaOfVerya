using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore để đọc Điều khoản (GameConfig/Terms)
/// và Chính sách bảo mật (GameConfig/Policy), đồng bộ 100% với Web Admin Dashboard.
/// </summary>
public class TermsRepository : ITermsRepository
{
    private const string COLLECTION_GAME_CONFIG = "GameConfig";
    private const string DOCUMENT_TERMS = "Terms";
    private const string DOCUMENT_POLICY = "Policy";

    public static TermsRepository Instance { get; } = new TermsRepository();

    /// <summary>
    /// Tải danh sách Điều khoản Dịch vụ từ Firestore document GameConfig/Terms.
    /// </summary>
    public void GetTermsList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure)
    {
        FetchConfigItems(DOCUMENT_TERMS, onSuccess, onFailure);
    }

    /// <summary>
    /// Tải danh sách Chính sách Bảo mật từ Firestore document GameConfig/Policy.
    /// </summary>
    public void GetPolicyList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure)
    {
        FetchConfigItems(DOCUMENT_POLICY, onSuccess, onFailure);
    }

    private void FetchConfigItems(string documentId, Action<List<GameTermItem>> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_GAME_CONFIG)
            .Document(documentId)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? $"Không thể tải {documentId} từ Firestore.";
                    Debug.LogWarning($"[TermsRepository] Lỗi đọc GameConfig/{documentId}: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (!snap.Exists)
                {
                    Debug.LogWarning($"[TermsRepository] Document GameConfig/{documentId} không tồn tại.");
                    onSuccess?.Invoke(new List<GameTermItem>());
                    return;
                }

                Dictionary<string, object> rawData = snap.ToDictionary();
                List<GameTermItem> items = new List<GameTermItem>();

                if (rawData != null)
                {
                    foreach (var kvp in rawData)
                    {
                        if (kvp.Value is Dictionary<string, object> itemDict)
                        {
                            string title = itemDict.ContainsKey("Title") ? itemDict["Title"]?.ToString() : "";
                            string content = itemDict.ContainsKey("Content") ? itemDict["Content"]?.ToString() : "";
                            items.Add(new GameTermItem(kvp.Key, title, content));
                        }
                    }

                    // Sắp xếp tự nhiên theo Id (term01, term02, policy01, policy02...)
                    items.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase));
                }

                Debug.Log($"[TermsRepository] Đã tải thành công {items.Count} mục từ GameConfig/{documentId}");
                onSuccess?.Invoke(items);
            });
    }
}
