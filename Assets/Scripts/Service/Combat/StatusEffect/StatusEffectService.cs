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
    /// Sửa đổi sát thương nhận vào thông qua các hiệu ứng phòng thủ (Khiên chắn).
    /// </summary>
    public void ModifyIncomingDamage(ref DamageResult damage, HeroCombatController attacker)
    {
        if (_owner == null || _owner.IsDead) return;

        for (int i = 0; i < _activeEffects.Count; i++)
        {
            _activeEffects[i].OnTakeDamage(ref damage, attacker);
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
