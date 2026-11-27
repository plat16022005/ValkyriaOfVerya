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

* **8 Parameters Chuẩn Trong DefaultCharacter.controller**:
  * **2 Triggers**:
    * `TakeHit` (Trigger) - Kích hoạt phản ứng khi nhận sát thương.
    * `Die` (Trigger) - Kích hoạt chuyển động tử trận từ Any State.
  * **6 Bools**:
    * `NormalAttack` (Bool) - Bật `true` khi đánh thường, tắt `false` khi hoàn tất hoặc nhận event `OnAnimComplete`.
    * `ActiveSkill` (Bool) - Bật `true` khi thi triển chiến kỹ, tắt `false` khi hoàn tất.
    * `UltimateSkill` (Bool) - Bật `true` khi xả tuyệt kỹ Nộ, tắt `false` khi hoàn tất.
    * `MoveUp` (Bool) - Lướt/di chuyển lên vị trí đối thủ.
    * `Started` (Bool) - Tư thế bắt đầu trận / khai cuộc.
    * `MoveDown` (Bool) - Lướt/rút lui về lại ô vị trí ban đầu.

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
| `OnAnimDashStart` | `int phaseIndex` | Frame A bắt đầu lướt đâm xuyên | Bắt đầu pha lướt đâm xuyên qua đối thủ hoặc xuyên cột/đội hình (In-Action Dash). |
| `OnAnimHit` | `int hitIndex` (0, 1, 2...) | Frame chém trúng / chạm mục tiêu | Đọc `SkillHitEntry[hitIndex]`, sinh VFX va chạm, phát SFX, trừ HP, kích hoạt `TakeHit` trên đối thủ. |
| `OnAnimDashEnd` | `int phaseIndex` | Frame B kết thúc lướt đâm xuyên | Cố định vị trí sau lưng đối thủ / cuối cột và xoay hướng mặt. |
| `OnAnimScreenShake` | `string config` hoặc `float intensity` hoặc *Không* | Bất kỳ frame chém/bắn/giáng đòn | Rung màn hình (Camera Shake). Nhập chuỗi `"thời_gian, độ_mạnh"` (VD: `"0.15, 0.2"`), hoặc nhập Float độ mạnh (VD: `0.25`), hoặc để trống dùng mặc định Inspector. Hỗ trợ alias `OnAnimShake`. |
| `OnAnimHitStop` | `float duration` hoặc `string config` hoặc *Không* | Frame chém trúng / va chạm cực mạnh | Dừng/khựng toàn bộ màn hình (Hit Stop / Frame Freeze). Nhập Float thời gian dừng giây (VD: `0.08`), hoặc nhập chuỗi, hoặc để trống dùng mặc định Inspector. Hỗ trợ alias `OnAnimFreezeScreen`, `OnAnimFreeze`. |
| `OnAnimAfterimageStart` | `int frameInterval` hoặc `string config` hoặc *Không* | Frame bắt đầu chuỗi vung đòn/lướt nhanh | Bắt đầu sinh dư ảnh (Afterimage) liên tục theo chu kỳ số frame (VD: nhập Int `2` = cứ 2 frame sinh 1 ảnh, hoặc nhập String `"2, 0.3, #00E5FF"`). |
| `OnAnimAfterimageEnd` | *Không* | Frame kết thúc vung đòn/lướt | Dừng chuỗi sinh dư ảnh. Tự động dừng an toàn khi hết clip (`OnAnimComplete`). |
| `OnAnimDashAuraStart` | `float scale` hoặc `string config` hoặc *Không* | Frame bắt đầu phóng lao/lướt húc | Kích hoạt luồng khí xé gió bao quanh thân Hero (Mach Wind Tunnel). Hỗ trợ alias: `OnAnimWindAuraStart`, `OnAnimWindConeStart`, `OnAnimRushAuraStart`. |
| `OnAnimDashAuraEnd` | *Không* | Frame kết thúc pha lướt / chạm đích | Tắt luồng khí bao quanh Hero. Hỗ trợ alias: `OnAnimWindAuraEnd`, `OnAnimWindConeEnd`, `OnAnimRushAuraEnd`. |
| `OnAnimDismissShadow` | *Không* | Frame lướt về trùng ô cũ | Thu hồi và làm tan biến cái bóng ở ô cũ kèm hiệu ứng tụ khí. |
| `OnAnimComplete` | *Không* | Frame cuối cùng của clip | Báo cho Turn Manager kết thúc lượt diễn hoạt để chuyển lượt. |


