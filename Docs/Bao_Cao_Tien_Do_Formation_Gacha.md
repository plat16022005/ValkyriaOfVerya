# BÁO CÁO KẾT QUẢ THỰC HIỆN CÁC TÍNH NĂNG: XẾP ĐỘI HÌNH & CHIÊU MỘ TƯỚNG (GACHA)
 
**Phạm vi báo cáo:**
1. Giao diện Xếp Đội Hình (Team Formation UI): chọn tướng vào 9 ô, tính Lực Chiến tổng.
2. Hệ thống Chiêu Mộ Tướng (Gacha Banner): Gacha Thường/Cao Cấp, Cơ chế Bảo hiểm (Pity System).
3. Hoạt họa mở thẻ tướng Gacha 3D.

---

## TỔNG QUAN TIẾN ĐỘ THỰC HIỆN

| Hạng mục | Trạng thái | Tóm tắt mức độ hoàn thiện |
| :--- | :---: | :--- |
| **1. Giao diện Xếp Đội Hình (9 ô & Lực Chiến tổng)** | **Hoàn thành** | Đầy đủ UI chọn tướng sở hữu, kéo thả 3D vào lưới 3×3 (tối đa 5 tướng), hiệu ứng Ghost Shader, hoán đổi/thay thế/xếp tự động, tính CP thời gian thực, xác thực & đồng bộ Server-Authoritative và nạp sang Combat. |
| **2. Hệ thống Chiêu Mộ Tướng (Gacha Banner & Pity)** | **Hoàn thành cốt lõi & Backend; còn thiếu một số UI phụ** | Đầy đủ Banner Thường/Cao Cấp/Tân Thủ trên Master DB, cache ảnh R2 (RAM + Disk), quay x1/x10 Zero-Trust qua Cloud Functions (`rollHeroGacha`), Soft/Hard Pity, Shared Pity, bảo hiểm SR+ và 50/50 Rate-Up, quy đổi mảnh tướng trùng. UI chưa hiển thị bộ đếm Pity và popup Lịch sử/Thể lệ. |
| **3. Hoạt họa mở thẻ tướng Gacha 3D** | **Hoàn thành một phần (chưa hoàn chỉnh)** | Đã có phòng Gacha 3D, 2 mô hình máy Gashapon Thường/Cao Cấp, animation Camera chuyển giữa 2 máy và clip `Gacha.anim` rung/nảy máy. Chưa có hoạt họa mở/lật thẻ tướng 3D và chưa đấu nối sequence 3D vào luồng bấm Quay / chuyển Tab trên UI. |

---

## 1. GIAO DIỆN XẾP ĐỘI HÌNH (TEAM FORMATION UI): CHỌN TƯỚNG VÀO 9 Ô, TÍNH LỰC CHIẾN TỔNG

### 1.1. Kiến trúc Scene & Mô hình lưới 3×3 (9 ô)
* **Mở Scene tức thì (Preload Additive):** Màn hình [`SetupGrid.unity`](../Assets/Scenes/SetupGrid.unity) được [`AdditiveSceneNavigator`](../Assets/Scripts/Service/Core/AdditiveSceneNavigator.cs) nạp ngầm vào RAM ngay từ màn Loading và bật/tắt tức thì khi bấm nút Đội hình trong [`LobbySceneUI.GoToSetupGrid()`](../Assets/Scripts/UI/LobbyScene/LobbySceneUI.cs).
* **Lưới trận hình 3×3 (9 ô):**
  * Lớp Model gồm [`FormationGrid`](../Assets/Scripts/Model/Grid/FormationGrid.cs), [`FormationSlot`](../Assets/Scripts/Model/Grid/FormationSlot.cs) và [`GridPosition`](../Assets/Scripts/Model/Grid/GridPosition.cs), tổ chức 3 hàng × 3 cột (`Row 0`: Hàng Trước / Tiền tuyến, `Row 1`: Hàng Giữa / Trung tuyến, `Row 2`: Hàng Sau / Hậu phương; `Column 0..2`: Trái / Giữa / Phải).
  * Giới hạn đội hình xuất trận: tối đa **5 tướng** (`DEFAULT_MAX_HEROES = 5`), yêu cầu tối thiểu **1 tướng** mới cho phép lưu.
