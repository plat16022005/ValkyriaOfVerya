using System;
using UnityEngine;
using Firebase;
using Firebase.Extensions;

/// <summary>
/// [Service] Quản lý khởi tạo Firebase Core App và kiểm tra Dependencies.
/// </summary>
public class FirebaseInitService : MonoBehaviour, IFirebaseInitService
{
    private static FirebaseInitService instance;
    public static FirebaseInitService Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<FirebaseInitService>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[FirebaseInitService]");
                    instance = go.AddComponent<FirebaseInitService>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public bool IsInitialized { get; private set; } = false;
    public DependencyStatus DependencyStatus { get; private set; } = DependencyStatus.UnavailableOther;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    /// <summary>
    /// Kiểm tra và sửa lỗi Firebase dependencies bất đồng bộ.
    /// </summary>
    public void CheckAndFixDependencies(Action onSuccess, Action<string> onFailure)
    {
        if (IsInitialized)
        {
            onSuccess?.Invoke();
            return;
        }

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            DependencyStatus = task.Result;
            if (DependencyStatus == DependencyStatus.Available)
            {
                IsInitialized = true;
                Debug.Log("[FirebaseInitService] Firebase Dependencies Available & Initialized.");
                onSuccess?.Invoke();
            }
            else
            {
                IsInitialized = false;
                string error = $"Firebase dependency error: {DependencyStatus}";
                Debug.LogError($"[FirebaseInitService] {error}");
                onFailure?.Invoke(error);
            }
        });
    }
}
