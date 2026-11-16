# TÀI LIỆU KIẾN TRÚC KỸ THUẬT FIREBASE
## DỰ ÁN: VALKYRIA OF VERYA
**Ngày cập nhật:** 29/10/2026  
**Kiến trúc:** Cloud Serverless Master-Shard Multi-Database (Google Cloud Firestore & Firebase Functions v2)

---

## MỤC LỤC
1. [Tổng Quan Kiến Trúc Đa Máy Chủ (Master-Shard)](#1-tổng-quan-kiến-trúc-đa-máy-chủ-master-shard)
2. [Cấu Trúc Chi Tiết Các Database](#2-cấu-trúc-chi-tiết-các-database)
   - 2.1. Database Trung Tâm `(default)` - Dữ Liệu Toàn Cầu
   - 2.2. Database Máy Chủ Gameplay `server-x` - Dữ Liệu Cục Bộ
3. [Công Thức Tính Lực Chiến (Combat Power - CP)](#3-công-thức-tính-lực-chiến-combat-power---cp)
4. [Luồng Chuyển Cảnh & Tải Dữ Liệu (Loading Flow)](#4-luồng-chuyển-cảnh--tải-dữ-liệu-loading-flow)
5. [Quy Tắc Bảo Mật (Firestore Security Rules)](#5-quy-tắc-bảo-mật-firestore-security-rules)
6. [Tự Động Hóa Tạo Server Mới (Web Admin Dashboard)](#6-tự-động-hóa-tạo-server-mới-web-admin-dashboard)
7. [Hạn Mức & Tối Ưu Chi Phí Firebase](#7-hạn-mức--tối-ưu-chi-phí-firebase)

---

## 1. TỔNG QUAN KIẾN TRÚC ĐA MÁY CHỦ (MASTER-SHARD)

Dự án áp dụng mô hình **Cổng Dịch Vụ Tập Trung (Centralized API Gateway) điều phối Nhiều Vùng Dữ Liệu (Multi-Database Shards)**:

```
                                  [ UNITY CLIENT ]
                                         │
                   ┌─────────────────────┴─────────────────────┐
                   ▼                                           ▼
          [ Auth & Server Select ]                      [ In-Game Gameplay ]
                   │                                           │
                   ▼                                           ▼
       Cloud Function: userController              Cloud Function: gameController
                   │                                           │
                   ▼                                           ▼
   🗄️ Database: "(default)"                     🗄️ Database Shards: "server-01", "server-02"...
   (Tài khoản, Auth, GameConfig)               (Profile, Heroes, Wallet, Formation...)
```

* **Database `(default)` (Master)**: Quản lý danh tính tài khoản toàn cầu, phân quyền Admin/Player và ghi nhớ Server gần nhất người chơi truy cập.
* **Database `server-01`, `server-02`... (Shards)**: Mỗi server là một thế giới game riêng biệt, độc lập 100%, có kinh tế, bảng xếp hạng và tiến trình nhân vật riêng.

---

## 2. CẤU TRÚC CHI TIẾT CÁC DATABASE

### 2.1. Database Trung Tâm `(default)` - Dữ Liệu Toàn Cầu

#### Collection `Users`
Mỗi Document có ID chính là `userId` (Firebase Auth UID):
```json
// Path: Users/{userId}
{
  "UserId": "OBMi8KerObRwqH88PH3RCq8pYqi2",
  "PlayerCode": 100234,                       // UID số ngắn (6 chữ số) để tìm bạn bè
  "Username": "Guest3",                       // Tên đăng nhập tài khoản
  "Email": "player@gmail.com",
  "Role": "player",                           // "player" | "manager" | "admin"
  "LastServerId": "server-01",                // ID server đăng nhập lần cuối
  "CreatedAt": "2026-10-28T05:07:16.784Z",
  "LastLogin": "2026-10-29T21:47:24.000Z",
  "ServerCharacters": {                       // Tóm tắt nhân vật ở các server
    "server-01": { "Name": "Valkyrie", "Level": 50, "AvatarId": "avatar_01" },
    "server-02": { "Name": "Tân Thủ",  "Level": 5,  "AvatarId": "avatar_02" }
  }
}
```

#### Collection `GameConfig`
```json
// Path: GameConfig/ServerList
{
  "server-01": {
    "Name": "S1 - Asgard",
    "DatabaseLocation": "asia-southeast1",
    "Status": "Normal",                       // "Normal" | "Hot" | "Maintain"
    "IsNew": false,
    "CreatedAt": "2026-10-01T00:00:00.000Z"
  },
  "server-02": {
    "Name": "S2 - Midgard",
    "DatabaseLocation": "asia-southeast1",
    "Status": "Hot",
    "IsNew": true,
    "CreatedAt": "2026-10-29T23:00:00.000Z"
  }
}
```

---

### 2.2. Database Máy Chủ Gameplay `server-x` (VD: `server-01`)

Áp dụng cấu trúc **Subcollection `UserData`** gồm đúng 6 Document chuyên trách:

```
server-01
  └── Users/
        └── {userId}/
              └── UserData/
                    ├── Profile      [Tên hiển thị, Cấp độ, Avatar]
                    ├── Wallet       [Vàng, Đá quý, Thể lực]
                    ├── Heroes       [Toàn bộ kho tướng sở hữu]
                    ├── Formation    [Trận hình bàn cờ 3x3]
                    ├── Inventory    [Túi đồ vật phẩm xếp chồng]
                    └── Progress     [Tiến trình vượt ải PVE]
```

#### 📄 1. `UserData/Profile` (Nhân vật trong game)
```json
{
  "InGameName": "✨ Valkyria ✨",
  "Level": 15,
  "Exp": 450,
  "AvatarId": "avatar_hitomi_01",
  "FrameId": "frame_silver_01",
  "RenameCount": 0
}
```

#### 📄 2. `UserData/Wallet` (Tiền tệ & Thể lực)
```json
{
  "Gold": 50000,
  "Gems": 1200,
  "Energy": 95,
  "MaxEnergy": 120,
  "LastEnergyRecover": 1730214000
}
```

#### 📄 3. `UserData/Heroes` (Kho tướng - Tối ưu 1 Lượt Read duy nhất)
```json
{
  "hero_hitomi": { "Level": 35, "Star": 3, "Exp": 1200, "SkillLvs": [3, 2, 1] },
  "hero_mika":   { "Level": 30, "Star": 2, "Exp": 450,  "SkillLvs": [2, 1, 1] }
}
```

#### 📄 4. `UserData/Formation` (Trận hình bàn cờ 3x3)
```json
{
  "ActiveTeamIndex": 1,
  "Team1": [
    { "HeroId": "hero_hitomi", "SlotIndex": 4 },
    { "HeroId": "hero_mika",   "SlotIndex": 1 }
  ],
  "Team2": []
}
```

#### 📄 5. `UserData/Inventory` (Vật phẩm xếp chồng)
```json
{
  "item_exp_book_small": 50,
  "item_exp_book_large": 10,
  "ticket_gacha_standard": 10
}
```

#### 📄 6. `UserData/Progress` (Tiến trình ải PVE)
```json
{
  "MaxStage": "1-5",
  "StarsWon": {
    "1-1": 3, "1-2": 3, "1-3": 2, "1-4": 3, "1-5": 1
  }
}
```

---

## 3. CÔNG THỨC TÍNH LỰC CHIẾN (COMBAT POWER - CP)

Áp dụng phương pháp **Trọng số tuyến tính (Weighted Linear)** dựa trên chỉ số thực tế trong `HeroRuntimeStats`:

| Chỉ Số | Trọng Số Quy Đổi (Weight) | Giải Thích |
| :--- | :---: | :--- |
| **Max HP** | $\times 0.2$ | Máu có giá trị số lớn, 10.000 HP = 2.000 CP |
| **ATK** | $\times 5.0$ | Sát thương cơ bản |
| **DEF** | $\times 3.0$ | Giảm sát thương nhận vào |
| **Speed** | $\times 15.0$ | Quyết định thứ tự đi lượt trong Turn-Based |
| **Crit Rate** | $\times 25.0$ | Tính theo % (VD: 20% = 500 CP) |
| **Crit Damage** | $\times 15.0$ | Tính trên phần chênh lệch vượt 100% |
| **Sao (Star)** | $+ 500$ / sao | Thưởng mốc nâng sao |
| **Tổng Skill Lv** | $+ 200$ / level | Thưởng cấp độ kỹ năng |

$$\text{Hero CP} = (\text{HP} \times 0.2) + (\text{ATK} \times 5) + (\text{DEF} \times 3) + (\text{SPD} \times 15) + (\text{CritRate} \times 25) + ((\text{CritDmg} - 100) \times 15) + (\text{Star} \times 500) + (\text{SkillSum} \times 200)$$

---

## 4. LUỒNG CHUYỂN CẢNH & TẢI DỮ LIỆU (LOADING FLOW)

```
[LoginScene] ──(1. Login Auth)──► Đọc Users/{userId} tại (default)
                                        │
                                        ├─► Lấy LastServerId: "server-01"
                                        └─► Hiển thị nút: [Vào Game: S1 - Asgard]
                                        │
[LoadingScene] ◄──(2. Bấm Vào Game)─────┘
      │
      └──► Gọi Cloud Function: getInitialUserData({ serverId: "server-01" })
                 │
                 ├─► 1. Ghi nhận LastServerId mới vào (default)
                 ├─► 2. Kết nối database "server-01"
                 ├─► 3. Đọc 6 Document trong UserData
                 └─► 4. Trả về 1 gói JSON duy nhất cho Unity
      │
[LobbyScene] ◄─── Nạp dữ liệu vào các Service Client và mở sảnh chính!
```

* **Tổng chi phí đọc:** Đúng **7 lượt Read** cho một lần đăng nhập hoàn chỉnh.

---

## 5. QUY TẮC BẢO MẬT (FIRESTORE SECURITY RULES)

Dự án tách biệt thành **2 file rules riêng biệt**:

### 1. `firestore.rules` (Dành cho Database `default`):
```javascript
rules_version = '2';
service cloud.firestore {
  match /databases/{database}/documents {
    // Chỉ Admin mới được chỉnh sửa ServerList
    match /GameConfig/{document} {
      allow read: if true;
      allow write: if request.auth.token.role == 'admin';
    }
    // Người dùng chỉ đọc được tài khoản của chính mình
    match /Users/{userId} {
      allow read: if request.auth != null && request.auth.uid == userId;
      allow write: if false; // Toàn bộ ghi qua Cloud Function
    }
  }
}
```

### 2. `firestore.server.rules` (Dành cho các Database `server-x`):
```javascript
rules_version = '2';
service cloud.firestore {
  match /databases/{database}/documents {
    // Cho phép xem Profile công khai để làm Bảng Xếp Hạng, PvP
    match /Users/{userId}/UserData/Profile {
      allow read: if request.auth != null;
    }
    // Các dữ liệu tài sản, tướng chỉ chính chủ mới đọc được
    match /Users/{userId}/UserData/{docId} {
      allow read: if request.auth != null && request.auth.uid == userId;
    }
    // TUYỆT ĐỐI KHÓA GHI TỪ CLIENT (Chống hack game)
    match /{document=**} {
      allow write: if false; // Bắt buộc ghi qua Cloud Function
    }
  }
}
```

---

## 6. TỰ ĐỘNG HÓA TẠO SERVER MỚI (WEB ADMIN DASHBOARD)

Khi Admin nhấn nút **"Tạo Server Mới"** trên Web Dashboard, Cloud Function thực thi quy trình 3 bước tự động:

1. **Khởi tạo Database vật lý:** Gọi `FirestoreAdminClient.createDatabase({ databaseId: serverId, locationId: "asia-southeast1" })`.
2. **Kích hoạt Rules:** Gọi Firebase Rules API để Release file `firestore.server.rules` cho database mới.
3. **Cập nhật danh sách máy chủ:** Ghi thông tin server mới vào `GameConfig/ServerList` tại database `(default)`.

Client Unity đang lắng nghe `GameConfig/ServerList` sẽ **lập tức hiển thị Server mới** cho toàn bộ người chơi mà không cần cập nhật App.

---

## 7. HẠN MỨC & TỐI ƯU CHI PHÍ FIREBASE

* **Hạn mức miễn phí hàng ngày:** 50.000 lượt Read / ngày cho toàn dự án.
* Với chi phí **7 lượt Read / lần đăng nhập**, hệ thống đáp ứng hơn **7.000 lượt đăng nhập / ngày hoàn toàn 0 ĐỒNG**.
* Khi vượt hạn mức miễn phí: Chi phí là **$0.06 cho mỗi 100.000 lượt Read** (~1.500 VNĐ / 100.000 lượt đọc).
* **Chia nhiều server KHÔNG làm tăng thêm chi phí đọc**, vì người chơi ở server nào chỉ đọc đúng dữ liệu ở server đó.