* **Dữ liệu lưu trữ đa đội hình:** [`PlayerFormationDocument`](../Assets/Scripts/Model/Player/PlayerDocuments.cs) hỗ trợ 3 tổ đội (`Team1`, `Team2`, `Team3` theo `ActiveTeamIndex`), mỗi vị trí lưu dưới dạng [`FormationSlotData`](../Assets/Scripts/Model/Player/PlayerDocuments.cs) với `SlotIndex = Row * 3 + Column` (`0..8`).

### 1.2. Cơ chế chọn tướng & Kéo thả vào 9 ô
* **Danh sách tướng sở hữu:** [`HeroFormationCardListController`](../Assets/Scripts/UI/Formation/HeroFormationCardListController.cs) lọc theo danh sách tướng người chơi thực sự sở hữu trong `PlayerDataManager.Instance.Heroes` để gán lên các thẻ [`GridHeroCard`](../Assets/Scripts/UI/Formation/GridHeroCard.cs) (prefab [`GridHeroCard.prefab`](../Assets/Prefabs/UI/GridHeroCard.prefab)).
* **Kéo thả từ UI Card ra sàn 3D ([`GridHeroCard`](../Assets/Scripts/UI/Formation/GridHeroCard.cs)):**
  * Phân biệt thông minh giữa vuốt cuộn dọc danh sách (`ScrollRect`) và kéo ngang ra ngoài danh sách để sinh mô hình 3D tướng tại vị trí con trỏ (`FormationGridController.SpawnHero`) hoặc nhấc trực tiếp tướng đang đứng trên sân (`GetDeployedHero`).
  * Hiển thị trạng thái tướng đã xuất trận bằng `deployedIndicator` và làm mờ thẻ (`deployedAlpha = 0.45f`).
* **Kéo thả 3D & Shader bóng mờ ([`DraggableHero`](../Assets/Scripts/Controller/Formation/DraggableHero.cs)):**
  * Hỗ trợ đồng thời Unity New Input System (`Touchscreen` & `Mouse`) và Legacy Input.
  * Nhấc bổng tướng lên khỏi mặt sàn (`liftHeight = 0.4f`), tạm tắt Collider để tia Raycast không bị che, đồng thời chuyển sang vật liệu bán trong suốt bằng shader [`Valkyria/FormationGhost`](../Assets/Shaders/FormationGhost.shader) (có `MaterialBackup` để khôi phục nguyên trạng Toon/Lit shader ban đầu sau khi thả).
* **Điều phối 9 ô & Ràng buộc trực quan ([`FormationGridController`](../Assets/Scripts/Controller/Formation/FormationGridController.cs) & [`FormationSlotView`](../Assets/Scripts/View/Formation/FormationSlotView.cs)):**
  * Xác định ô đích bằng `Physics.RaycastAll` vào Collider của 9 `FormationSlotView` (fallback `GetClosestSlot` trong `snapDistance = 3.0f`).
  * Đổi màu trực quan từng ô theo trạng thái: bình thường (`normalColor`), rê chuột qua (`hoverColor` xanh cyan), đã có tướng (`occupiedColor` xanh lá), bị chặn (`blockedColor` / `blockedHoverColor` đỏ khi đội đã đủ 5 tướng và người chơi kéo thêm tướng mới từ danh sách).
  * Xử lý đầy đủ 4 tình huống: **đặt vào ô trống**, **hoán đổi vị trí (`SwapSlots`)** khi kéo giữa 2 ô trên lưới, **thay thế** khi kéo thẻ mới từ UI đè lên ô có tướng, và **gỡ tướng** khi thả ra ngoài lưới (`RemoveHeroFromFormation`).
* **Bảng điều khiển HUD ([`FormationInfoHUDController`](../Assets/Scripts/UI/Formation/FormationInfoHUDController.cs)):**
  * Cập nhật real-time `Số lượng: {occupiedCount}/{maxHeroes}` và `Lực chiến: {currentBoardCp:N0}` qua sự kiện `OnFormationChanged`.
  * **Xếp tự động (`AutoDeployTopHeroes`):** Tự chọn tối đa 5 tướng sở hữu có Lực Chiến cao nhất và sắp vào thứ tự ô ưu tiên `(0,1), (1,1), (2,1), (0,0), (0,2), (1,0), (1,2), (2,0), (2,2)`.
  * **Xóa tất cả (`ClearBoardOnly`):** Dọn bàn cờ trên scene (chưa ghi đè Server cho tới khi bấm Lưu).
  * **Lưu đội hình:** Nút chỉ sáng (`interactable = true`) khi `occupiedCount >= 1` và `HasUnsavedChanges()` xác nhận có thay đổi so với snapshot đã lưu.