---

### ⚠️ QUY TẮC CỐT LÕI: PHÁT HIỆU ỨNG (VFX) PHẢI DÙNG EVENT VÀ EVENT BẮT BUỘC NẰM TRONG EFFECTBRIDGE

1. **Bắt buộc dùng Animation Event để phát VFX:**
   - Khi muốn phát bất kỳ hiệu ứng kỹ năng nào (bắn đạn, tia lửa nòng súng, triệu hồi vòng tròn ma pháp, sét giáng, tích tụ năng lượng, chém sóng kiếm...), **BẮT BUỘC PHẢI DÙNG ANIMATION EVENT** đặt trên Timeline của Animation Clip.
   - Không được kích hoạt VFX tùy tiện bằng timer hoặc frame giả lập nếu clip đã có thể gắn event.

2. **Hàm Animation Event phát VFX BẮT BUỘC PHẢI NẰM TRONG `<HeroName>EffectBridge`:**
   - Toàn bộ các hàm nhận Animation Event phục vụ phát VFX đặc thù của tướng (ví dụ: `OnAnimFire()`, `OnAnimLightningStrike()`, `OnAnimSummonCircle()`, v.v.) **BẮT BUỘC PHẢI ĐẶT TRỰC TIẾP TRONG SCRIPT `EffectBridge` CỦA TƯỚNG ĐÓ** (như `IrinaEffectBridge.cs`, `HitomiLightningVfxBridge.cs`).
   - Khi làm animation trong Unity Animation Window, animator chọn trực tiếp hàm từ component `EffectBridge` trên GameObject của tướng.

3. **CẤM đưa hàm phát VFX đặc thù vào `HeroCombatAnimationView`:**
   - `HeroCombatAnimationView` là script lõi dùng chung cho TẤT CẢ các nhân vật trong game (chỉ quản lý MoveUp, MoveDown, TakeHit, OnAnimHit trừ máu, OnAnimComplete hết lượt).
   - **Tuyệt đối không được nhét các hàm phát hiệu ứng đặc thù của riêng một tướng (như `OnAnimFire`, `OnAnimShoot`...) vào `HeroCombatAnimationView`**. Mọi code VFX của tướng phải được cô lập 100% trong `EffectBridge` để đảm bảo kiến trúc sạch sẽ và không làm phình to script diễn hoạt chung.

---

## 3. Hệ Thống Điểm Neo Xương (`CharacterSockets`)

Mỗi Prefab nhân vật 3D phải gắn component `CharacterSockets` để định vị vị trí sinh VFX chính xác trên cơ thể:
* `WeaponSocket`: Đặt tại lưỡi kiếm, đầu nòng súng hoặc đầu gậy phép (dùng cho tích năng lượng, vệt kiếm quang).
* `ChestSocket`: Đặt tại xương ngực (`Spine` / `Chest`) của nhân vật (dùng cho VFX trúng đòn, đạn găm, tia chém).
* `RootSocket`: Đặt tại gốc chân của nhân vật (dùng cho vòng ma pháp, nứt đất, nổ phạm vi, hào quang Aura).

