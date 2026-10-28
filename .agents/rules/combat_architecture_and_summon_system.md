# Kiến Trúc Chiến Đấu & Hệ Thống Lưới 3x3 (Valkyria of Verya)

Tài liệu này ghi nhớ toàn bộ thiết kế kiến trúc kỹ thuật đã thống nhất cho hệ thống chiến đấu theo lượt trên Grid 3x3 đồng bộ (3 Hàng x 3 Cột) và Cơ chế Lớp Nhân Vật (Classes).

> [!NOTE]
> Toàn bộ quy chuẩn về **Animation Controller, Transitions, Animation Events theo Frame, VFX Sockets và Tàn Ảnh (Decoy)** đã được tách riêng sang file: [character_animation_and_vfx_system.md](file:///d:/ValkyriaOfVerya/.agents/rules/character_animation_and_vfx_system.md).

---

## 1. Hệ Thống Class Nhân Vật

* **DPS (Sát Thương Chủ Lực / Đấu Sĩ / Thích Khách)**: Gây sát thương đơn thể / đa mục tiêu, dồn combo.
* **Healer (Hồi Phục)**: Hồi phục HP qua `HeroSkillConfig.IsHealSkill`, `TargetScope.LowestHpAlly`, gọi `HeroCombatController.ReceiveHeal()`.
* **Buffer (Hỗ Trợ Tăng Cường)**: Tăng cường chỉ số qua `StatusEffectService` (`StatModifierEffect`, `ShieldStatusEffect`, `DamageReductionEffect`) và kéo lượt qua `BattleTurnQueue.PullHeroToNext()`.
* **Debuffer (Khống Chế & Bất Lợi)**: Gây hiệu ứng bất lợi (`DotStatusEffect`, `StunStatusEffect`, giảm chỉ số) và đẩy lùi lượt qua `BattleTurnQueue.DelayHeroToEnd()`.

---

## 2. Hệ Thống Lưới Thống Nhất 3x3 Chuẩn

### A. Đồng Bộ 1:1 Giữa Xếp Đội Hình & Sân Đấu
* Cả **Giao diện xếp đội hình (`FormationGrid`)** và **Lưới chiến đấu (`BattleGrid`)** đều là **3 Hàng x 3 Cột (9 ô)**:
  * `Row 0`: Tiền Tuyến (Frontline)
  * `Row 1`: Trung Tuyến (Midline)
  * `Row 2`: Hậu Phương (Backline)
  * `Col 0, 1, 2`: Cột Trái, Cột Giữa, Cột Phải.
* Khi bấm "Vào Trận Chiến", tọa độ Tướng chuyển đổi trực tiếp 1:1:
  $$\text{BattleRow} = \text{FormationRow}$$
  $$\text{BattleColumn} = \text{FormationColumn}$$

### B. Logic Chọn Mục Tiêu (`GridTargetSelector` & `TargetScopeService`)
* AI kẻ địch duyệt tuần tự từ hàng gần ra xa: `Row 0` $\rightarrow$ `Row 1` $\rightarrow$ `Row 2`.
* Ưu tiên số 1: Kẻ địch đối diện cùng Cột (Col) ở hàng đang xét.
* Ưu tiên số 2: Kẻ địch có Cột gần nhất ở hàng đang xét.
* Chiêu đánh xuyên cột (`TargetScope.EnemyColumn`): Gây sát thương lên toàn bộ mục tiêu cùng Cột từ Row 0 xuyên đến Row 2.
* Chiêu nổ lan chữ thập (`TargetScope.CrossEnemies`): Lan sang các ô liền kề (Trên, Dưới, Trái, Phải).

### C. Hàng Đợi Lượt (`BattleTurnQueue`)
* Sắp xếp lượt đánh mỗi hiệp theo chỉ số Tốc độ (Speed) giảm dần.
* Hỗ trợ đầy đủ Kéo lượt (`PullHeroToNext`), Đẩy lùi lượt (`DelayHeroToEnd`), và Tuyệt kỹ chen ngang (`EnqueueUltimate`).

---

## 3. Quy Chuẩn Triển Khai Nội Tại (Passive Skill Architecture) - Event-Driven

> [!IMPORTANT]
> **Quy tắc bất biến:** Tuyệt đối KHÔNG gọi `ApplyPassiveSkill()` thủ công rải rác trong các phương thức đòn đánh (`ExecuteNormalAttack`, `ExecuteActiveSkill`, `ExecuteUltimateSkill`). Mọi logic Nội Tại phải được thiết kế theo mô hình **Event-Driven (Hướng Sự Kiện)**.

### A. Ưu Tiên Lắng Nghe Sự Kiện Có Sẵn Của `HeroCombatController`
Khi khởi tạo Hero Skill Service trong `Initialize(owner, config, skillPointService)`, Service phải đăng ký lắng nghe trực tiếp các C# Event từ `Owner`:

1. **`OnHpChanged(currentHp, maxHp)`**: Nội tại kích hoạt theo ngưỡng máu (HP Threshold, HP < 50%, HP tụt dốc, khiên máu...).
2. **`OnTakeHit(damageResult, attacker)`**: Nội tại phản đòn (Counter-attack), Giáp gai (Thorns), tích tầng phòng thủ khi bị đánh.
3. **`OnHealed(healAmount, healer)` / `OnHealedDetailed`**: Nội tại kích hoạt khi nhận trị liệu, tăng lượng hồi phục.
4. **`OnSkillExecuted(skillResult)`**: Nội tại kích hoạt sau khi ra chiêu (Combo liên hoàn, cộng dồn công sau mỗi lượt tung chiêu).
5. **`OnHitLanded(hitIndex, target, damageResult)`**: Nội tại hiệu ứng đòn đánh (On-Hit), hiệu ứng bạo kích (On-Crit), tích điểm vết thương.
6. **`OnUltimateUnleashed(target)` / `OnUltimateReady`**: Nội tại kích hoạt khi xả nộ, tăng sát thương nộ.
7. **`OnShieldChanged(currentShield)`**: Nội tại nổ giáp khi khiên vỡ, tăng công khi có khiên chắn.
8. **`OnDied(hero)`**: Nội tại hồi sinh (Revive), tử vì đạo gây sát thương khi chết, miễn nhiễm sát thương kết liễu (Undying).
9. **`OnCombatStarted(allAllies, allEnemies)`**: Nội tại khởi đầu trận đấu (Khởi tạo khiên, tăng tốc khởi đầu, hào quang Aura, sạc nộ đầu trận).

### B. Quy Trình Khi Gặp Nội Tại Chưa Có Event Tương Ứng
Nếu người dùng yêu cầu một cơ chế Nội Tại mới mà `HeroCombatController` chưa có Event phù hợp:
1. **Bước 1**: Khai báo C# Event mới trong `HeroCombatController` với đầy đủ tham số ngữ cảnh cần thiết (VD: `OnTurnStarted`, `OnKillTarget`, `OnCriticalStrike`...).
2. **Bước 2**: Đặt lệnh phát sự kiện (`OnEventName?.Invoke(...)`) chuẩn xác tại đúng mắt xích xử lý tương ứng trong Controller.
3. **Bước 3**: Cho Hero Skill Service đăng ký lắng nghe sự kiện đó tại `Initialize()`.

