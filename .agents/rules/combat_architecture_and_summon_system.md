# Kiến Trúc Chiến Đấu, Hệ Thống Lưới & Triệu Hồi (Valkyria of Verya)

Tài liệu này ghi nhớ toàn bộ thiết kế kiến trúc kỹ thuật đã thống nhất cho hệ thống chiến đấu theo lượt trên Grid 3x3 / 5x3, Cơ chế Lớp Nhân Vật (Classes) và Class Triệu Hồi (Summoner).

> [!NOTE]
> Toàn bộ quy chuẩn về **Animation Controller, Transitions, Animation Events theo Frame, VFX Sockets và Tàn Ảnh (Decoy)** đã được tách riêng sang file: [character_animation_and_vfx_system.md](file:///d:/ValkyriaOfVerya/.agents/rules/character_animation_and_vfx_system.md).

---

## 1. Hệ Thống 4 Class Nhân Vật

* **Healer**: Hồi phục HP qua `HeroSkillConfig.IsHealSkill`, `TargetScope.LowestHpAlly`, gọi `HeroCombatController.ReceiveHeal()`.
* **Buff**: Tăng cường chỉ số qua `StatusEffectService` (`StatModifierEffect`, `ShieldStatusEffect`, `DamageReductionEffect`) và kéo lượt qua `BattleTurnQueue.PullHeroToNext()`.
* **Debuff**: Gây hiệu ứng bất lợi (`DotStatusEffect`, `StunStatusEffect`, giảm chỉ số) và đẩy lùi lượt qua `BattleTurnQueue.DelayHeroToEnd()`.
* **Triệu Hồi (Summoner)**: Đưa quái thú đồng hành lấp vào các ô trống phía trước trên chiến trường.

---

## 3. Hệ Thống Lưới Thống Nhất 5x3 & Chuyển Đổi Đội Hình

### A. Giao diện Xếp Đội Hình Trước Trận (`FormationGrid`)
* Giữ nguyên **3x3 (9 ô)** cho người chơi kéo thả tối đa 5 Tướng:
  * `Row 0`: Tiền Tuyến (Frontline)
  * `Row 1`: Trung Tuyến (Midline)
  * `Row 2`: Hậu Phương (Backline)

### B. Lưới Chiến Đấu Trong Trận (`BattleGrid` - 5 Hàng x 3 Cột)
* Khi bấm "Vào Trận Chiến", tọa độ Tướng tự động cộng offset `+ 2`:
  $$\text{BattleRow} = \text{FormationRow} + 2$$
  * `Row 0` & `Row 1`: **Summon Zone (3x2)** dành riêng cho Quái Triệu Hồi (ban đầu để trống).
  * `Row 2`: Tướng Tiền Tuyến (tương ứng Row 0 của Formation).
  * `Row 3`: Tướng Trung Tuyến (tương ứng Row 1 của Formation).
  * `Row 4`: Tướng Hậu Phương (tương ứng Row 2 của Formation).

### C. Logic Chọn Mục Tiêu (`GridTargetSelector` & `TargetScopeService`)
* **Không cần viết lại thuật toán**:
  * AI kẻ địch duyệt tuần tự từ `Row 0` $\rightarrow$ `Row 4`.
  * Khi có Quái ở Row 0/1, kẻ địch **tự động ưu tiên đánh Quái Triệu Hồi trước** làm lá chắn cho Tướng.
  * Chiêu đánh xuyên cột dọc (`TargetScope.EnemyColumn`): So sánh theo `GridColumn`. Do Quái ở Row 0/1 và Tướng ở Row 2/3/4 cùng cột, tia đạn/sấm sét **tự động xuyên qua Quái và gây sát thương luôn lên Tướng đứng sau cùng cột**.
  * Chiêu nổ lan chữ thập (`TargetScope.CrossEnemies`): Tướng đứng sát sau lưng Quái (Row 2 so với Row 1) tự động dính nổ lan.

### D. Hàng Đợi Lượt (`BattleTurnQueue`)
* Hỗ trợ hàm `AddSummonedHero(minion, actImmediately)` để đưa quái vào thứ tự đánh theo Speed hoặc cho đánh ngay lập tức.
* Khi quái tử trận: `RemoveHeroFromQueue(minion)` và giải phóng ô trống trên `BattleGrid`.