### 1.3. Tính Lực Chiến tổng (Combat Power - CP) & Đồng bộ Server / Combat
* **Tính chỉ số thực tế:** [`HeroStatService.CreateRuntimeStats()`](../Assets/Scripts/Service/Combat/Calculation/HeroStatService.cs) tổng hợp chỉ số gốc từ `HeroStats`, cấp độ `Level`, hệ số tăng trưởng & bonus từ bậc Sao 1–5 ([`HeroStarConfig`](../Assets/Scripts/Model/HeroStarConfig.cs)), hệ số nhân phẩm chất 0–5 ([`HeroQualityConfig`](../Assets/Scripts/Model/HeroQualityConfig.cs)) và tổng chỉ số cộng thêm từ 6 ô trang bị ([`EquipmentConfig`](../Assets/Scripts/Model/Equipment/EquipmentConfig.cs)).
* **Công thức Lực Chiến chuẩn hóa 1:1 Client – Server:**  
  Được cài đặt đồng nhất tại [`PlayerDataManager.CalculateHeroCombatPower()`](../Assets/Scripts/Service/Player/PlayerDataManager.cs) (Client) và [`computeHeroCombatPower()`](../functions/modules/shared/combatPower.js) (Backend):

$$\text{Hero CP} = (\text{HP} \times 0.2) + (\text{ATK} \times 5) + (\text{DEF} \times 3) + (\text{SPD} \times 15) + (\text{CritRate} \times 25) + (\max(0, \text{CritDmg} - 100) \times 15) + (\text{Star} \times 500) + (\text{SkillSum} \times 200)$$

* **Tính Lực Chiến tổng theo thời gian thực trên bàn cờ:** [`FormationGridController.GetCurrentBoardCombatPower()`](../Assets/Scripts/Controller/Formation/FormationGridController.cs) cộng tổng CP của tất cả tướng đang đặt trên 9 ô (có `CalculateHeroCpFallback` nếu thiếu dữ liệu).
* **Lưu trữ & Xác thực Server-Authoritative (Zero-Trust):** [`FormationStorageService`](../Assets/Scripts/Service/Formation/FormationStorageService.cs) lưu bản sao dự phòng xuống `PlayerPrefs` (`VALKYRIA_SAVED_FORMATION`) và đồng bộ lên Server qua [`PlayerUserDataRepository.SaveFormation()`](../Assets/Scripts/Repository/Player/PlayerUserDataRepository.cs) gọi Cloud Function [`saveUserFormation`](../functions/modules/user/userController.js). Backend xác minh toàn bộ tướng nằm trong `UserData/Heroes`, bỏ qua CP client gửi lên, tự tính lại `computeTeamCombatPower` từ Firestore rồi ghi nguyên tử vào `UserData/Formation` và `UserData/Profile.TotalCombatPower`.
* **Đồng bộ sang Lobby & Trận đấu:** [`LobbySceneUI`](../Assets/Scripts/UI/LobbyScene/LobbySceneUI.cs) hiển thị `TotalCombatPower` tại sảnh chính; [`CombatFormationSpawner.SpawnPlayerFormation()`](../Assets/Scripts/Controller/Combat/CombatFormationSpawner.cs) đọc đội hình đã lưu để spawn các tướng đồng minh vào đúng tọa độ 1:1 trên `BattleGrid` khi vào chiến đấu.

---

## 2. HỆ THỐNG CHIÊU MỘ TƯỚNG (GACHA BANNER): GACHA THƯỜNG/CAO CẤP, CƠ CHẾ BẢO HIỂM (PITY SYSTEM)