### ⚠️ Quy Chuẩn Góc Quay (Rotation) & Gán Cha (Parenting) Cho VFX
1. **Bảo tồn góc quay của Prefab (CẤM dùng cứng `Quaternion.identity`)**:
   * Khi gọi `Instantiate(prefab, spawnPos, ...)`, **TUYỆT ĐỐI KHÔNG DÙNG CỨNG `Quaternion.identity`**.
   * *Lý do*: Rất nhiều VFX / Particle System (đặc biệt là vòng aura tròn, cột sáng, tia phun lên trời) yêu cầu góc quay `X = -90°` để hướng thẳng đứng. Nếu dùng `Quaternion.identity`, Unity sẽ ép góc về `(0, 0, 0)`, làm xóa sạch góc tinh chỉnh của Prefab và khiến VFX bị nằm rạp/lật ngang 90 độ.
   * **Công thức chuẩn**:
     ```csharp
     Quaternion spawnRot = (parent != null ? parent.rotation : Quaternion.identity) * prefab.transform.rotation;
     GameObject instance = Instantiate(prefab, spawnPos, spawnRot, parent);
     ```
2. **Quy tắc gán Cha (`parent`) cho điểm neo Gốc Chân (`Root`)**:
   * Với hiệu ứng chân (`EffectVfxSocket.Root` / Aura / Vòng ma pháp / Status Effect):
     * **Tọa độ (`spawnPos`)**: Lấy theo `sockets.RootPosition` (hoặc `transform.position`).
     * **Cha (`parent`)**: **BẮT BUỘC GÁN VÀO `transform` CỦA NHÂN VẬT**, **KHÔNG ĐƯỢC GÁN VÀO XƯƠNG RIG FBX** (`sockets.RootSocket`).
     * *Lý do*: Xương armature của mô hình FBX thường mang góc xoay trục Blender/Maya (lệch 90°) và bị lắc lư liên tục theo từng khung hình của clip animation. Gán trực tiếp vào xương FBX sẽ làm hiệu ứng dưới chân bị méo mó, lật 90° hoặc nghiêng ngả bất thường.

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

### D. Kỹ Thuật Đâm Xuyên Đối Thủ & Đội Hình Trong Khi Tung Chiêu (In-Action Pierce Dash)
* **Khái niệm**: Thay vì chỉ đứng yên tại chỗ phát anim tấn công, nhân vật thực hiện lướt dịch chuyển thực tế trong không gian 3D trong khoảng **Frame A đến Frame B** của Animation Clip:
  * *Đâm xuyên kẻ địch đơn lẻ (`PierceTarget`)*: Bắt đầu từ trước mặt mục tiêu (`targetPos - forward * meleeOffset`), trong khoảng Frame A -> Frame B lướt xuyên qua ra sau lưng mục tiêu (`targetPos + forward * passThroughOffset`).
  * *Đâm xuyên cột đội hình (`PierceColumn`)*: Bắt đầu từ đầu cột (trước Row 0), lướt xuyên qua toàn bộ 3 hàng địch đến sau lưng hàng cuối cùng (sau Row 2).
  * *Đâm xuyên hàng ngang (`PierceRow`)* hoặc *Đâm xuyên toàn đội hình (`PierceFormation`)*.
* **Cơ chế thời gian kép (Dual Timing)**:
  1. *Frame Index / Normalized Time*: Tự động tính toán theo số Frame (Frame A -> Frame B) trên clip mà không cần bắt buộc người làm animation phải chỉnh tay Event trong FBX.
  2. *Animation Events*: Hỗ trợ thêm 2 Event `OnAnimDashStart` và `OnAnimDashEnd` trên timeline để đồng bộ 100% với frame chém.
* **Đồng bộ kết thúc chiêu**: Sau khi phát xong animation (chạm event `OnAnimComplete`), nhân vật bật `MoveDown` và lướt mượt mà từ vị trí kết thúc đâm xuyên (sau lưng địch / cuối cột) trở về lại đúng ô ban đầu trên Lưới.

---

## 5. Quy Chuẩn Hiệu Năng, Preload RAM (`LoadingScene`) & Checklist Thêm Nhân Vật Mới

