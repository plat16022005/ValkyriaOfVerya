using System;
using UnityEngine;

/// <summary>
/// [Effect/Stacking Mark] Hiệu ứng Dấu Ấn Nội Tại của Yuuha.
/// <para>
/// - Mỗi đòn đánh trúng mục tiêu sẽ khắc 1 tầng Dấu Ấn (tối đa 5 tầng).
/// - Khi tích đủ 5 tầng: Ngay lập tức kích nổ, gây sát thương bộc phá bằng 100% Sức tấn công (ATK) của Yuuha,
///   đồng thời xóa bỏ dấu ấn khỏi người mục tiêu để sẵn sàng bắt đầu chu kỳ tích tầng mới.
/// </para>
/// </summary>
public class YuuhaPassiveMarkEffect : BaseStatusEffect
{
    private readonly float _burstMultiplier;
    private readonly bool _isTrueDamage;
    private readonly string _burstVfxPath;
    private readonly IDamageCalculator _damageCalculator;

    /// <summary>
    /// Khởi tạo Dấu Ấn Nội Tại Yuuha.
    /// </summary>
    /// <param name="effectId">ID định danh dấu ấn</param>
    /// <param name="effectName">Tên hiển thị</param>
    /// <param name="durationTurns">Thời gian tồn tại (mặc định 3 lượt của Target)</param>
    /// <param name="maxStacks">Số tầng kích nổ (mặc định 5 tầng)</param>
    /// <param name="burstMultiplier">Hệ số sát thương nổ (1.0f = 100% ATK)</param>
    /// <param name="isTrueDamage">True: Bỏ qua giáp DEF đối phương; False: Tính giảm trừ phòng thủ theo DamageCalculator</param>
    /// <param name="burstVfxPath">Đường dẫn Prefab VFX nổ trong thư mục Resources (VD: "VFX/PF_LaserTargetImpact")</param>
    public YuuhaPassiveMarkEffect(
        string effectId = "effect_yuuha_mark",
        string effectName = "Ấn Ký Bộc Phá",
        int durationTurns = 3,
        int maxStacks = 5,
        float burstMultiplier = 1.0f,
        bool isTrueDamage = false,
        string burstVfxPath = "VFX/VFX_Yuuha_BurstExplosion",
        Sprite icon = null)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        MaxStacks = maxStacks;
        CurrentStacks = 1;
        IsDebuff = true;
        Icon = icon;