### 2.1. Kiến trúc Master-Shard & Bảo mật Zero-Trust
Tuân theo đặc tả tại [`Gacha_Banner_Architecture_Blueprint.md`](../Docs/Gacha_Banner_Architecture_Blueprint.md):
* **Master Database `(default)`:** Collection `GachaBanners/{seasonId}` lưu mùa phát hành ([`GachaSeasonDocument`](../Assets/Scripts/Model/Gacha/GachaBannerModels.cs)) và Map `Banners` chứa cấu hình từng banner ([`GachaBannerConfig`](../Assets/Scripts/Model/Gacha/GachaBannerModels.cs)). File [`firestore.rules`](../firestore.rules) cho phép Client đọc công khai (`allow read: if true`) và chỉ Admin/Manager được tạo/sửa.
* **Shard Database `server-x`:** Lưu trạng thái Pity tại `Users/{userId}/UserData/GachaState` ([`PlayerGachaStateDocument`](../Assets/Scripts/Model/Gacha/GachaBannerModels.cs)) và nhật ký từng lần quay tại subcollection `Users/{userId}/GachaHistory/{logId}`. File [`functions/firestore.server.rules`](../functions/firestore.server.rules) chỉ cho chính chủ đọc và khóa ghi hoàn toàn từ Client (`allow write: if false`).

### 2.2. Gacha Thường / Cao Cấp & Giao diện Unity Client
* **Phân loại Banner & Chi phí quay (`GachaCostConfig`):**
  * Hỗ trợ các loại banner qua `BannerType`: `"standard"` (Gacha Thường), `"limited"` (Gacha Cao Cấp / Giới Hạn), `"novice"` (Tân Thủ), sắp xếp hiển thị theo `SortOrder`.
  * **Banner Thường (`standard`):** Tiêu hao vé `item_04` (*Lõi cộng hưởng sơ cấp*).
  * **Banner Cao Cấp (`limited`):** Tiêu hao vé `item_05` (*Lõi cộng hưởng cao cấp*), có cấu hình tướng tiêu điểm `RateUpHeroIds`.
  * Hỗ trợ quay đơn (`x1`), quay nhiều (`MultiRollCount`, mặc định `x10`), kiểm tra lịch mở UTC (`StartTime`/`EndTime`), giới hạn lượt theo tài khoản (`MaxTotalRolls`) và cơ chế `AllowGemFallback` dùng `Gems` (`GemCostPerRoll`) khi thiếu vé.
* **Nạp dữ liệu & Cache ảnh Banner từ Cloudflare R2:**
  * [`LoadAndCheckFlowController`](../Assets/Scripts/UI/LoginSceneUI/Controller/LoadAndCheckFlowController.cs) nạp sẵn Banner và tải ảnh ngay từ bước khởi động (Bước 5d) thông qua [`GachaBannerService.EnsureActiveBannersLoaded()`](../Assets/Scripts/Service/Gacha/GachaBannerService.cs) và [`GachaBannerRepository`](../Assets/Scripts/Repository/GachaBanner/GachaBannerRepository.cs).
  * Ảnh PNG/JPG tải từ Cloudflare R2 được lưu 2 tầng: **RAM Cache** trên [`SystemConfigManager`](../Assets/Scripts/Config/SystemConfigManager.cs) và **Disk Cache** (hash SHA-256 tại `Application.persistentDataPath/GachaBannerCache`, giải mã `markNonReadable: true`, fallback `Resources/Gacha/`).
  * Trạng thái Pity của người chơi được trả sẵn trong `getInitialUserData` ([`userController.js`](../functions/modules/user/userController.js)) hoặc nạp qua [`GachaBannerService.EnsureGachaStateLoaded()`](../Assets/Scripts/Service/Gacha/GachaBannerService.cs) (có fallback gọi Cloud Function `getGachaState`).
