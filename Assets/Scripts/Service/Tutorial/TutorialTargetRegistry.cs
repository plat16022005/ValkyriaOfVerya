using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Registry] Lưu bản đồ <c>TargetKey -> RectTransform</c> đang hoạt động trên màn hình để <see cref="TutorialController"/> spotlight chính xác.
/// </summary>
public static class TutorialTargetRegistry
{
    private static readonly Dictionary<string, RectTransform> Targets =
        new Dictionary<string, RectTransform>(StringComparer.OrdinalIgnoreCase);

    public static event Action<string> OnTargetClicked;

    public static void Register(string key, RectTransform rt)
    {
        if (string.IsNullOrWhiteSpace(key) || rt == null) return;
        Targets[key.Trim()] = rt;
    }

    public static void Unregister(string key, RectTransform rt)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        string clean = key.Trim();
        if (Targets.TryGetValue(clean, out var existing) && (existing == null || existing == rt))
        {
            Targets.Remove(clean);
        }
    }

    public static bool TryGet(string key, out RectTransform rt)
    {
        rt = null;
        if (string.IsNullOrWhiteSpace(key)) return false;

        string clean = key.Trim();
        if (Targets.TryGetValue(clean, out var found) &&
            found != null &&
            found.gameObject != null &&
            found.gameObject.activeInHierarchy)
        {
            rt = found;
            return true;
        }
        return false;
    }

    public static void NotifyTargetClicked(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        OnTargetClicked?.Invoke(key.Trim());
    }

    /// <summary>
    /// Đảm bảo Component mục tiêu có gắn <see cref="TutorialTarget"/> với đúng <paramref name="key"/>.
    /// </summary>
    public static void EnsureTarget(Component targetComponent, string key)
    {
        if (targetComponent == null || string.IsNullOrWhiteSpace(key)) return;
        var comp = targetComponent.GetComponent<TutorialTarget>();
        if (comp == null)
        {
            comp = targetComponent.gameObject.AddComponent<TutorialTarget>();
        }
        comp.Configure(key);
    }
}