        _burstMultiplier = burstMultiplier;
        _isTrueDamage = isTrueDamage;
        _burstVfxPath = burstVfxPath;
        _damageCalculator = new DamageCalculator();
    }

    private YuuhaFlowerMarkView _flowerMarkView;

    /// <summary>
    /// Kích hoạt khi dấu ấn được gán lần đầu lên mục tiêu.
    /// </summary>
    public override void OnApply()
    {
        base.OnApply();

        // Khởi tạo đóa hoa 5 cánh lơ lửng trên đầu đối phương
        SpawnFlowerMarkView();

        // Kiểm tra trường hợp đặc biệt nếu maxStacks được cấu hình <= 1
        if (CurrentStacks >= MaxStacks)
        {
            Detonate();
        }
    }

    /// <summary>
    /// Kích hoạt mỗi khi Yuuha đánh trúng thêm 1 đòn lên cùng mục tiêu.
    /// </summary>
    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        // Làm mới lại thời gian duy trì dấu ấn
        DurationTurns = Mathf.Max(DurationTurns, newEffect.DurationTurns);

        // Tăng 1 tầng nội tại
        CurrentStacks++;

        Debug.Log($"🎯 [{Target.name}] nhận thêm 1 tầng Dấu Ấn Yuuha! Hiện tại: ({CurrentStacks}/{MaxStacks})");

        // Cập nhật số cánh hoa phát sáng trên đầu mục tiêu
        if (_flowerMarkView != null)
        {
            _flowerMarkView.SetStacks(CurrentStacks);
        }

        // Khi tích đủ 5 tầng -> KÍCH NỔ NGAY LẬP TỨC
        if (CurrentStacks >= MaxStacks)
        {
            Detonate();
        }
    }

    public override void OnRemove()
    {
        base.OnRemove();
        DestroyFlowerMarkView();
    }

    /// <summary>
    /// Kích hoạt vụ nổ bộc phá gây 100% ATK của Yuuha lên mục tiêu và gỡ bỏ dấu ấn.
    /// </summary>
    private void Detonate()
    {
        if (Target == null || Target.IsDead || Caster == null) return;

        HeroCombatController target = Target;
        HeroCombatController caster = Caster;

        // 1. Gỡ bỏ dấu ấn khỏi người mục tiêu trước để hoàn tất chu kỳ tích tầng hiện tại
        target.RemoveEffect(EffectId);
        DestroyFlowerMarkView();

        // 2. Tính toán sát thương bộc phá bằng 100% ATK của Yuuha
        DamageResult burstResult;
        if (_isTrueDamage)
        {
            float atk = (caster.RuntimeStats != null) ? caster.RuntimeStats.Atk : 0f;
            int trueDmg = Mathf.RoundToInt(atk * _burstMultiplier);
            burstResult = new DamageResult(trueDmg, trueDmg, 0, false);
        }
        else
        {
            burstResult = _damageCalculator.CalculateDamage(caster.RuntimeStats, target.RuntimeStats, _burstMultiplier);
        }

        // Đổi màu số sát thương hiển thị sang màu Cam Bộc Phá (Burst Orange)
        burstResult = burstResult.WithTextColor(new Color(1f, 0.45f, 0.1f));

        Debug.Log($"💥 [NỘI TẠI YUUHA - BỘC PHÁ] {target.name} đã tích đủ {MaxStacks} tầng! Ngay lập tức nhận {burstResult.FinalDamage} sát thương bộc phá từ {caster.name}!");

        // 3. Phát VFX nổ bộc phá tại ngực của mục tiêu (nếu có cấu hình prefab)
        SpawnBurstVfx(target);

        // 4. Gây sát thương lên mục tiêu (không sạc nộ cho mục tiêu vì là sát thương phụ trợ)
        target.ReceiveDamage(burstResult, caster, gainRage: false);
    }

    /// <summary>
    /// Khởi tạo hiệu ứng hình ảnh (VFX) nổ bộc phá tại socket ngực của mục tiêu.
    /// </summary>
    private void SpawnBurstVfx(HeroCombatController target)
    {
        if (string.IsNullOrEmpty(_burstVfxPath)) return;

        string path = _burstVfxPath.Replace("\\", "/");
        int resIdx = path.IndexOf("Resources/", StringComparison.OrdinalIgnoreCase);
        if (resIdx >= 0) path = path.Substring(resIdx + "Resources/".Length);
        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - ".prefab".Length);
        }

        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab != null)
        {
            var sockets = target.GetComponent<CharacterSockets>();
            Vector3 spawnPos = sockets != null ? sockets.ChestPosition : (target.transform.position + Vector3.up * 1.0f);
            Transform parent = sockets != null && sockets.ChestSocket != null ? sockets.ChestSocket : target.transform;

            GameObject vfxInstance = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity, parent);
            UnityEngine.Object.Destroy(vfxInstance, 2.0f);
        }
    }

    /// <summary>
    /// Khởi tạo đóa hoa 5 cánh lơ lửng trên đầu đối phương.
    /// </summary>
    private void SpawnFlowerMarkView()
    {
        if (Target == null) return;

        string path = "VFX/Yuuha_FlowerMark_Overhead";
        GameObject prefab = Resources.Load<GameObject>(path);
        GameObject markObj;

        if (prefab != null)
        {
            markObj = UnityEngine.Object.Instantiate(prefab);
            Debug.Log($"🌸 [YuuhaPassiveMarkEffect] Đã sinh FlowerMarkView từ Prefab '{path}' trên đầu {Target.name}!");
        }
        else
        {
            Debug.LogWarning($"⚠️ [YuuhaPassiveMarkEffect] Không tìm thấy Prefab tại Resources/'{path}'! Tự động tạo GameObject dự phòng.");
            markObj = new GameObject("VFX_Yuuha_FlowerMark_Overhead");
            markObj.AddComponent<YuuhaFlowerMarkView>();
        }

        _flowerMarkView = markObj.GetComponent<YuuhaFlowerMarkView>();
        if (_flowerMarkView != null)
        {
            _flowerMarkView.Bind(Target);
            _flowerMarkView.SetStacks(CurrentStacks);
        }
    }

    /// <summary>
    /// Hủy đóa hoa trên đầu mục tiêu khi hết hạn hoặc nổ sát thương.
    /// </summary>
    private void DestroyFlowerMarkView()
    {
        if (_flowerMarkView != null)
        {
            UnityEngine.Object.Destroy(_flowerMarkView.gameObject);
            _flowerMarkView = null;
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        return $"Dấu Ấn Hoa Anh Đào ({CurrentStacks}/{MaxStacks} tầng): Khi đạt {MaxStacks} tầng sẽ phát nổ gây sát thương lớn.";
    }
}