* **Giao diện `GachaScene` theo chuẩn MVC ([`GachaScene.unity`](../Assets/Scenes/GachaScene.unity)):**
  * [`GachaSceneController`](../Assets/Scripts/UI/GachaScene/GachaSceneController.cs) & [`GachaSceneView`](../Assets/Scripts/UI/GachaScene/GachaSceneView.cs):
    * Hiển thị danh sách Tab Banner ([`GachaBannerTabView`](../Assets/Scripts/UI/GachaScene/GachaBannerTabView.cs)) phân biệt nền, khung và badge `Limited` / `Novice` / `Standard` qua [`GachaUiSpriteConfig`](../Assets/Scripts/Config/GachaUiSpriteConfig.cs).
    * Hiển thị ảnh nền Banner lên mặt phẳng 3D trên máy Gashapon (`ApplyBannerToPlaneRenderer`).
    * Hiển thị Tướng tiêu điểm (`OwnedHero` / `DisplaySpotlightHero`), Pool tướng bậc SR (`ObtainableHeroes` với [`GachaObtainableHeroCardView`](../Assets/Scripts/UI/GachaScene/GachaObtainableHeroCardView.cs)), thanh tiền tệ trên top bar (`item_05`, `item_04`, `Gems`) và cập nhật động chi phí/icon cho 2 nút `Quay x1` / `Quay x10`.
    * Hiển thị bảng kết quả quay qua [`GachaRewardPanelView`](../Assets/Scripts/UI/GachaScene/GachaRewardPanelView.cs) và [`GachaHeroRewardCardView`](../Assets/Scripts/UI/GachaScene/GachaHeroRewardCardView.cs) (prefab [`HeroReward.prefab`](../Assets/Prefabs/UI/HeroReward.prefab)) với viền màu theo phẩm chất `R` / `SR` / `SSR` / `UR`.

### 2.3. Cơ chế Bảo hiểm (Pity System) & RNG phía Server
Toàn bộ logic quay thưởng được thực thi trong Cloud Function [`rollHeroGacha`](../functions/modules/gacha/gachaController.js) (kèm `getGachaState` và `getGachaHistory`):
* **Transaction & RNG an toàn:** Dùng `crypto.randomInt` (`cryptoRandom()`) bên trong `shardDb.runTransaction` để đảm bảo tính nguyên tử khi kiểm tra hạn mở, trừ tài nguyên, tính kết quả và cập nhật dữ liệu.
* **Shared Pity (`SharedPityGroup`):** Các banner cùng nhóm (ví dụ `limited_hero`) dùng chung `SsrPityCounter`, `SrPityCounter`, `GuaranteedRateUp` và `TotalRolls`.
* **Hard Pity (`HardPityCount`):** Khi `nextSsrPity >= HardPityCount` (mặc định cấu hình `90`), đảm bảo 100% nổ bậc cao (`SSR` hoặc `UR`) trong `rollTierWithPity()`.
* **Soft Pity (`SoftPityStart`, `SoftPityStepRate`):** Bắt đầu từ mốc `SoftPityStart` (mặc định `70`), mỗi lượt cộng thêm `SoftPityStepRate` (mặc định `+0.05`/lượt) vào tỷ lệ `UR`/`SSR` và trừ tương ứng từ `R` rồi `SR`.
* **Bảo hiểm SR+ (`GuaranteedSrEvery`):** Nếu kết quả quay ra `R` khi `nextSrPity >= GuaranteedSrEvery` (mặc định `10`), tự động nâng kết quả lên `SR` (hoặc `SSR`/`UR` nếu pool SR trống).
* **Bảo hiểm Rate-Up 50/50 (`EnableRateUpGuarantee`, `RateUpWinChance`):** Khi nổ `SSR`/`UR` trên banner có `RateUpHeroIds`, hệ thống quay theo xác suất `RateUpWinChance`; nếu lệch sang pool thường (`offBannerEntries`), bật `GuaranteedRateUp = true` để lần nổ `SSR`/`UR` tiếp theo chắc chắn 100% ra tướng Rate-Up.
* **Xử lý nhận tướng mới & quy đổi trùng (`DuplicateConversion`):**
  * Tướng chưa sở hữu được thêm vào `UserData/Heroes` (`Level: 1, Star: 1, Quality: 0, SkillLvs: [1,1,1]`).
  * Tướng đã sở hữu được quy đổi thành **50% số mảnh ghép tướng** qua [`getDuplicateShardAmount()`](../functions/modules/shared/heroStar.js) (`R = 15`, `SR = 25`, `SSR = 50`, `UR = 75` hoặc 50% `RequiredShardsToSummon`) cộng vào `UserData/Inventory` kèm vật phẩm thưởng (`BonusItemId`, `BonusQty`), đồng thời ghi log vào `GachaHistory` và cập nhật lại Singletons trên Client.

### 2.4. Phần còn thiếu ở UI Gacha
* Dữ liệu Pity (`CurrentGachaState`) và Cloud Function `getGachaHistory` đã sẵn sàng, nhưng trên giao diện [`GachaSceneView`](../Assets/Scripts/UI/GachaScene/GachaSceneView.cs) hiện chưa bổ sung text hiển thị số lượt Pity hiện tại/còn lại và chưa có popup Lịch sử quay / Chi tiết tỷ lệ.

