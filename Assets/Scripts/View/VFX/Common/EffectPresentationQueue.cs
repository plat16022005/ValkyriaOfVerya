using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phân loại hiệu ứng để xếp ô thời gian riêng. Các View cùng Kind trên cùng 1 Tướng
/// trong cùng 1 frame sẽ chia sẻ một ô (VD: Text hồi máu + VFX hồi máu xuất hiện đồng thời).
/// Thêm hiệu ứng mới: thêm giá trị vào enum này.
/// </summary>
public enum EffectKind
{
    Damage = 0,
    Heal = 1,
    Shield = 2,
    Buff = 3,
    Debuff = 4,
    Other = 5
}

/// <summary>
/// [View / VFX] Xếp lịch trình hiển thị hiệu ứng đầu lượt (HoT hồi máu, DoT trừ máu...) lần lượt theo thời gian
/// để người chơi nhìn rõ từng hiệu ứng, không bị chồng lên nhau.
/// <para>
/// Chỉ hoạt động khi <see cref="IsStaggering"/> = true (do CombatBattleController bật trong pha đầu lượt).
/// </para>
/// <para>
/// Cách dùng cho View/hiệu ứng mới (chỉ 1 dòng):
/// <c>EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Buff, gapSeconds, () => PlayMyVfx());</c>
/// </para>
/// </summary>
public static class EffectPresentationQueue
{
    public static bool IsStaggering { get; set; }

    private static float nextFreeTime;
    private static readonly Dictionary<(UnityEngine.Object hero, int kind), (int frame, float delay)> slots
        = new Dictionary<(UnityEngine.Object, int), (int, float)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        IsStaggering = false;
        nextFreeTime = 0f;
        slots.Clear();
    }

    /// <summary>Số giây còn lại cho tới khi toàn bộ hiệu ứng đã xếp lịch hiển thị xong.</summary>
    public static float RemainingSeconds => Mathf.Max(0f, nextFreeTime - Time.time);

    /// <summary>
    /// Chạy <paramref name="play"/> ngay lập tức nếu không ở chế độ xếp hàng,
    /// ngược lại trì hoãn đến ô thời gian tiếp theo của (Tướng, Kind).
    /// </summary>
    public static void RunStaggered(MonoBehaviour owner, UnityEngine.Object hero, EffectKind kind, float gapSeconds, Action play)
    {
        float delay = Reserve(hero, (int)kind, gapSeconds);
        if (delay > 0f && owner != null && owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(DelayedRoutine(delay, play));
            return;
        }

        play?.Invoke();
    }

    private static IEnumerator DelayedRoutine(float delay, Action play)
    {
        yield return new WaitForSeconds(delay);
        play?.Invoke();
    }

    /// <summary>
    /// Đặt chỗ một ô thời gian cho hiệu ứng của Tướng. Trả về số giây cần trì hoãn (0 nếu không xếp hàng).
    /// </summary>
    public static float Reserve(UnityEngine.Object hero, int kind, float gapSeconds)
    {
        if (!IsStaggering || gapSeconds <= 0f || hero == null) return 0f;

        var key = (hero, kind);
        if (slots.TryGetValue(key, out var existing) && existing.frame == Time.frameCount)
        {
            return existing.delay;
        }

        float now = Time.time;
        float start = Mathf.Max(now, nextFreeTime);
        nextFreeTime = start + gapSeconds;

        float delay = start - now;
        slots[key] = (Time.frameCount, delay);
        return delay;
    }
}
