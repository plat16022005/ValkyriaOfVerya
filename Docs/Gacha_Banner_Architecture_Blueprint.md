# TÀI LIỆU KIẾN TRÚC & ĐẶC TẢ HỆ THỐNG BANNER GACHA
## DỰ ÁN: VALKYRIA OF VERYA
**Ngày cập nhật:** 14/11/2026  
**Phạm vi:** Web Admin (`VoVWeb`) · Cloud Functions (`asia-southeast1`) · Firestore (`(default)` & `server-x`) · Cloudflare R2 · Unity Client

> Tài liệu này được thiết kế làm **nguồn đặc tả chuẩn duy nhất (Blueprint)** để triển khai đồng bộ hệ thống Banner Gacha theo đúng kiến trúc **Master-Shard** của dự án trong [`Docs/Firebase_Architecture_Blueprint.md`](Firebase_Architecture_Blueprint.md).

---

## MỤC LỤC
1. [Kiến Trúc Tổng Quan & Luồng Dữ Liệu](#1-kiến-trúc-tổng-quan--luồng-dữ-liệu)
2. [Database Master `(default)`: Collection `GachaBanners`](#2-database-master-default-collection-gachabanners)
3. [TypeScript Schema Chuẩn Cho Web Admin (`VoVWeb`)](#3-typescript-schema-chuẩn-cho-web-admin-vovweb)
4. [Ví Dụ JSON Đầy Đủ (`GachaBanners/season_01`)](#4-ví-dụ-json-đầy-đủ-gachabannersseason_01)
5. [Tích Hợp Hình Ảnh Trên Cloudflare R2](#5-tích-hợp-hình-ảnh-trên-cloudflare-r2)
6. [Database Shard `server-x`: Dữ Liệu Người Chơi & Lịch Sử](#6-database-shard-server-x-dữ-liệu-người-chơi--lịch-sử)
7. [Firestore Security Rules Cần Bổ Sung](#7-firestore-security-rules-cần-bổ-sung)
8. [Đặc Tả Chức Năng & Validation Cho Web Admin (`VoVWeb`)](#8-đặc-tả-chức-năng--validation-cho-web-admin-vovweb)
9. [Tóm Tắt Luồng Backend & Unity (Giai Đoạn Sau Web)](#9-tóm-tắt-luồng-backend--unity-giai-đoạn-sau-web)

---

## 1. KIẾN TRÚC TỔNG QUAN & LUỒNG DỮ LIỆU

```text
┌───────────────────────────┐
│    WEB ADMIN (VoVWeb)     │
│  Tạo/sửa Mùa & Banner     │
└──────┬──────────────┬─────┘
       │ 1. Upload    │ 2. Lưu cấu hình + R2 URL/Key
       │ ảnh PNG/JPG  │    & ghi Audit Logs
       ▼              ▼
┌──────────────┐   ┌──────────────────────────────────────────┐
│ Cloudflare R2│   │ Firestore Master "(default)"             │
│ Banner Images│   │ - GachaBanners/{seasonId}                │
└──────┬───────┘   │ - HeroConfigs / ItemConfigs (Tham chiếu) │
       │           └──────────────┬───────────────┬───────────┘
       │                          │               │
       │ 3. Tải ảnh               │ 4. Read Only  │ 5. Đọc cấu hình
       │    & Cache               │               │    Banner khi quay
       ▼                          ▼               ▼
┌─────────────────────────────────┐      ┌──────────────────────────────┐
│          UNITY CLIENT           │─────▶│ Cloud Functions (v2 onCall)  │
│ - Loading/Lobby đọc GachaBanners│ Gọi  │ rollHeroGacha                │
│ - Đọc UserData/GachaState       │ quay │ - Check hạn mở & chi phí     │
│ - Không bao giờ tự tính RNG/ghi │      │ - RNG + Soft/Hard Pity 50/50 │
└─────────────────────────────────┘      └──────────────┬───────────────┘
                                                        │ 6. Transaction
                                                        ▼
                                         ┌──────────────────────────────┐
                                         │ Firestore Shard "server-x"   │
                                         │ - UserData/Wallet (Gems)     │
                                         │ - UserData/Inventory (Vé/Quà)│
                                         │ - UserData/Heroes (Tướng)    │
                                         │ - UserData/GachaState (Pity) │
                                         │ - GachaHistory/{logId}       │
                                         └──────────────────────────────┘
```

### Nguyên tắc bắt buộc của dự án
1. **Zero-Trust Client:** Toàn bộ RNG, kiểm tra thời hạn mở banner, trừ vé/Gems, tính Pity, cộng tướng mới hoặc quà trùng **100% chạy qua Cloud Function Transaction** trên Server.
2. **Tách biệt Master & Shard:** Cấu hình Banner dùng chung toàn server nằm trên Master `(default)`; số lượt Pity và lịch sử quay của người chơi tách riêng theo từng Shard `server-x`.
3. **Đồng bộ dữ liệu tham chiếu:** Banner chỉ lưu `HeroId` (tham chiếu `HeroConfigs`) và `ItemId` (tham chiếu `ItemConfigs`), không nhân bản chỉ số tướng hay mô tả vật phẩm vào banner.

---

## 2. DATABASE MASTER `(default)`: COLLECTION `GachaBanners`

Mỗi Document trong `GachaBanners/{seasonId}` đại diện cho **1 Mùa / Đợt phát hành Banner** (ví dụ: `season_01`, `season_02`). Bên trong chứa trường `Banners` dạng **Map (`BannerId -> GachaBannerConfig`)** để chứa toàn bộ các banner thuộc mùa đó (hỗ trợ 1–3+ banner Limited + 1 banner Standard/Novice).

### 2.1. Cấu trúc cấp Season Document (`GachaBanners/{seasonId}`)

| Trường | Kiểu dữ liệu | Mô tả |
| :--- | :--- | :--- |
| `SeasonId` | `string` | Mã định danh mùa, trùng với Document ID (VD: `"season_01"`). |
| `SeasonName` | `string` | Tên mùa hiển thị trên Web Admin (VD: `"Mùa 1: Khởi Nguyên Valkyria"`). |
| `Version` | `number (int)` | Phiên bản chỉnh sửa, tăng `+1` mỗi lần Admin cập nhật. |
| `IsActive` | `boolean` | Mùa đang phát hành cho Game Client (`true` chỉ nên bật ở 1 mùa tại cùng thời điểm). |
| `StartTime` | `string (ISO-8601 UTC)` | Thời điểm bắt đầu mùa (VD: `"2026-11-14T00:00:00Z"`). |
| `EndTime` | `string (ISO-8601 UTC)` | Thời điểm kết thúc mùa (VD: `"2026-12-01T23:59:59Z"`). |
| `LastUpdated` | `string (ISO-8601 UTC)` | Thời gian cập nhật gần nhất (đồng bộ chuẩn `ServerConfigData`). |
| `UpdatedBy` | `string` | Email hoặc UID Admin cập nhật gần nhất (đồng bộ chuẩn `ServerConfigData`). |
| `Banners` | `Map<string, BannerConfig>` | Danh sách các banner trong mùa, key là `BannerId`. |

### 2.2. Cấu trúc cấp Banner Con (`Banners.<BannerId>`)

| Nhóm | Trường | Kiểu | Mô tả |
| :--- | :--- | :--- | :--- |
| **Định danh & UI** | `BannerId` | `string` | Mã banner duy nhất trong mùa, trùng với key trong Map `Banners`. |
| | `Title` | `string` | Tên hiển thị lớn của banner. |
| | `Subtitle` | `string` | Mô tả ngắn dưới tiêu đề. |
| | `Description` | `string` | Nội dung chi tiết thể lệ hiển thị trong popup thông tin `[?]`. |
| | `BannerType` | `string` | `"limited"` \| `"standard"` \| `"novice"`. |
| | `SortOrder` | `number` | Thứ tự hiển thị tab banner trên UI Unity (tăng dần). |
| **Hình ảnh R2** | `BannerImageUrl` | `string` | Public URL ảnh nền banner trên Cloudflare R2 (`.png` / `.jpg`). |
| | `BannerImageKey` | `string` | Object Key trong Bucket R2 để Web xóa/thay thế file cũ. |
| | `BannerTabImageUrl` | `string` | *(Tùy chọn)* Public URL ảnh nút tab nhỏ trên R2. |
| | `BannerTabImageKey` | `string` | *(Tùy chọn)* Object Key của ảnh tab trên R2. |
| | `BannerArtKey` | `string` | *(Tùy chọn)* Key ảnh fallback đóng gói sẵn trong Unity nếu lỗi mạng. |
| **Lịch & Giới hạn** | `IsActive` | `boolean` | Bật/tắt riêng banner này mà không ảnh hưởng banner khác trong mùa. |
| | `StartTime` | `string \| null` | Thời gian mở riêng banner (`null` = mở vĩnh viễn, VD: banner thường). |
| | `EndTime` | `string \| null` | Thời gian đóng riêng banner (`null` = mở vĩnh viễn). |
| | `MaxTotalRolls` | `number` | Giới hạn tổng số lượt quay mỗi tài khoản (`0` = không giới hạn; VD `50` cho `novice`). |
| **Chi phí (`Cost`)** | `TicketItemId` | `string` | Mã vật phẩm vé trong `ItemConfigs` & `UserData/Inventory` (hiện có: `item_04`, `item_05`). |
| | `TicketPerRoll` | `number` | Số vé tiêu hao cho 1 lượt (mặc định `1`). |
| | `AllowGemFallback` | `boolean` | Cho phép trừ `Gems` trong `UserData/Wallet` khi không đủ vé hay không. |
| | `GemCostPerRoll` | `number` | Số `Gems` thay thế 1 vé (VD: `160`; đặt `0` nếu không cho dùng Gems). |
| | `MultiRollCount` | `number` | Số lượt của nút quay nhiều (mặc định `10`). |
| **Bảo hiểm (`Pity`)** | `SharedPityGroup` | `string` | Mã nhóm dùng chung Pity (VD: `"limited_hero"`, `"standard_hero"`). |
| | `SoftPityStart` | `number` | Mốc bắt đầu tăng dần tỷ lệ nổ SSR/UR (VD: `70`; `0` nếu tắt). |
| | `SoftPityStepRate` | `number` | Tỷ lệ cộng thêm mỗi lượt từ mốc `SoftPityStart` (VD: `0.05`). |
| | `HardPityCount` | `number` | Mốc tối đa chắc chắn ra SSR/UR (VD: `90`; `0` nếu tắt). |
| | `GuaranteedSrEvery` | `number` | Đảm bảo ít nhất 1 tướng SR+ mỗi N lượt (VD: `10`). |
| | `EnableRateUpGuarantee` | `boolean` | Bật cơ chế bảo hiểm 50/50 lệch banner -> lần sau 100% trúng Rate-Up. |
| | `RateUpWinChance` | `number` | Tỷ lệ trúng tướng Rate-Up khi nổ SSR/UR (VD: `0.5` = 50%). |
| **Tỷ lệ & Pool** | `RarityRates` | `Map` | Tỷ lệ cơ bản cho 4 bậc `UR`, `SSR`, `SR`, `R` (tổng bắt buộc `= 1.0`). |
| | `RateUpHeroIds` | `string[]` | Danh sách `HeroId` tiêu điểm của banner. |
| | `Pool` | `Map` | Danh sách `{ HeroId, Weight }` cho từng bậc `UR`, `SSR`, `SR`, `R`. |
| **Quà trùng** | `DuplicateConversion` | `Map` | Quy đổi khi quay ra tướng đã sở hữu trong `UserData/Heroes`, tách theo bậc `UR`, `SSR`, `SR`, `R`. |

---

## 3. TYPESCRIPT SCHEMA CHUẨN CHO WEB ADMIN (`VoVWeb`)

```ts
export type BannerType = "limited" | "standard" | "novice";
export type HeroRarityKey = "UR" | "SSR" | "SR" | "R";

export interface GachaCostConfig {
  TicketItemId: string;
  TicketPerRoll: number;
  AllowGemFallback: boolean;
  GemCostPerRoll: number;
  MultiRollCount: number;
}

export interface GachaPityConfig {
  SharedPityGroup: string;
  SoftPityStart: number;
  SoftPityStepRate: number;
  HardPityCount: number;
  GuaranteedSrEvery: number;
  EnableRateUpGuarantee: boolean;
  RateUpWinChance: number;
}

export interface GachaPoolEntry {
  HeroId: string;
  Weight: number;
}

export interface GachaDuplicateRule {
  ShardAmount: number;
  BonusItemId: string;
  BonusQty: number;
}

export interface GachaBannerConfig {
  BannerId: string;
  Title: string;
  Subtitle: string;
  Description: string;
  BannerType: BannerType;
  SortOrder: number;

  // Ảnh lưu trên Cloudflare R2
  BannerImageUrl: string;
  BannerImageKey: string;
  BannerTabImageUrl?: string;
  BannerTabImageKey?: string;
  BannerArtKey?: string;

  // Trạng thái & thời gian mở
  IsActive: boolean;
  StartTime: string | null;
  EndTime: string | null;
  MaxTotalRolls: number;

  // Cấu hình quay & tỷ lệ
  Cost: GachaCostConfig;
  Pity: GachaPityConfig;
  RarityRates: Record<HeroRarityKey, number>;
  RateUpHeroIds: string[];
  Pool: Record<HeroRarityKey, GachaPoolEntry[]>;
  DuplicateConversion: Record<HeroRarityKey, GachaDuplicateRule>;
}

export interface GachaSeasonDocument {
  SeasonId: string;
  SeasonName: string;
  Version: number;
  IsActive: boolean;
  StartTime: string;
  EndTime: string;
  LastUpdated: string;
  UpdatedBy: string;
  Banners: Record<string, GachaBannerConfig>;
}
```

---

## 4. VÍ DỤ JSON ĐẦY ĐỦ (`GachaBanners/season_01`)

Ví dụ dưới đây dùng đúng các ID Tướng (`hero_*`) và Vật phẩm (`item_01`..`item_05`) hiện có trong dự án:

```json
{
  "SeasonId": "season_01",
  "SeasonName": "Mùa 1: Khởi Nguyên Valkyria",
  "Version": 1,
  "IsActive": true,
  "StartTime": "2026-11-14T00:00:00Z",
  "EndTime": "2026-12-01T23:59:59Z",
  "LastUpdated": "2026-11-14T08:00:00Z",
  "UpdatedBy": "admin@valkyria.game",
  "Banners": {
    "banner_s01_limited_hitomi": {
      "BannerId": "banner_s01_limited_hitomi",
      "Title": "Ánh Sáng Valkyria",
      "Subtitle": "Tăng tỷ lệ triệu hồi Hitomi (SSR)",
      "Description": "Mỗi 10 lượt đảm bảo ít nhất 1 tướng SR trở lên. Tối đa 90 lượt chắc chắn nhận tướng SSR; nếu lệch banner, lần SSR kế tiếp 100% là Hitomi.",
      "BannerType": "limited",
      "SortOrder": 1,
      "BannerImageUrl": "https://cdn.valkyria.game/banners/season_01/banner_s01_limited_hitomi_1763107200.png",
      "BannerImageKey": "banners/season_01/banner_s01_limited_hitomi_1763107200.png",
      "BannerTabImageUrl": "https://cdn.valkyria.game/banners/season_01/banner_s01_limited_hitomi_tab_1763107200.png",
      "BannerTabImageKey": "banners/season_01/banner_s01_limited_hitomi_tab_1763107200.png",
      "BannerArtKey": "banner_bg_hitomi",
      "IsActive": true,
      "StartTime": "2026-11-14T00:00:00Z",
      "EndTime": "2026-12-01T23:59:59Z",
      "MaxTotalRolls": 0,
      "Cost": {
        "TicketItemId": "item_05",
        "TicketPerRoll": 1,
        "AllowGemFallback": true,
        "GemCostPerRoll": 160,
        "MultiRollCount": 10
      },
      "Pity": {
        "SharedPityGroup": "limited_hero",
        "SoftPityStart": 70,
        "SoftPityStepRate": 0.05,
        "HardPityCount": 90,
        "GuaranteedSrEvery": 10,
        "EnableRateUpGuarantee": true,
        "RateUpWinChance": 0.5
      },
      "RarityRates": {
        "UR": 0.0,
        "SSR": 0.02,
        "SR": 0.18,
        "R": 0.8
      },
      "RateUpHeroIds": [
        "hero_hitomi"
      ],
      "Pool": {
        "UR": [],
        "SSR": [
          { "HeroId": "hero_hitomi", "Weight": 100 },
          { "HeroId": "hero_setsuna", "Weight": 100 },
          { "HeroId": "hero_yuuha", "Weight": 100 }
        ],
        "SR": [
          { "HeroId": "hero_ayu", "Weight": 100 },
          { "HeroId": "hero_yuki", "Weight": 100 },
          { "HeroId": "hero_mika", "Weight": 100 }
        ],
        "R": [
          { "HeroId": "hero_irina", "Weight": 100 },
          { "HeroId": "hero_neve", "Weight": 100 }
        ]
      },
      "DuplicateConversion": {
        "UR": { "ShardAmount": 75, "BonusItemId": "item_03", "BonusQty": 5 },
        "SSR": { "ShardAmount": 50, "BonusItemId": "item_03", "BonusQty": 3 },
        "SR": { "ShardAmount": 25, "BonusItemId": "item_02", "BonusQty": 2 },
        "R": { "ShardAmount": 15, "BonusItemId": "item_01", "BonusQty": 2 }
      }
    },

    "banner_s01_limited_setsuna": {
      "BannerId": "banner_s01_limited_setsuna",
      "Title": "Lưỡi Kiếm Bóng Đêm",
      "Subtitle": "Tăng tỷ lệ triệu hồi Setsuna (SSR)",
      "Description": "Dùng chung mốc bảo hiểm với các banner Giới Hạn khác trong mùa.",
      "BannerType": "limited",
      "SortOrder": 2,
      "BannerImageUrl": "https://cdn.valkyria.game/banners/season_01/banner_s01_limited_setsuna_1763107200.png",
      "BannerImageKey": "banners/season_01/banner_s01_limited_setsuna_1763107200.png",
      "BannerTabImageUrl": "https://cdn.valkyria.game/banners/season_01/banner_s01_limited_setsuna_tab_1763107200.png",
      "BannerTabImageKey": "banners/season_01/banner_s01_limited_setsuna_tab_1763107200.png",
      "BannerArtKey": "banner_bg_setsuna",
      "IsActive": true,
      "StartTime": "2026-11-14T00:00:00Z",
      "EndTime": "2026-12-01T23:59:59Z",
      "MaxTotalRolls": 0,
      "Cost": {
        "TicketItemId": "item_05",
        "TicketPerRoll": 1,
        "AllowGemFallback": true,
        "GemCostPerRoll": 160,
        "MultiRollCount": 10
      },
      "Pity": {
        "SharedPityGroup": "limited_hero",
        "SoftPityStart": 70,
        "SoftPityStepRate": 0.05,
        "HardPityCount": 90,
        "GuaranteedSrEvery": 10,
        "EnableRateUpGuarantee": true,
        "RateUpWinChance": 0.5
      },
      "RarityRates": {
        "UR": 0.0,
        "SSR": 0.02,
        "SR": 0.18,
        "R": 0.8
      },
      "RateUpHeroIds": [
        "hero_setsuna"
      ],
      "Pool": {
        "UR": [],
        "SSR": [
          { "HeroId": "hero_setsuna", "Weight": 100 },
          { "HeroId": "hero_hitomi", "Weight": 100 },
          { "HeroId": "hero_yuuha", "Weight": 100 }
        ],
        "SR": [
          { "HeroId": "hero_ayu", "Weight": 100 },
          { "HeroId": "hero_yuki", "Weight": 100 },
          { "HeroId": "hero_mika", "Weight": 100 }
        ],
        "R": [
          { "HeroId": "hero_irina", "Weight": 100 },
          { "HeroId": "hero_neve", "Weight": 100 }
        ]
      },
      "DuplicateConversion": {
        "UR": { "ShardAmount": 75, "BonusItemId": "item_03", "BonusQty": 5 },
        "SSR": { "ShardAmount": 50, "BonusItemId": "item_03", "BonusQty": 3 },
        "SR": { "ShardAmount": 25, "BonusItemId": "item_02", "BonusQty": 2 },
        "R": { "ShardAmount": 15, "BonusItemId": "item_01", "BonusQty": 2 }
      }
    },

    "banner_standard": {
      "BannerId": "banner_standard",
      "Title": "Triệu Hồi Thường",
      "Subtitle": "Banner cơ bản mở vĩnh viễn",
      "Description": "Sử dụng Lỗi cộng hưởng sơ cấp để triệu hồi các Valkyria cơ bản.",
      "BannerType": "standard",
      "SortOrder": 99,
      "BannerImageUrl": "https://cdn.valkyria.game/banners/common/banner_standard_1763107200.jpg",
      "BannerImageKey": "banners/common/banner_standard_1763107200.jpg",
      "BannerTabImageUrl": "https://cdn.valkyria.game/banners/common/banner_standard_tab_1763107200.png",
      "BannerTabImageKey": "banners/common/banner_standard_tab_1763107200.png",
      "BannerArtKey": "banner_bg_standard",
      "IsActive": true,
      "StartTime": null,
      "EndTime": null,
      "MaxTotalRolls": 0,
      "Cost": {
        "TicketItemId": "item_04",
        "TicketPerRoll": 1,
        "AllowGemFallback": false,
        "GemCostPerRoll": 0,
        "MultiRollCount": 10
      },
      "Pity": {
        "SharedPityGroup": "standard_hero",
        "SoftPityStart": 70,
        "SoftPityStepRate": 0.05,
        "HardPityCount": 90,
        "GuaranteedSrEvery": 10,
        "EnableRateUpGuarantee": false,
        "RateUpWinChance": 0.0
      },
      "RarityRates": {
        "UR": 0.0,
        "SSR": 0.015,
        "SR": 0.185,
        "R": 0.8
      },
      "RateUpHeroIds": [],
      "Pool": {
        "UR": [],
        "SSR": [
          { "HeroId": "hero_setsuna", "Weight": 100 },
          { "HeroId": "hero_yuuha", "Weight": 100 }
        ],
        "SR": [
          { "HeroId": "hero_ayu", "Weight": 100 },
          { "HeroId": "hero_yuki", "Weight": 100 },
          { "HeroId": "hero_mika", "Weight": 100 }
        ],
        "R": [
          { "HeroId": "hero_irina", "Weight": 100 },
          { "HeroId": "hero_neve", "Weight": 100 }
        ]
      },
      "DuplicateConversion": {
        "UR": { "ShardAmount": 75, "BonusItemId": "item_03", "BonusQty": 5 },
        "SSR": { "ShardAmount": 50, "BonusItemId": "item_03", "BonusQty": 3 },
        "SR": { "ShardAmount": 25, "BonusItemId": "item_02", "BonusQty": 2 },
        "R": { "ShardAmount": 15, "BonusItemId": "item_01", "BonusQty": 2 }
      }
    }
  }
}
```

---

## 5. TÍCH HỢP HÌNH ẢNH TRÊN CLOUDFLARE R2

### 5.1. Quy chuẩn Object Key & Cache Busting
* **Đường dẫn khuyến nghị trên Bucket R2:**
  * Ảnh nền lớn: `banners/{seasonId}/{bannerId}_{timestamp}.{png|jpg}`
  * Ảnh tab nhỏ: `banners/{seasonId}/{bannerId}_tab_{timestamp}.{png|jpg}`
* **Lý do gắn `{timestamp}` vào tên file:** Mỗi lần Admin upload thay ảnh mới, `BannerImageUrl` sẽ là URL mới hoàn toàn, giúp Cloudflare CDN và cache local của Unity tự tải ảnh mới ngay lập tức mà không bị dính cache cũ.

### 5.2. Ràng buộc kỹ thuật bắt buộc cho Web & Unity
1. **Định dạng file:** Chỉ cho phép **`.png`**, **`.jpg`**, **`.jpeg`** (**TUYỆT ĐỐI KHÔNG dùng `.webp`** vì `UnityWebRequestTexture.GetTexture()` mặc định của Unity không decode được `.webp`).
2. **Kích thước khuyến nghị:** Ảnh nền banner tỷ lệ `16:9` hoặc khung UI Gacha (dung lượng `<= 2MB`), ảnh tab nhỏ `<= 512KB`.
3. **CORS trên Bucket R2:** Bật CORS cho phép domain của `VoVWeb` thực hiện `GET`, `PUT`, `HEAD` (nếu upload qua Presigned URL) và gắn Custom Domain / Public `r2.dev` URL để Game Client đọc ảnh không cần auth.
4. **Dọn rác khi thay ảnh / xóa banner:**
   * Upload ảnh mới lên R2 thành công **trước** rồi mới lưu Firestore.
   * Sau khi Firestore lưu thành công mới dùng `oldBannerImageKey` gọi lệnh xóa file cũ trên R2 (tránh tình trạng Firestore lỗi mà ảnh cũ đã bị xóa).

---

## 6. DATABASE SHARD `server-x`: DỮ LIỆU NGƯỜI CHƠI & LỊCH SỬ

*(Phần này phục vụ Cloud Functions & Unity Client ở giai đoạn sau, giúp Web Admin biết cấu trúc khi cần xem log hoặc kiểm tra Pity người chơi).*

### 6.1. Document thứ 7: `Users/{userId}/UserData/GachaState`
Lưu trạng thái Pity và mốc quay của người chơi trong đúng **1 Document** để tối ưu 1 lượt Read khi vào game:

```json
{
  "PityByGroup": {
    "limited_hero": {
      "SsrPityCounter": 42,
      "SrPityCounter": 4,
      "GuaranteedRateUp": true,
      "TotalRolls": 132,
      "ClaimedMilestones": [],
      "LastRollAt": "2026-11-14T09:15:30Z"
    },
    "standard_hero": {
      "SsrPityCounter": 18,
      "SrPityCounter": 8,
      "GuaranteedRateUp": false,
      "TotalRolls": 38,
      "ClaimedMilestones": [],
      "LastRollAt": "2026-11-13T18:20:00Z"
    }
  }
}
```

### 6.2. Subcollection: `Users/{userId}/GachaHistory/{logId}`
Tách riêng subcollection để tránh document `GachaState` vượt giới hạn 1MB; phân trang `OrderBy("CreatedAt", "desc").Limit(20)` khi mở bảng Lịch sử.

```json
{
  "SeasonId": "season_01",
  "BannerId": "banner_s01_limited_hitomi",
  "BannerTitle": "Ánh Sáng Valkyria",
  "SharedPityGroup": "limited_hero",
  "CostType": "ticket",
  "CostItemId": "item_05",
  "CostAmount": 10,
  "RollCount": 10,
  "Results": [
    {
      "HeroId": "hero_hitomi",
      "Rarity": "SSR",
      "IsRateUp": true,
      "IsNewHero": true,
      "ConvertedShardAmount": 0,
      "ConvertedBonusItemId": "",
      "ConvertedBonusQty": 0,
      "PityCountAtRoll": 78
    }
  ],
  "CreatedAt": "2026-11-14T09:15:30Z"
}
```

---

## 7. FIRESTORE SECURITY RULES CẦN BỔ SUNG

### 7.1. Database Master `(default)` — File [`firestore.rules`](../firestore.rules)
Thêm rule cho `GachaBanners` (tận dụng hàm `isAdminOrManager()` đã có sẵn):

```javascript
    // Cấu hình Banner Gacha theo mùa (GachaBanners):
    // Công khai đọc cho Game Client; chỉ Admin hoặc Manager được tạo/sửa từ Web
    match /GachaBanners/{seasonId} {
      allow read: if true;
      allow write: if isAdminOrManager();
    }
```

### 7.2. Database Shard `server-x` — File [`functions/firestore.server.rules`](../functions/firestore.server.rules)
* `Users/{userId}/UserData/GachaState`: Đã được rule `match /Users/{userId}/UserData/{docId}` hiện có bảo vệ tự động (`read: owner/admin`, `write: false`).
* Nếu bổ sung subcollection lịch sử quay, thêm rule:

```javascript
    match /Users/{userId}/GachaHistory/{logId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow write: if false; // Chỉ Cloud Function được phép ghi lịch sử
    }
```

---

## 8. ĐẶC TẢ CHỨC NĂNG & VALIDATION CHO WEB ADMIN (`VoVWeb`)

Dưới đây là các yêu cầu UI/UX và logic cần triển khai khi code module **Quản Lý Banner Gacha** trên Web Admin:

### 8.1. Giao diện & Thao tác chính
1. **Trang Danh Sách Mùa (`GachaSeasonsPage`):**
   * Đọc danh sách từ `GachaBanners` trên Firestore `(default)`.
   * Hiển thị: `SeasonId`, `SeasonName`, số lượng banner con, `StartTime` – `EndTime`, trạng thái `IsActive`, `Version`, `LastUpdated`, `UpdatedBy`.
   * Chức năng:
     * **Tạo mùa mới** (tạo trống hoặc **Nhân bản từ mùa cũ** để giữ nguyên cấu hình `banner_standard` và Pool cơ bản).
     * **Kích hoạt mùa:** Dùng `writeBatch` chuyển `IsActive = false` cho mọi mùa khác đang active và set `IsActive = true` cho mùa được chọn.
     * **Xóa mùa nháp** (chỉ cho xóa khi `IsActive == false`, đồng thời dọn ảnh R2 nếu không còn mùa nào khác dùng chung key).
2. **Trang / Drawer Chi Tiết Mùa & Quản Lý Banner Con (`SeasonBannerEditor`):**
   * Quản lý từng banner trong Map `Banners` dưới dạng các Tab / Card sắp xếp theo `SortOrder`.
   * Cho phép Thêm / Sửa / Bật tắt (`IsActive`) / Xóa từng banner con.
   * Khi lưu chỉ 1 banner con đang sửa, dùng `updateDoc` theo nested path `Banners.${bannerId}` + `increment(1)` cho `Version` (kèm `LastUpdated`, `UpdatedBy`) để tránh ghi đè nhầm sang các banner khác trong cùng mùa.
3. **Upload Ảnh Cloudflare R2 (với Preview trực tiếp):**
   * Khu vực upload riêng cho `BannerImageUrl`/`Key` và `BannerTabImageUrl`/`Key`.
   * Chỉ nhận file `.png`, `.jpg`, `.jpeg` (từ chối `.webp` ngay ở client trước khi upload).
   * Lưu tạm key ảnh cũ để xóa trên R2 **sau khi** lưu Firestore thành công.
4. **Bộ chọn Tướng & Vật Phẩm trực quan (không nhập tay ID):**
   * Lấy danh sách từ `HeroConfigs` để chọn `RateUpHeroIds` và cấu hình `Pool` từng bậc (`UR`, `SSR`, `SR`, `R`) kèm input `Weight`.
   * Lấy danh sách từ `ItemConfigs` để chọn `TicketItemId` (ưu tiên lọc `Type == 4`) và `DuplicateConversion[tier].BonusItemId`.
5. **Ghi Audit Log:**
   * Mỗi lần tạo/sửa/kích hoạt/xóa mùa hoặc banner, ghi 1 bản ghi vào collection `Logs` trên `(default)`.

### 8.2. Quy tắc Validate bắt buộc trước khi lưu Firestore
* `SeasonId` và `BannerId`: chữ thường không dấu, số, gạch dưới (`^[a-z0-9_]+$`), không khoảng trắng, `BannerId` trùng với key trong Map `Banners`.
* Tổng tỷ lệ 4 bậc: `Math.abs(UR + SSR + SR + R - 1.0) < 0.0001`.
* Mọi bậc có `RarityRates[tier] > 0` bắt buộc `Pool[tier].length > 0` và tất cả `Weight > 0`.
* Mọi `HeroId` trong `RateUpHeroIds` bắt buộc có mặt trong `Pool.SSR` hoặc `Pool.UR` của banner đó.
* Pity hợp lệ: `HardPityCount === 0` hoặc `HardPityCount > SoftPityStart >= 0`; `GuaranteedSrEvery >= 0`.
* Thời gian hợp lệ: Nếu cả `StartTime` và `EndTime` đều khác `null` thì `new Date(StartTime) < new Date(EndTime)`.
* Chi phí hợp lệ: `TicketPerRoll >= 1`, `MultiRollCount >= 1`; nếu `AllowGemFallback === true` thì `GemCostPerRoll > 0`.

---

## 9. TÓM TẮT LUỒNG BACKEND & UNITY (GIAI ĐOẠN SAU WEB)

1. **Cloud Functions (`functions/modules/gacha/gachaController.js`):**
   * Mở rộng `rollHeroGacha` nhận `{ serverId, seasonId, bannerId, rollCount }`.
   * Đọc `GachaBanners/{seasonId}` từ `(default)` -> lấy `Banners[bannerId]`, kiểm tra `IsActive` & `StartTime`/`EndTime`.
   * Chạy `shardDb.runTransaction`: kiểm tra & trừ `TicketItemId` trong `UserData/Inventory` (hoặc `Gems` trong `UserData/Wallet` nếu `AllowGemFallback`), tính RNG + Pity theo `SharedPityGroup`, ghi `UserData/GachaState`, thêm tướng mới vào `UserData/Heroes` hoặc cộng quà trùng vào `UserData/Inventory`, tạo log trong `GachaHistory`.
2. **Unity Client (`Assets/Scripts/Model/`, `Repository/`, `Service/`):**
   * Tạo Model `[FirestoreData]` dùng chung theo **Single Model Policy** để deserialize `GachaBanners` và `UserData/GachaState`.
   * Viết `BannerImageCacheService` tải `BannerImageUrl` bằng `UnityWebRequestTexture.GetTexture` và lưu cache vào `Application.persistentDataPath`.