1. **Nạp sẵn VFX, AnimationClip & Tài nguyên Hero vào RAM tại `LoadingScene` (`CombatResourceCache` & `BattleLoadingPreloadService`)**:
   * **CẤM gọi `Resources.Load` trực tiếp trong lúc chiến đấu**: Mọi truy xuất VFX, Material, Texture, `HeroStats`, `HeroSkillConfig` trong trận đấu bắt buộc phải đi qua `CombatResourceCache.GetVfxPrefab(path)`, `CombatResourceCache.GetVfxComponent<T>(path)`, `CombatResourceCache.GetMaterial(path)`, `CombatResourceCache.GetTexture(path)`.
   * **Luồng vào màn chơi bắt buộc đi qua `LoadingScene`**: Mọi chế độ chơi (Cốt truyện `PanelStory`, Đấu trường `PvP`, Đột kích `Raid`...) khi chuyển vào `BattleScene` bắt buộc phải gọi:
     ```csharp
     BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
     ```
     để `LoadingScene` nạp toàn bộ `Resources/VFX`, tải ngầm `BattleScene`, khởi tạo các Hero tham chiến, gọi `animator.Rebind()` + ghim toàn bộ `AnimationClip` vào RAM và Pre-warm (`ParticleSystem.Simulate`) toàn bộ Prefab VFX trước khi trận đấu bắt đầu.
2. **Checklist Bắt Buộc Khi Làm Thêm Nhân Vật (Hero / Quái) Mới**:
   * **Khai báo Prefab VFX trong `EffectBridge` / `HeroSkillConfig`**:
     * Mọi biến tham chiếu Prefab VFX trong script `<HeroName>EffectBridge` (hoặc `UniversalProjectileBridge`, `UniversalColumnLaserBridge`, `UniversalSlashBridge`) phải đặt tên biến chứa từ khóa `Prefab`, `Vfx` hoặc nằm trong khối `Settings` để `BattleLoadingPreloadService` tự động quét, ghim vào RAM và Pre-warm khi loading.
     * Các VFX vùng/ô lưới gán trực tiếp vào `areaVfxPrefab` hoặc `defaultAreaVfxPrefab` trong `HeroSkillConfig`.
   * **Đăng ký VFX gọi động trong `Resources/VFX`**:
     * Nếu nhân vật mới có hiệu ứng Status Effect (`effect.VfxPath`), nội tại, hoặc Animation Event (`OnAnimSelfVfx`, `OnAnimDashAuraStart`) tải VFX theo đường dẫn từ `Assets/Resources/VFX/`, bắt buộc thêm đường dẫn `"VFX/<TenPrefab>"` vào danh sách `KnownCoreVfxResourcePaths` trong `Assets/Scripts/Service/Combat/Resource/CombatResourceCache.cs` và `CollectCoreCachedVfxPrefabs` trong `Assets/Scripts/Service/Combat/Resource/BattleLoadingPreloadService.cs`.
   * **Đăng ký Ánh Xạ Nhân Vật (`HeroPrefabMapping`)**:
     * Thêm `HeroPrefabMapping` (`heroId`, `displayName`, `heroStats`, `characterPrefab`) vào `CombatFormationSpawner` trong `BattleScene` và `FormationGridController` trong `SetupGrid`.
   * Xem chi tiết đầy đủ tại: [character_and_combat_preload_rules.md](file:///d:/ValkyriaOfVerya/.agents/rules/character_and_combat_preload_rules.md).
3. **Đồng Bộ Tốc Độ Trận Đấu (Battle Speed x1, x2)**:
   * Do mọi VFX được kích hoạt qua **Animation Events**, khi thay đổi `animator.speed = 2.0f`, toàn bộ nhịp sinh VFX, trừ máu và âm thanh sẽ tự động co giãn chính xác mà không bao giờ bị lệch nhịp.

---

## 6. Quy Chuẩn Sinh Ảnh & Tích Hợp Texture VFX (AI Texture Rules)

Mọi yêu cầu sinh ảnh texture bằng AI cho các hiệu ứng (vòng tròn ma pháp, vòng điện nổ, đạn, beam, aura, muzzle flash) phải tuân thủ nghiêm ngặt theo tài liệu:
👉 **[vfx_texture_generation_and_integration.md](file:///d:/ValkyriaOfVerya/.agents/rules/vfx_texture_generation_and_integration.md)** (Nền đen `#000000`, 2D Top-down orthographic, Lõi trắng HDR + Hào quang viền bão hòa, Falloff mềm, không UI/watermark).
