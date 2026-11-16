# Quy Tắc Kiến Trúc Firebase: Firestore & Cloud Functions

Quy tắc này áp dụng cho toàn bộ dự án **ValkyriaOfVerya** khi làm việc với tầng Dữ liệu (Repository), Firebase Firestore và Cloud Functions.
Mọi lập trình viên và AI Agent khi can thiệp vào hệ thống backend hoặc tầng dữ liệu **BẮT BUỘC PHẢI TUÂN THỦ 100% CÁC NGUYÊN TẮC DƯỚI ĐÂY**.

---

## ⚠️ ĐIỀU CẤM KỴ TUYỆT ĐỐI (ANTI-CHEAT & ZERO-TRUST CLIENT)

1. **CẤM KHỞI TẠO TÀI SẢN TÂN THỦ Ở CLIENT**:
   - Tuyệt đối **CẤM** viết logic cấp phát vàng, ngọc, thể lực, tặng tướng ban đầu, tặng vé gacha hoặc sách exp ở phía Unity Client (Service, Controller hay Repository).
   - Nếu để Client tự định nghĩa và ghi tài sản khởi đầu, người chơi chỉ cần dịch ngược file APK (decompile) là có thể sửa code để hack vô hạn tài nguyên ngay từ khi mở game.

2. **CẤM CLIENT GHI TRỰC TIẾP LÊN DATABASE GAMEPLAY (`server-x`)**:
   - File [`firestore.server.rules`](file:///d:/ValkyriaOfVerya/firestore.server.rules) đã khóa cứng toàn bộ thao tác ghi từ phía Client:
     ```javascript
     match /Users/{userId}/UserData/{docId} {
       allow read: if isOwner(userId);
       allow write: if false; // TUYỆT ĐỐI KHÓA GHI TỪ PHÍA CLIENT
     }
     match /{document=**} {
       allow write: if false;
     }
     ```
   - Bất kỳ câu lệnh `WriteBatch`, `SetAsync`, `UpdateAsync`, `DeleteAsync` nào từ Unity Client xuống Firestore Shard đều sẽ bị Firebase từ chối ngay lập tức với lỗi `PERMISSION_DENIED`.
   - **100% thao tác Ghi / Tạo mới / Cập nhật tài sản PHẢI chạy qua Cloud Function** bằng Firebase Admin SDK trên Server.

3. **SINGLETON CLIENT CHỈ ĐỂ HIỂN THỊ UI — LOGIC TÍNH TOÁN PHẢI ĐỌC FIRESTORE TỪ CLOUD FUNCTION**:
   - Toàn bộ Singleton và Cache ở Unity Client (`SystemConfigManager`, `PlayerDataManager`, `GachaBannerService`...) chỉ phục vụ **hiển thị giao diện (UI Preview / Read-only Display Cache)**, tuyệt đối **không** được coi là nguồn chân lý (Single Source of Truth) cho logic gameplay hay kinh tế. Người chơi có thể chỉnh sửa giá trị trong RAM/Cache trên máy họ bất kỳ lúc nào.
   - Khi thực hiện nghiệp vụ thật qua Cloud Function (`rollHeroGacha`, `claimBattleReward`, `saveUserFormation`, nâng cấp, dùng vật phẩm...), Client **chỉ được phép gửi mã định danh/ý định tối giản** (VD: `bannerId`, `rollCount`, `serverId`, `stageId`).
   - **BẮT BUỘC ở Cloud Function**: Server phải dùng Firebase Admin SDK **tự đọc lại cấu hình gốc từ Firestore** (VD: `(default)/GachaBanners`, `HeroConfigs`, `ItemConfigs`) và **kiểm tra chéo sở hữu thật** trong `Users/{uid}/UserData/...` trên `server-x` (kiểm tra tồn tại `HeroId` trong `Heroes`, số dư `Wallet`, số lượng `Inventory`, thời hạn `StartTime`/`EndTime` theo giờ Server) rồi tự tính toán/RNG và ghi kết quả. Tuyệt đối **CẤM** lấy tỷ lệ, giá tiền, pool tướng, chỉ số hay lực chiến từ `request.data` của Client gửi lên.

4. **KHÔNG LƯU THÔNG TIN QUẢN TRỊ NỘI BỘ TRONG DOCUMENT CÔNG KHAI (PUBLIC CONFIG)**:
   - Firestore Client SDK luôn tải toàn bộ Document (không lọc từng trường). Mọi Collection cho phép đọc công khai (`allow read: if true;` như `GachaBanners`, `HeroConfigs`, `ItemConfigs`, `GameInfo`, `GameConfig`) **chỉ được chứa dữ liệu phục vụ Client/UI**.
   - **CẤM** lưu email/tài khoản Admin hoặc Manager (`UpdatedBy`), key lưu trữ nội bộ hoặc metadata quản trị nhạy cảm trong các document public đó — dữ liệu audit nội bộ phải tách sang collection riêng được bảo vệ bằng quyền Admin/Manager (VD: `AdminAuditLogs`).

---

## 1. Quy Chuẩn Cấu Trúc Backend Cloud Functions (Clean Modular Architecture)

Backend Cloud Functions của dự án được tổ chức theo chuẩn Node.js CommonJS (ESLint Google style):

```
functions/
├── index.js                          # [BẮT BUỘC] File Entry Point chính khai báo tại package.json
├── package.json                      # "main": "index.js", Node.js 24
├── modules/                          # [BẮT BUỘC] Chia nhỏ Controller theo từng Domain nghiệp vụ
│   ├── user/userController.js        # Tài khoản, Hồ sơ, Khởi tạo tân thủ (getInitialUserData, saveUserProfile...)
│   ├── server/serverController.js    # Quản lý Database Shards, tạo server mới, cấp phát rules
│   ├── battle/battleController.js    # Thưởng trận đấu, đối soát gian lận
│   ├── gacha/gachaController.js      # Quay tướng gacha, trừ tài nguyên
│   ├── system/systemController.js    # Ping, Server Time
│   └── demo/demoController.js        # Kiểm thử
└── src/                              # [CẤM SỬ DỤNG] Thư mục template cũ, KHÔNG viết code TypeScript vào đây!
```

* **Quy tắc thêm Cloud Function mới**:
  1. Viết hàm Controller mới trong file module tương ứng thuộc thư mục `functions/modules/<feature>/<feature>Controller.js`.
  2. Require module và export function tại [`functions/index.js`](file:///d:/ValkyriaOfVerya/functions/index.js).
  3. **CẤM** tự ý tạo file trong `src/` hoặc thay đổi `package.json` sang TypeScript `tsc`. Dự án chạy Node.js CommonJS trực tiếp.
  4. Tuân thủ định dạng ESLint Google: Indent 2 spaces, độ dài dòng **tối đa 80 ký tự (`max-len: 80`)**. Chạy `npx eslint <file>` kiểm tra đạt 0 lỗi trước khi deploy.

---

## 2. Quy Chuẩn Phân Tầng Code Unity (Strict Layered Architecture)

Mọi code liên quan đến dữ liệu trong Unity Client phải tuân thủ nghiêm ngặt mô hình phân tầng:

```
[ Model ]  ──►  [ Repository ]  ──►  [ Service / Manager ]  ──►  [ Controller ]  ──►  [ View ]
(DTO/POCO)      (Firebase I/O)       (RAM State / Business)      (UI Flow / Logic)     (Display/VFX)
```

1. **Tầng Model (`Assets/Scripts/Model/`)**:
   - Chỉ chứa các class DTO / POCO thuần túy (`PlayerDocuments.cs`, `UserProfile.cs`, `UserHeroData.cs`...).
   - Hỗ trợ `[Serializable]`, `[FirestoreData]`, `[FirestoreProperty]` và hàm deserialize an toàn `FromDictionary()`.
   - **Tuyệt đối không chứa logic mạng hay gọi Firebase**.
   - **Quy tắc Tái Sử Dụng & Dùng Chung Model (Single Model Policy)**:
     - Trước khi tạo struct/class dữ liệu mới để lưu trữ hoặc up lên Firestore, **BẮT BUỘC** phải rà soát trong `Assets/Scripts/Model/` xem đã có class phù hợp chưa.
     - Nếu **ĐÃ CÓ**: Tái sử dụng và mở rộng trực tiếp class đó. CẤM tạo class DTO trùng lặp (ví dụ: đã có `UserHeroData` thì không được tạo thêm `PlayerHeroEntry`).
     - Dữ liệu lưu trữ nội bộ (RAM / Singleton như `PlayerDataManager`) và dữ liệu đồng bộ lên Firestore **BẮT BUỘC PHẢI DÙNG CHUNG MỘT CLASS DUY NHẤT**.

2. **Tầng Repository (`Assets/Scripts/Repository/`)**:
   - **Nơi DUY NHẤT** trong Unity Client được phép giao tiếp với Firebase SDK hoặc gọi Cloud Function.
   - Bắt buộc phải có Interface (`I*Repository`) và Singleton Instance (`*Repository.Instance`).
   - **Quy tắc Ghi**: Ủy thác Cloud Function thông qua `FirebaseFunctionsCaller.CallFunction(...)`. Không gọi `SetAsync`/`WriteBatch`.
   - **Quy tắc Đọc**: Đọc trực tiếp Firestore SDK qua `GetSnapshotAsync()` (để tối ưu chi phí và tốc độ).

3. **Tầng Service / State Manager (`Assets/Scripts/Service/`)**:
   - Quản lý logic nghiệp vụ và lưu giữ trạng thái trong RAM (`PlayerDataManager.Instance`, `PlayerSessionManager.Instance`).
   - **CẤM** Service gọi trực tiếp Firestore SDK thô (`FirebaseFirestore.DefaultInstance.Collection(...)`). Mọi dữ liệu phải lấy qua Repository.
   - Cung cấp Observer Events (`OnWalletUpdated`, `OnProfileUpdated`) để UI tự động cập nhật khi dữ liệu thay đổi.

4. **Tầng UI Controller & View (`Assets/Scripts/UI/`, `Assets/Scripts/View/`)**:
   - View thuần túy hiển thị dữ liệu và bắt sự kiện người dùng click, không chứa logic nghiệp vụ.
   - Controller tiếp nhận sự kiện từ View, gọi Service/Repository và điều hướng UI.

---

## 3. Quản Lý Role & Phân Quyền (RBAC)
- Toàn bộ quyền hạn (`player`, `manager`, `admin`) được quản lý trong hệ sinh thái Firebase.
- **Token Auth**: Sử dụng Firebase Custom Claims (`request.auth.token.role`) để phân quyền 0ms trong `firestore.rules` và Web Router.
- **Firestore Document**: Lưu trường `Role` trong `Users/{userId}` để quản trị viên có thể xem và chỉnh sửa trực tiếp trên Firebase Console Web.
- **Đồng bộ tự động**: Duy trì Trigger `onDocumentWritten("Users/{userId}")` trong Cloud Functions (`userController.js`) để tự động nạp Custom Claim ngay khi trường `Role` bị thay đổi trên Firestore.
- **Mặc định**: Mọi tài khoản tạo mới luôn có `Role = "player"`.

---

## 4. Cấu Trúc Dữ Liệu Người Chơi Hoàn Chỉnh (UserData Schema & Loading Flow)

Cấu trúc chuẩn tối ưu chi phí và phân tách rõ ràng giữa **Tài Khoản (Auth)** và **Dữ Liệu Game (In-Game Profile)**:

- **Root Collection (Database Default)**: `Users`
  - **Document ID**: `{userId}` (Firebase Auth UID)
  - `UserId`, `PlayerCode` (6 số ngắn tìm bạn bè), `Username`, `Email`, `Role`, `CreatedAt`, `LastLogin`, `LastServerId`, `ServerCharacters`.

- **Subcollection (Database Shards `server-x`)**: `Users/{userId}/UserData/` gồm đúng 6 Document:
  1. `Profile`: `InGameName`, `Level`, `Exp`, `AvatarId`, `FrameId`, `RenameCount`, `TotalCombatPower`.
  2. `Wallet`: `Gold`, `Gems`, `Energy`, `MaxEnergy`, `LastEnergyRecover`.
  3. `Heroes`: Kho tướng sở hữu dạng Map Dictionary theo `HeroId` (Tối ưu 100 tướng chỉ tốn đúng 1 lượt Read).
  4. `Formation`: Trận hình 3x3 (`ActiveTeamIndex`, `Team1: [{ HeroId, SlotIndex }]` với SlotIndex từ 0 đến 8).
  5. `Inventory`: Túi đồ vật phẩm xếp chồng (`ItemId: Count` như vé gacha, sách exp, đá nâng cấp).
  6. `Progress`: Tiến trình ải PVE (`MaxStage`, `StarsWon: { "1-1": 3, ... }`).

- **Luồng Tải Dữ Liệu Bảo Mật Tại LoadingScene**:
  1. Client gọi 1 Cloud Function duy nhất: `getInitialUserData({ serverId })`.
  2. Cloud Function (Server Admin SDK):
     - Xác thực `request.auth.uid`.
     - Cập nhật `LastServerId` vào database `(default)`.
     - Nếu là **Tân Thủ**: Server tự động khởi tạo 6 Document với gói tài nguyên tân thủ và ghi bằng Admin SDK.
  3. Client gọi `PlayerUserDataRepository.Instance.FetchAllUserDataDocuments` để đọc 6 Document từ Firestore Shard và nạp vào `PlayerDataManager.Instance`.
  4. Kích hoạt Real-time Listener cho `Wallet` và `Profile` để UI tự động cập nhật khi số dư thay đổi.
  5. Chuyển cảnh vào `LobbyScene`.

---

## 5. Kiến Trúc Đa Máy Chủ Master-Shard (Multi-Database Shards)

- **Database Trung Tâm `(default)` (Master DB)**:
  - `Users/{userId}`: Tài khoản toàn cầu, `PlayerCode`, `Username`, `Email`, `Role`, `LastServerId`, `ServerCharacters`.
  - `GameConfig/ServerList`: Danh sách server (`server-01`, `server-02`...), trạng thái (`Normal`, `Hot`, `Maintain`), cờ `IsNew`.
  - `GachaBanners/{seasonId}`, `HeroConfigs/`, `ItemConfigs/`: Cấu hình công khai phục vụ hiển thị UI Client (`allow read: if true;`, không chứa trường quản trị nhạy cảm như `UpdatedBy`).
  - `AdminAuditLogs/`: Lịch sử thao tác nội bộ của Quản trị viên (chỉ `isAdminOrManager()` đọc/ghi).
  - `GachaServerConfigs/`: Cấu hình RNG/Pity nội bộ phía Server (nếu tách riêng — khóa hoàn toàn Client đọc/ghi, chỉ Cloud Function Admin SDK truy cập).
  - `Analytics/`: Thống kê tổng hợp toàn hệ thống.

- **Database Máy Chủ Gameplay `server-x` (VD: `server-01`, `server-02` - Shard DBs)**:
  - Thế giới game độc lập 100%, kinh tế riêng, đua top riêng.
  - `Users/{userId}/UserData/`: 6 Document chuyên trách (`Profile`, `Wallet`, `Heroes`, `Formation`, `Inventory`, `Progress`).
  - `Leaderboards/`, `Guilds/`, `Mailbox/`: Bảng xếp hạng, bang hội và hòm thư riêng của Server đó.

---

## 6. Công Thức Tính Lực Chiến (Combat Power - CP)
Áp dụng phương pháp Trọng số tuyến tính (Weighted Linear) từ `HeroRuntimeStats`:
- **Chỉ số cơ bản**: $\text{HP} \times 0.2 + \text{ATK} \times 5.0 + \text{DEF} \times 3.0 + \text{Speed} \times 15.0$.
- **Bạo kích**: $\text{CritRate} \times 25.0 + \max(0, \text{CritDamage} - 100) \times 15.0$.
- **Thưởng**: $\text{StarLevel} \times 500 + \text{TotalSkillLevels} \times 200$.

---

## 7. Phân Tách Rules & Tự Động Hóa Tạo Server
- **2 File Rules riêng biệt**:
  - `firestore.rules`: Cho `(default)` - Bảo vệ thông tin tài khoản, GameConfig (chỉ admin sửa).
  - `firestore.server.rules`: Cho các `server-x` - Khóa toàn bộ ghi từ Client (chống hack), cho phép đọc Profile công khai, các tài sản khác chỉ chính chủ đọc.
- **Tự động hóa Web Admin**:
  - Khi Admin bấm tạo server mới trên Web Dashboard, Cloud Function gọi `FirestoreAdminClient.createDatabase` tạo database mới, dùng Firebase Rules API áp dụng `firestore.server.rules`, và ghi nhận vào `GameConfig/ServerList`.

---

## 8. Bảng Tự Kiểm Tra (Self-Check Checklist Trước Khi Viết Code)

Trước khi viết bất kỳ code nào liên quan đến dữ liệu người chơi, hãy tự hỏi:
- [ ] *Đã kiểm tra model trong `Assets/Scripts/Model/` chưa?* $\rightarrow$ **BẮT BUỘC tái sử dụng nếu đã có class phù hợp; dữ liệu lưu trữ RAM/Singleton và dữ liệu đồng bộ Firestore phải dùng chung 1 class duy nhất**.
- [ ] *Tính năng này có thay đổi, tăng giảm hoặc khởi tạo tài sản/vật phẩm không?* $\rightarrow$ **BẮT BUỘC viết Cloud Function trong `functions/modules/`**, CẤM viết ghi ở Unity Client.
- [ ] *Code Cloud Function có nằm trong `functions/modules/<feature>/` và được export ở `functions/index.js` không?* $\rightarrow$ **CẤM viết vào `src/`**.
- [ ] *Độ dài dòng của Cloud Function có dưới 80 ký tự và pass ESLint không?* $\rightarrow$ **Phải chạy `npx eslint` pass 0 lỗi**.
- [ ] *Tầng Unity Service có đang gọi raw Firestore không?* $\rightarrow$ **Bắt buộc phải đi qua Repository (`I*Repository`)**.
- [ ] *Client có gọi lệnh ghi nào xuống Firestore Shard không?* $\rightarrow$ **Client chỉ được phép Read-only (`GetSnapshotAsync`)**.
- [ ] *Cloud Function có tự đọc cấu hình gốc (`GachaBanners`, `HeroConfigs`, `ItemConfigs`) và kiểm tra chéo sở hữu (`UserData/Heroes`, `Wallet`, `Inventory`) trên Server không?* $\rightarrow$ **Tuyệt đối không dùng tỷ lệ, giá tiền, lực chiến hay kết quả do Singleton Client gửi lên**.
- [ ] *Document công khai (`allow read: if true;`) có bị lọt trường quản trị nội bộ như `UpdatedBy` (email Admin/Manager) không?* $\rightarrow$ **Phải tách sang `AdminAuditLogs` chỉ Admin/Manager đọc**.
