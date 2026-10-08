# Quy Chuẩn Hệ Thống Animation & VFX Nhân Vật (Valkyria of Verya)

Tài liệu này là quy chuẩn kỹ thuật độc lập quản lý toàn bộ hệ thống Hoạt Ảnh (Animation), Chuyển Trạng Thái (Animator Transitions), Điểm Neo Xương (Sockets), Hiệu Ứng Kỹ Năng Theo Frame (Frame-based VFX) và Kỹ Thuật Phân Thân/Tàn Ảnh (Shadow Decoy).

---

## 1. Thiết Lập Animator Controller (`DefaultCharacter.controller`)

* **7 Animation Clips Cơ Bản**:
  * `Idle`: Trạng thái đứng chờ lượt trên ô Lưới.
  * `Move`: Di chuyển vào vị trí / lướt về lại ô.
  * `NormalAttack`: Đánh thường (+1 SP, +25 Nộ).
  * `ActiveSkill`: Chiến kỹ đặc biệt (-SP, +Nộ).
  * `UltimateSkill`: Tuyệt kỹ Nộ khi Nộ >= 100 (-100 Nộ).
  * `TakeHit`: Phản ứng khi nhận sát thương.
  * `Die`: Tử trận khi HP <= 0.

* **6 Parameters Chuẩn**:
  * `IsMoving` (Bool)
  * `Attack` (Trigger)
  * `ActiveSkill` (Trigger)
  * `UltimateSkill` (Trigger)
  * `TakeHit` (Trigger)
  * `IsDead` (Bool)

* **Quy Tắc Transition Bắt Buộc**:
  * `Any State -> TakeHit`: `Has Exit Time = false`, `Can Transition to Self = TRUE`.
    * *Lý do*: Hỗ trợ đòn đánh liên hoàn (Multi-Hit combo như Hitomi 3-hit) kích hoạt phản hồi giật nảy người theo từng thức đánh riêng biệt.
  * `Any State -> Die`: `Has Exit Time = false`, `Can Transition to Self = false`, không có đường chuyển ngược lại.
  * `Attacks -> Idle`: `Has Exit Time = true` (Exit Time: 1.0, Duration: 0.15s - 0.2s).

* **Kế Thừa Cho Từng Nhân Vật**:
  * Mọi tướng (Hitomi, Ayu, Mika, Yuki...) đều dùng chung State Machine của `DefaultCharacter.controller`.
  * Tùy biến clip riêng thông qua `AnimatorOverrideController` (VD: `HitomiAnim.overrideController`), không được tạo thêm Controller mới gây phân mảnh dự án.

---

## 2. Quy Chuẩn Animation Events Trên Timeline

Mọi Animation Clip tấn công đều phải đặt Event tại đúng frame hành động bằng bộ tên hàm chuẩn hóa:

| Tên Hàm Event | Tham Số | Thời Điểm Đặt Trên Timeline | Chức Năng |
| :--- | :--- | :--- | :--- |
| `OnAnimCharge` | `int hitIndex` | Frame bắt đầu tích tụ lực | Kích hoạt hiệu ứng tụ khí, tụ điện trên vũ khí/trượng. |
| `OnAnimLeaveShadow` | *Không* | Frame bắt đầu lao/lướt đi | Đóng băng tư thế hiện tại, tạo bóng xanh đậm đứng yên tại ô cũ. |
| `OnAnimHit` | `int hitIndex` (0, 1, 2...) | Frame chém trúng / chạm mục tiêu | Đọc `SkillHitEntry[hitIndex]`, sinh VFX va chạm, phát SFX, trừ HP, kích hoạt `TakeHit` trên đối thủ. |
| `OnAnimDismissShadow` | *Không* | Frame lướt về trùng ô cũ | Thu hồi và làm tan biến cái bóng ở ô cũ kèm hiệu ứng tụ khí. |
| `OnAnimComplete` | *Không* | Frame cuối cùng của clip | Báo cho Turn Manager kết thúc lượt diễn hoạt để chuyển lượt. |

