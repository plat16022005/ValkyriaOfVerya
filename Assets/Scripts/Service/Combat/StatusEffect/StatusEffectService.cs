using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Quản lý và điều phối toàn bộ Hiệu Ứng Trạng Thái (Status Effects) cho một Tướng trong trận đấu.
/// </summary>
public class StatusEffectService : IStatusEffectService
{
    private readonly HeroCombatController _owner;
    private readonly List<BaseStatusEffect> _activeEffects = new List<BaseStatusEffect>();

    public IReadOnlyList<BaseStatusEffect> ActiveEffects => _activeEffects;

    public event Action<BaseStatusEffect> OnEffectAdded;
    public event Action<BaseStatusEffect> OnEffectRemoved;
#pragma warning disable 0067
    public event Action<BaseStatusEffect, float> OnEffectTick;
#pragma warning restore 0067

    public StatusEffectService(HeroCombatController owner)
    {
        _owner = owner;
    }

    /// <summary>
    /// Gán một hiệu ứng mới lên Tướng.
    /// </summary>
    public void ApplyEffect(BaseStatusEffect newEffect, HeroCombatController caster)
    {
        if (_owner == null || _owner.IsDead || newEffect == null) return;

        newEffect.Bind(_owner, caster);

        var existing = _activeEffects.Find(e => e.EffectId == newEffect.EffectId);
        if (existing != null)
        {
            existing.OnRefresh(newEffect);
        }
        else
        {
            _activeEffects.Add(newEffect);
            newEffect.OnApply();
            OnEffectAdded?.Invoke(newEffect);
        }
    }

    public bool HasEffect(string effectId)
    {
        return _activeEffects.Exists(e => e.EffectId == effectId && !e.IsExpired);
    }

    public BaseStatusEffect GetEffect(string effectId)
    {
        return _activeEffects.Find(e => e.EffectId == effectId && !e.IsExpired);
    }

    /// <summary>
    /// Kiểm tra xem Tướng có được hành động không (nếu có bất kỳ hiệu ứng nào cấm thì trả về false).
    /// </summary>
    public bool CanAct()
    {
        for (int i = 0; i < _activeEffects.Count; i++)
        {
            if (!_activeEffects[i].CanAct())
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Kích hoạt toàn bộ hiệu ứng ở ĐẦU LƯỢT (DoT trừ máu, HoT hồi phục).
    /// </summary>
    public void TriggerTurnStart()
    {
        if (_owner == null || _owner.IsDead) return;

        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            if (i >= _activeEffects.Count) continue;
            var effect = _activeEffects[i];
            effect.OnTurnStart();

            if (_owner.IsDead) break;
        }

        CleanupExpired();
    }

    /// <summary>
    /// Kích hoạt toàn bộ hiệu ứng ở CUỐI LƯỢT (Giảm 1 lượt và dọn dẹp effect hết hạn).
    /// </summary>
    public void TriggerTurnEnd()
    {
        if (_owner == null || _owner.IsDead) return;

        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            if (i >= _activeEffects.Count) continue;
            var effect = _activeEffects[i];
            effect.OnTurnEnd();
        }

        CleanupExpired();
    }

