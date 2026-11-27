# Quy Chuẩn Nạp Trước Tài Nguyên Chiến Đấu Vào RAM & Checklist Thêm Nhân Vật Mới

Tài liệu này quy định quy trình bắt buộc khi tạo thêm Nhân vật mới (Hero / Enemy), Kỹ năng mới hoặc VFX mới để đảm bảo toàn bộ tài nguyên luôn được nạp sẵn vào RAM tại `LoadingScene` trước khi vào `BattleScene`, giúp phát hoạt ảnh và VFX tức thì (0ms, không giật lag, không `Resources.Load` lại trong trận).

---

## 1. Kiến Trúc Nạp RAM Trước Khi Vào Trận (`LoadingScene` -> `BattleScene`)

1. **Điểm vào trận đấu**:
   - Mọi tính năng chuyển từ `LobbyScene` vào `BattleScene` (Cốt truyện `StoryPanelController`, Đấu trường `PvP`, Đột kích `Raid`...) **BẮT BUỘC** gọi:
     ```csharp
     BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
     ```
   - Tuyệt đối không gọi trực tiếp `SceneManager.LoadScene("BattleScene")`.

2. **Quy trình 4 bước của `BattleLoadingPreloadService` + `CombatResourceCache` tại `LoadingScene`**:
   - **Bước 1 (0% -> 28%)**: Quét và nạp toàn bộ `Resources/VFX`, `Resources/Hero`, `Resources/Skill`, `Resources/UI`, Material, Texture vào các bảng băm (`Dictionary` / `HashSet`) tĩnh trong RAM của `CombatResourceCache`.
   - **Bước 2 (28% -> 58%)**: Tải ngầm `BattleScene` theo chế độ Additive dưới nền `LoadingScene` (`Canvas.sortingOrder = 999`).
   - **Bước 3 (58% -> 78%)**: Gọi `CombatBattleController.SetupBattlefieldFromSavedFormation()` để sinh sẵn toàn bộ Tướng Đồng Minh và Quái Địch của ải, gọi `animator.Rebind()` & `animator.Update(0f)`, ghim toàn bộ `AnimationClip` vào RAM, tính trước thời gian bay của đạn và quét mọi `AnimationEvent` trên từng clip.
   - **Bước 4 (78% -> 98%)**: Thu thập toàn bộ Prefab VFX của các tướng tham chiến và Pre-warm (`ParticleSystem.Simulate`) ở tọa độ khuất ngoài camera trong 1 frame để nạp sẵn Mesh, Particle, Trail, LineRenderer và Shader lên RAM/GPU trước khi gỡ `LoadingScene`.

---

## 2. Checklist Bắt Buộc Khi Thêm Nhân Vật (Hero / Enemy) Mới

Khi tạo một nhân vật mới (ví dụ `hero_new`), bắt buộc thực hiện đầy đủ 4 bước sau:

### Bước 1: Thiết lập ScriptableObject (`HeroStats` & `HeroSkillConfig`)
- Tạo `HeroStats` và `HeroSkillConfig` cho nhân vật.
- Gán đầy đủ các Prefab VFX vùng/ô lưới vào `defaultAreaVfxPrefab` hoặc `hits[i].areaVfxPrefab` trong `HeroSkillConfig` (`NormalAttack`, `ActiveSkill`, `UltimateSkill`). `CombatResourceCache.CollectAndPinSkillConfigVfx` sẽ tự động ghim và Pre-warm các Prefab này khi vào trận.

### Bước 2: Thiết lập Prefab 3D & Cầu Nối VFX (`EffectBridge`)
- Trên Prefab nhân vật (`Assets/Prefabs/Characters/<HeroName>.prefab`):
  - Dùng `AnimatorOverrideController` kế thừa từ `DefaultCharacter.controller`.
  - Gắn `CharacterSockets`, `HeroCombatAnimationView`, `HeroHitReactionView`, `HeroHealReactionView`, `HeroStatusEffectReactionView`.
  - Gắn một trong các cầu nối VFX dùng chung (`UniversalProjectileBridge`, `UniversalColumnLaserBridge`, `UniversalSlashBridge`) hoặc script `<HeroName>EffectBridge` riêng.
- **Quy tắc đặt tên biến Prefab VFX trong `<HeroName>EffectBridge`**:
  - Mọi trường `[SerializeField]` chứa Prefab VFX trong `EffectBridge` phải có tên chứa từ khóa `Prefab`, `Vfx` hoặc nằm trong class/struct có tên chứa `Settings` (ví dụ: `normalAttackVfxPrefab`, `muzzleFlashPrefab`, `ultimateSkillSettings`).
  - `BattleLoadingPreloadService.CollectReferencedVfxFromComponent` sẽ tự động quét các trường này trên mọi Hero xuất trận để ghim vào RAM và Pre-warm tại `LoadingScene`.

### Bước 3: Đăng ký các Prefab VFX trong `Resources/VFX` vào `CombatResourceCache`
- Nếu nhân vật mới có VFX đặt trong thư mục `Assets/Resources/VFX/` (ví dụ VFX gọi qua `BaseStatusEffect.VfxPath`, nội tại như `YuuhaPassiveMarkEffect`, hoặc Animation Event `OnAnimSelfVfx("VFX/Ten_VFX")`):
  1. Thêm đường dẫn `"VFX/Ten_VFX"` vào mảng `KnownCoreVfxResourcePaths` trong [CombatResourceCache.cs](file:///d:/ValkyriaOfVerya/Assets/Scripts/Service/Combat/Resource/CombatResourceCache.cs).
  2. Thêm đường dẫn `"VFX/Ten_VFX"` vào `CollectCoreCachedVfxPrefabs` trong [BattleLoadingPreloadService.cs](file:///d:/ValkyriaOfVerya/Assets/Scripts/Service/Combat/Resource/BattleLoadingPreloadService.cs).
  3. Khi cần lấy Prefab VFX trong code runtime, **BẮT BUỘC** gọi:
     ```csharp
     GameObject prefab = CombatResourceCache.GetVfxPrefab("VFX/Ten_VFX");
     ```
     Tuyệt đối **KHÔNG** dùng `Resources.Load<GameObject>(...)` trực tiếp trong lúc đánh nhau.

### Bước 4: Đăng ký `HeroPrefabMapping` trên Scene
- Thêm phần tử mới vào danh sách `heroMappings` (và `fallbackHeroes`) của:
  - `CombatFormationSpawner` trong `Assets/Scenes/BattleScene.unity`.
  - `FormationGridController` trong `Assets/Scenes/SetupGrid.unity`.