---

## 3. HOẠT HỌA MỞ THẺ TƯỚNG GACHA 3D

### 3.1. Những gì đã làm được trong không gian 3D Gacha
* **Bối cảnh 3D & 2 máy Gashapon ([`GachaScene.unity`](../Assets/Scenes/GachaScene.unity)):**
  * Dựng phòng Gacha 3D (`GachaRoom`) có nhân vật [`Akina.prefab`](../Assets/Prefabs/Characters/Akina.prefab) và 2 máy triệu hồi 3D đặt trong scene:
    * [`Gashapon.prefab`](../Assets/Prefabs/Gashapon.prefab) (mô hình [`Gashapon.fbx`](../Assets/Model/Gashapon.fbx) cho banner Cao cấp): gắn sẵn mesh `Plane` để [`GachaSceneView.ApplyBannerToPlaneRenderer()`](../Assets/Scripts/UI/GachaScene/GachaSceneView.cs) chiếu động artwork Banner tải từ Cloudflare R2 lên thân máy 3D.
    * [`GashaponNormal.prefab`](../Assets/Prefabs/GashaponNormal.prefab) (mô hình [`GashaponNormal.fbx`](../Assets/Model/GashaponNormal.fbx) cho banner Thường).
* **Animator chuyển góc nhìn Camera 3D ([`Camera.controller`](../Assets/Animations/Scene/GachaScene/Camera/Camera.controller)):**
  * Cấu hình Blend Tree `"Gashapon"` chuyển đổi giữa [`Idle.anim`](../Assets/Animations/Scene/GachaScene/Camera/Idle.anim) và [`IdleNormal.anim`](../Assets/Animations/Scene/GachaScene/Camera/IdleNormal.anim), cùng 2 animation chuyển cảnh [`NextGashaponNormal.anim`](../Assets/Animations/Scene/GachaScene/Camera/NextGashaponNormal.anim) và [`NextGashaponSpecial.anim`](../Assets/Animations/Scene/GachaScene/Camera/NextGashaponSpecial.anim).
  * Script [`TestNextGasha.cs`](../Assets/TestNextGasha.cs) điều khiển thử nghiệm chuyển góc Camera giữa 2 máy Gashapon qua phím tắt (`N` / `M`).
* **Animation máy Gashapon ([`Gacha.anim`](../Assets/Animations/Scene/GachaScene/Gashapon/Gacha.anim)):**
  * Đã dựng clip hoạt họa dài ~1.83 giây (keyframes nhún, nảy, xoay/nghiêng cỗ máy) cùng [`Idle.anim`](../Assets/Animations/Scene/GachaScene/Gashapon/Idle.anim) và [`Gashapon.controller`](../Assets/Animations/Scene/GachaScene/Gashapon/Gashapon.controller).

### 3.2. Những phần chưa hoàn thiện / chưa tích hợp
* **Chưa có hoạt họa mở & lật thẻ tướng 3D:** Trong dự án hiện chưa có prefab/model thẻ tướng 3D (hoặc viên nang Gashapon rơi ra), hiệu ứng ánh sáng/VFX phân bậc độ hiếm (`R`/`SR`/`SSR`/`UR`) và sequence mở/lật từng thẻ 3D trước khi tổng kết.
* **Chưa đấu nối Animator 3D vào luồng UI quay Gacha:**
  * [`Gashapon.controller`](../Assets/Animations/Scene/GachaScene/Gashapon/Gashapon.controller) hiện mới chỉ có state mặc định `Idle`, chưa thêm state/trigger chuyển sang clip `Gacha.anim`.
  * [`GachaSceneController`](../Assets/Scripts/UI/GachaScene/GachaSceneController.cs) khi người chơi đổi Tab Banner chưa gọi trigger chuyển Camera 3D của [`TestNextGasha`](../Assets/TestNextGasha.cs), và khi nhận kết quả từ `rollHeroGacha`, hàm `ShowRollOutcomeRewards()` đang bật thẳng bảng kết quả UI 2D [`GachaRewardPanelView`](../Assets/Scripts/UI/GachaScene/GachaRewardPanelView.cs) thay vì chờ chạy xong hoạt họa mở thẻ 3D.