---

## 3. Hệ Thống Điểm Neo Xương (`CharacterSockets`)

Mỗi Prefab nhân vật 3D phải gắn component `CharacterSockets` để định vị vị trí sinh VFX chính xác trên cơ thể:
* `WeaponSocket`: Đặt tại lưỡi kiếm, đầu nòng súng hoặc đầu gậy phép (dùng cho tích năng lượng, vệt kiếm quang).
* `ChestSocket`: Đặt tại xương ngực (`Spine` / `Chest`) của nhân vật (dùng cho VFX trúng đòn, đạn găm, tia chém).
* `RootSocket`: Đặt tại gốc chân của nhân vật (dùng cho vòng ma pháp, nứt đất, nổ phạm vi, hào quang Aura).

---

## 4. Quy Chuẩn Kỹ Thuật Các Hiệu Ứng Kỹ Năng Đặc Biệt

### A. Hiệu Ứng Sét Đánh Từ Trên Trời (`TargetSkyToGround`)
* **Tọa độ sinh**: Bắn từ độ cao `Y + 8` đến `Y + 10` cắm thẳng xuống đất tại vị trí `Target.ChestSocket` hoặc `Target.transform.position`.
* **Phản hồi**: Luôn đồng bộ 3 yếu tố tại đúng frame sét chạm đất:
  1. Particle sét giáng + nổ đất.
  2. Rung màn hình (`CameraShake`).
  3. Kích hoạt `TakeHit` trên mục tiêu bị sét đánh.

### B. Kỹ Năng Tàn Ảnh Phân Thân Giữ Chỗ Cũ (Stationary Shadow Decoy)
* **Khái niệm**: Thân thật lao lên tấn công đối thủ, để lại cái bóng màu xanh đậm đứng sừng sững tại ô xuất phát trên Lưới.
* **Kỹ thuật**: Sử dụng `SkinnedMeshRenderer.BakeMesh()` tại frame `OnAnimLeaveShadow()` để chụp lại tư thế tĩnh của nhân vật.
* **Tọa độ**: Cố định hoàn toàn tại vị trí ô ban đầu trên Lưới, không di chuyển theo nhân vật thật.
* **Vật liệu (Material)**: Gán `Mat_DarkBlueShadow` (tông màu xanh dương sẫm `#0033CC` kết hợp viền sáng Emission/Rim Light).
* **Vòng đời & Giải phóng bộ nhớ**:
  * Duy trì đứng tại ô cũ cho đến khi nhận event `OnAnimDismissShadow()`.
  * Phải gọi `Destroy(meshSnapshot)` và `Destroy(materialInstance)` khi thu hồi để tránh rò rỉ RAM (Memory Leak).

### C. Hiệu Ứng Chuỗi Bóng Mờ Khi Lướt (Ghost Trail / Phantom Dash)
* Dành cho các pha lướt chém tốc độ cao.
* Chạy Coroutine định kỳ `0.04s - 0.05s` gọi `BakeMesh()` một lần, làm mờ Alpha dần về 0 trong `0.25s - 0.4s` rồi tự hủy.

---

## 5. Quy Chuẩn Hiệu Năng & Tối Ưu (Performance)

1. **Object Pooling cho VFX (`VfxManager`)**:
   * Tuyệt đối không `Instantiate` và `Destroy` liên tục các Prefab Particle trong trận đấu.
   * Tất cả Prefab đòn đánh, kiếm khí, tia sét phải được tái sử dụng qua hàng đợi `Queue<GameObject>` của `VfxManager`.
2. **Đồng Bộ Tốc Độ Trận Đấu (Battle Speed x1, x2)**:
   * Do mọi VFX được kích hoạt qua **Animation Events**, khi thay đổi `animator.speed = 2.0f`, toàn bộ nhịp sinh VFX, trừ máu và âm thanh sẽ tự động co giãn chính xác mà không bao giờ bị lệch nhịp.
