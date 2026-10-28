using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX] Tự động phát VFX khi Hero nhận Status Effect có gán đường dẫn VfxPath trong code.
/// <para>
/// Hỗ trợ 2 cơ chế phát VFX:
/// 1. One-Shot VFX: Tự hủy sau một khoảng thời gian (mặc định 2 giây hoặc theo VfxLifetime).
/// 2. Persistent VFX: Tồn tại liên tục trên nhân vật, chỉ bị hủy khi Effect hết hạn hoặc bị gỡ bỏ khỏi Hero.
/// </para>
/// </summary>
[RequireComponent(typeof(HeroCombatController))]
public class HeroStatusEffectReactionView : MonoBehaviour
{
    private HeroCombatController combatController;
    private CharacterSockets sockets;

    // Lưu trữ các GameObject VFX đang bám dính vĩnh viễn theo EffectId
    private readonly Dictionary<string, GameObject> activePersistentVfx = new Dictionary<string, GameObject>();

    private void Awake()
    {
        combatController = GetComponent<HeroCombatController>();
        sockets = GetComponent<CharacterSockets>();
    }

    private void OnEnable()
    {
        if (combatController != null)
        {
            combatController.OnEffectApplied += HandleEffectApplied;
            combatController.OnEffectRemoved += HandleEffectRemoved;
        }
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            combatController.OnEffectApplied -= HandleEffectApplied;
            combatController.OnEffectRemoved -= HandleEffectRemoved;
        }

        ClearAllPersistentVfx();
    }

    private void OnDestroy()
    {
        ClearAllPersistentVfx();
    }

    private void HandleEffectApplied(BaseStatusEffect effect, HeroCombatController caster)
    {
        if (effect == null || string.IsNullOrEmpty(effect.VfxPath)) return;

        // Chuẩn hóa đường dẫn nếu người dùng copy từ Unity Assets/Resources/... hoặc có đuôi .prefab
        string path = effect.VfxPath.Replace("\\", "/");
        int resIdx = path.IndexOf("Resources/", StringComparison.OrdinalIgnoreCase);
        if (resIdx >= 0) path = path.Substring(resIdx + "Resources/".Length);
        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) path = path.Substring(0, path.Length - ".prefab".Length);

        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning($"⚠️ [HeroStatusEffectReactionView] Không tìm thấy Prefab tại Resources: '{path}' trên {gameObject.name}!");
            return;
        }

        Vector3 spawnPos = transform.position;
        Transform parent = transform;

        switch (effect.VfxSocket)
        {
            case EffectVfxSocket.Root:
                spawnPos = sockets != null ? sockets.RootPosition : transform.position;
                parent = transform;
                break;

            case EffectVfxSocket.Chest:
                spawnPos = sockets != null ? sockets.ChestPosition : (transform.position + Vector3.up * 1.0f);
                parent = sockets != null && sockets.ChestSocket != null ? sockets.ChestSocket : transform;
                break;

            case EffectVfxSocket.Weapon:
                spawnPos = sockets != null ? sockets.WeaponPosition : transform.position;
                parent = sockets != null && sockets.WeaponSocket != null ? sockets.WeaponSocket : transform;
                break;

            case EffectVfxSocket.LeftWeapon:
                spawnPos = sockets != null ? sockets.LeftWeaponPosition : transform.position;
                parent = sockets != null && sockets.LeftWeaponSocket != null ? sockets.LeftWeaponSocket : transform;
                break;

            case EffectVfxSocket.Head:
                spawnPos = sockets != null ? sockets.HeadPosition : (transform.position + Vector3.up * 1.8f);
                parent = sockets != null && sockets.HeadSocket != null ? sockets.HeadSocket : transform;
                break;
        }

        Quaternion spawnRot = (parent != null ? parent.rotation : Quaternion.identity) * prefab.transform.rotation;
        GameObject instance = Instantiate(prefab, spawnPos, spawnRot, parent);

        // ── PHÂN LOẠI 2 CƠ CHẾ VFX ──────────────────────────────────────────
        bool isPersistent = effect.IsPersistentVfx || effect.VfxLifetime <= 0f;

        if (isPersistent)
        {
            // LOẠI 2: VFX GẮN VĨNH VIỄN (PERSISTENT) - Chỉ hủy khi Effect kết thúc
            string effectKey = !string.IsNullOrEmpty(effect.EffectId) ? effect.EffectId : (effect.EffectName ?? path);

            // Nếu đã tồn tại VFX cũ của Effect này (trường hợp refresh/cộng dồn), hủy cái cũ trước
            if (activePersistentVfx.TryGetValue(effectKey, out GameObject oldInstance) && oldInstance != null)
            {
                Destroy(oldInstance);
            }

            activePersistentVfx[effectKey] = instance;
            Debug.Log($"✨ [VFX Persistent] Gắn '{path}' bám theo effect [{effect.EffectName ?? effectKey}] trên {gameObject.name} (chờ Effect kết thúc mới hủy).");
        }
        else
        {
            // LOẠI 1: VFX TỰ HỦY (ONE-SHOT) - Hủy sau VfxLifetime (mặc định 2 giây)
            float lifetime = effect.VfxLifetime > 0f ? effect.VfxLifetime : 2.0f;
            Destroy(instance, lifetime);
            Debug.Log($"✨ [VFX One-Shot] Phát '{path}' (tự hủy sau {lifetime:F1}s) cho effect [{effect.EffectName ?? effect.EffectId}] trên {gameObject.name}");
        }
    }

    /// <summary>
    /// Lắng nghe khi một Effect bị gỡ bỏ hoặc hết hạn khỏi Hero để tự động hủy Persistent VFX tương ứng.
    /// </summary>
    private void HandleEffectRemoved(BaseStatusEffect effect)
    {
        if (effect == null) return;

        string effectKey = !string.IsNullOrEmpty(effect.EffectId) ? effect.EffectId : effect.EffectName;
        if (!string.IsNullOrEmpty(effectKey) && activePersistentVfx.TryGetValue(effectKey, out GameObject instance))
        {
            if (instance != null)
            {
                Destroy(instance);
            }
            activePersistentVfx.Remove(effectKey);
            Debug.Log($"🧹 [VFX Persistent] Đã hủy VFX của effect [{effectKey}] trên {gameObject.name} vì effect đã bị gỡ bỏ.");
        }
    }

    /// <summary>
    /// Dọn dẹp sạch toàn bộ Persistent VFX khi Hero bị hủy hoặc Disable.
    /// </summary>
    private void ClearAllPersistentVfx()
    {
        foreach (var kvp in activePersistentVfx)
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value);
            }
        }
        activePersistentVfx.Clear();
    }
}