    /// <summary>
    /// Sửa đổi sát thương nhận vào thông qua các hiệu ứng phòng thủ:
    /// 1. Các hiệu ứng Giảm Sát Thương (DamageReductionEffect) triệt tiêu theo % / điểm cố định trước.
    /// 2. Các hiệu ứng Khiên Chắn (ShieldStatusEffect) hấp thụ sát thương theo thứ tự ưu tiên: Khiên sắp hết hạn trước (Earliest Expiry First) sẽ nhận đòn trước.
    /// </summary>
    public void ModifyIncomingDamage(ref DamageResult damage, HeroCombatController attacker)
    {
        if (_owner == null || _owner.IsDead || damage.FinalDamage <= 0) return;

        // 1. Cho các hiệu ứng giảm sát thương thông thường can thiệp trước (VD: Kim Cương Bất Hoại -20% dame)
        for (int i = 0; i < _activeEffects.Count; i++)
        {
            if (!(_activeEffects[i] is ShieldStatusEffect))
            {
                _activeEffects[i].OnTakeDamage(ref damage, attacker);
            }
        }

        if (damage.FinalDamage <= 0)
        {
            CleanupExpired();
            return;
        }

        // 2. Thu thập và sắp xếp các khiên chắn theo thứ tự ưu tiên:
        // Khiên có DurationTurns nhỏ hơn (sắp hết hạn trước) sẽ hấp thụ sát thương trước (FIFO)
        List<ShieldStatusEffect> activeShields = new List<ShieldStatusEffect>();
        for (int i = 0; i < _activeEffects.Count; i++)
        {
            if (_activeEffects[i] is ShieldStatusEffect shield && shield.RemainingShield > 0f && !shield.IsExpired)
            {
                activeShields.Add(shield);
            }
        }

        if (activeShields.Count > 0)
        {
            activeShields.Sort((a, b) => a.DurationTurns.CompareTo(b.DurationTurns));

            int totalAbsorbed = 0;
            foreach (var shield in activeShields)
            {
                if (damage.FinalDamage <= 0) break;

                int absorbed = shield.AbsorbDamage(damage.FinalDamage);
                if (absorbed > 0)
                {
                    damage.FinalDamage -= absorbed;
                    damage.MitigatedDamage += absorbed;
                    damage.ShieldAbsorbedDamage += absorbed;
                    totalAbsorbed += absorbed;
                }
            }

            // Đồng bộ lại tổng giáp ảo trên Model từ tổng các khiên còn lại
            if (totalAbsorbed > 0 && _owner.RuntimeStats != null)
            {
                float totalRemainingShield = 0f;
                for (int i = 0; i < _activeEffects.Count; i++)
                {
                    if (_activeEffects[i] is ShieldStatusEffect s && !s.IsExpired)
                    {
                        totalRemainingShield += s.RemainingShield;
                    }
                }

                _owner.RuntimeStats.SetShield(totalRemainingShield);
                _owner.NotifyShieldChanged();

                // Hiển thị Floating Text số giáp ảo hấp thụ
                if (DamageTextManager.Instance != null)
                {
                    DamageTextManager.Instance.ShowShieldAbsorption(_owner.transform.position + Vector3.up * 1.5f, totalAbsorbed);
                }
            }
        }

        CleanupExpired();
    }

    /// <summary>
    /// Xóa một hiệu ứng theo ID.
    /// </summary>
    public bool RemoveEffect(string effectId)
    {
        int index = _activeEffects.FindIndex(e => e.EffectId == effectId);
        if (index >= 0)
        {
            var effect = _activeEffects[index];
            effect.OnRemove();
            _activeEffects.RemoveAt(index);
            OnEffectRemoved?.Invoke(effect);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Thanh tẩy toàn bộ các hiệu ứng bất lợi (Debuff).
    /// </summary>
    public void CleanseDebuffs()
    {
        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            var effect = _activeEffects[i];
            if (effect.IsDebuff)
            {
                effect.OnRemove();
                _activeEffects.RemoveAt(i);
                OnEffectRemoved?.Invoke(effect);
            }
        }
    }

    /// <summary>
    /// Xóa sạch toàn bộ hiệu ứng khi nhân vật tử trận hoặc kết thúc trận.
    /// </summary>
    public void ClearAllEffects()
    {
        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            var effect = _activeEffects[i];
            effect.OnRemove();
            _activeEffects.RemoveAt(i);
            OnEffectRemoved?.Invoke(effect);
        }
    }

    /// <summary>
    /// Dọn dẹp các hiệu ứng đã hết hạn (DurationTurns <= 0).
    /// </summary>
    private void CleanupExpired()
    {
        for (int i = _activeEffects.Count - 1; i >= 0; i--)
        {
            if (_activeEffects[i].IsExpired)
            {
                var expiredEffect = _activeEffects[i];
                expiredEffect.OnRemove();
                _activeEffects.RemoveAt(i);
                OnEffectRemoved?.Invoke(expiredEffect);
            }
        }
    }
}
