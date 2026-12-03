# BÁO CÁO TIẾN ĐỘ DỰ ÁN VALKYRIA OF VEYRA

Báo cáo gồm hai phần:
- **Phần I:** Game Unity (thư mục `ValkyriaOfVerya`).
- **Phần II:** Website và hệ thống quản trị (thư mục `VoVWeb`).

---

# PHẦN I. GAME UNITY: VALKYRIA OF VERYA

**Nền tảng:** Unity (C#), Firebase (Auth, Firestore, Cloud Functions)
**Kiến trúc:** MVC nhiều lớp (Model, View, Controller, Service, Repository)

## 1. Xây dựng Sảnh Chính (Main Lobby)

### 1.1 Mục tiêu
Sảnh chính là màn hình trung tâm sau khi đăng nhập. Người chơi xem được thông tin tài khoản và đi đến các chức năng khác của game.

### 1.2 Thông tin hiển thị
| Thành phần | Nguồn dữ liệu | Ghi chú |
|---|---|---|
| Avatar | `PlayerProfileDocument.AvatarId`, `FrameId` | Có khung avatar riêng |
| Tên, Level, Exp | `PlayerProfileDocument` | Hiển thị cùng Lực chiến của đội hình đang dùng |
| Thể lực (Energy) | `PlayerWalletDocument.Energy / MaxEnergy` | Mặc định 120, có `LastEnergyRecover` để tính hồi thể lực |
| Vàng (Gold) | `PlayerWalletDocument.Gold` | Kiểu `long`, rút gọn số lớn bằng `FormatCurrency` |
| Kim Cương (Gems) | `PlayerWalletDocument.Gems` | Định dạng giống Vàng |

### 1.3 Cách triển khai
- **`LobbySceneUI` (View):** giữ tham chiếu UI (`TextMeshProUGUI`, `Button`, các panel). View cung cấp `RenderProfile` và `RenderWallet`, và phát event khi người chơi bấm nút. View không chứa logic nghiệp vụ.
- **`LobbySceneController` (Controller):** nhận event từ View, mở hoặc đóng panel, và nạp dữ liệu từ `PlayerDataManager`.
- **`PlayerDataManager` (Service):** gom dữ liệu người chơi thành các document Profile, Wallet, Heroes, Formation, Inventory và Progress. Dữ liệu được đồng bộ từ Firestore.
- **Cập nhật tức thời:** khi ví hoặc profile thay đổi (tiêu thể lực, nhận thưởng, nhận thư), sảnh render lại ngay.

### 1.4 Các panel và nút điều hướng trong sảnh
- Tướng (PanelHero): danh sách, nâng cấp, tiến sao và phẩm chất.
- Túi đồ (PanelInventory).
- Trang bị (PanelEquipment): lắp, cường hóa, xem chi tiết.
- Hộp thư (PanelLetter): có chấm đỏ thông báo thư chưa đọc hoặc chưa nhận quà.
- Giftcode (PanelGiftcode).
- Chiến dịch / Cốt truyện (PanelSelectBattle).
- Triệu hồi (Gacha): mở `GachaScene` ở chế độ Additive.
- Đội hình (SetupGrid): mở `SetupGrid` ở chế độ Additive.

---

## 2. Bản đồ Vượt ải PVE (Campaign Stages)

### 2.1 Cấu trúc dữ liệu
Dữ liệu cấu hình bằng ScriptableObject nên designer chỉnh trong Editor, không cần sửa code:
- **`CampaignDatabaseSO`:** danh sách chương, thể lực mặc định mỗi trận (`DefaultEnergyCostPerBattle`).
- **`CampaignChapterSO`:** thông tin chương (số chương, nhãn, tiêu đề, mô tả), danh sách ải và các rương mốc sao.
- **`CampaignStageConfig`:** mỗi ải có `stageId` (dạng `1-1`), tên ải, mục tiêu, `energyCost`, đội hình quân địch (`enemyWave` gồm `enemyId`, hàng, cột), phần thưởng và điều kiện sao.

### 2.2 Loại ải
- **Ải thường:** dùng để cày tiến độ và nhận phần thưởng cơ bản.
- **Ải tinh anh (Elite):** địch mạnh hơn, tốn nhiều thể lực hơn và thưởng tốt hơn.
- Phần thưởng có cờ `firstClearOnly` để phân biệt thưởng lần đầu thắng và thưởng cày lại.

### 2.3 Đánh giá 1-3 sao
Mỗi ải có tối đa 3 điều kiện sao (`CampaignStarConditionConfig`). `CalculateEarnedStars()` trả về số sao và kết quả từng điều kiện:
1. Chiến thắng trận đấu.
2. Hoàn thành trong giới hạn số lượt (`totalRounds`).
3. Không có đồng minh nào bị hạ (`fallenAlliesCount`).

Sao chỉ được ghi đè khi kết quả mới cao hơn kết quả đã lưu. Tiến độ lưu trong `PlayerProgressDocument.StarsWon` (dictionary `stageId -> sao`).

### 2.4 Mở khóa và tiến trình
`CampaignService` xử lý các việc sau:
- `IsStageUnlocked`: ải mở khi ải trước đã có sao, hoặc trùng với `MaxStage` trên server.
- `IsChapterUnlocked`, `GetHighestUnlockedChapterNumber`, `GetNextStageId`.
- Tổng sao theo chương và toàn chiến dịch (`GetChapterEarnedStars`, `GetTotalCampaignEarnedStars`).
- `BuildStageRewardDisplayItems`: dựng danh sách phần thưởng để hiển thị.

### 2.5 Giao diện bản đồ (`StoryPanelView` / `StoryPanelController`)
- Mỗi ải là một node trên bản đồ chương. Node hiển thị mã ải, 3 ngôi sao (vàng khi đạt, xám khi chưa) và biểu tượng khóa.
- Chọn node sẽ mở khung chi tiết ải: mục tiêu, điều kiện sao đã đạt hay chưa, phần thưởng và nút vào ải.
- Thanh tiến độ sao của chương có các **rương mốc sao** (`CampaignChestDisplayItem`). Rương mở khi đủ sao và chỉ nhận một lần (`ClaimedChests`).
- Có nút tắt tới Tướng, Trang bị và Đội hình để chuẩn bị trước khi đánh.

### 2.6 Luồng vào trận và kết toán
1. Bấm vào ải. Server (Cloud Function) kiểm tra rồi trừ thể lực (mặc định 5).
2. `CampaignBattleContext` lưu ải đang đánh và cờ `EnergyAlreadyDeducted` để không trừ thể lực hai lần, rồi chuyển sang `BattleScene`.
3. Kết thúc trận, `BattleResultController` và `BattleResultPanelView` hiển thị thắng/thua, số sao và phần thưởng. Kết quả gửi lên server qua `CampaignOperationOutcome` (`StarsWon`, `IsFirstClear`, `GrantedRewards`).
4. Quay về Lobby và tự mở lại đúng chương và ải vừa đánh (`ReturnToCampaignPanelOnLobbyLoad`).

Việc cộng thưởng và ghi sao nằm ở server nên client không tự sửa được dữ liệu.

---

## 3. Hệ thống Cốt truyện (Dialogue System)

### 3.1 Khung thoại Visual Novel
- Khung thoại nằm ở dưới màn hình. Có ảnh chân dung nhân vật (trái/phải), tên người nói và nội dung thoại.
- Chân dung nhân vật đang nói được làm sáng, nhân vật còn lại làm tối đi.
- Hỗ trợ thay đổi biểu cảm theo từng câu thoại.
- Có nút **Skip** để bỏ qua toàn bộ đoạn thoại và nút **Auto** để tự sang câu tiếp theo.

### 3.2 Hiệu ứng Typewriter
- Chữ hiện dần từng ký tự bằng Coroutine, tốc độ cấu hình được (ký tự mỗi giây).
- Bấm màn hình khi chữ đang chạy sẽ hiện ngay toàn bộ câu. Bấm lần nữa để sang câu tiếp.
- Hỗ trợ rich text của TextMeshPro (màu, in đậm). Dùng `maxVisibleCharacters` nên thẻ định dạng không bị hiển thị lộ ra.

### 3.3 Dữ liệu kịch bản
- Mỗi đoạn thoại là một ScriptableObject gồm danh sách dòng: `speakerId`, `portrait`, `expression`, `text` và `side`.
- Mỗi ải gắn hai kịch bản: `preBattleDialogue` (trước trận) và `postBattleDialogue` (sau trận).

### 3.4 Chuyển cảnh trước và sau trận đánh
- **Trước trận:** bấm vào ải thì phát thoại mở đầu, sau đó fade-out và vào `BattleScene`.
- **Sau trận:** nếu thắng thì phát thoại kết thúc trước màn kết quả. Nếu thua thì bỏ qua thoại và hiện màn thua.
- Thoại của một ải chỉ tự phát ở lần đầu. Các lần sau người chơi có thể xem lại từ khung chi tiết ải.
- Chuyển cảnh dùng hiệu ứng fade và tận dụng `LoadingScene` có sẵn để tải trước tài nguyên chiến đấu.

---

## 4. Hệ thống Hướng dẫn Tân thủ (Tutorial System)

### 4.1 UI Masking Highlight
- Một lớp phủ tối toàn màn hình che UI. Phần mục tiêu được **khoét lỗ** (mask) để người chơi thấy rõ.
- Lỗ khoét tự lấy kích thước từ `RectTransform` của mục tiêu, có thể là hình chữ nhật hoặc hình tròn. Có hiệu ứng nhấp nháy viền.
- Lớp phủ chặn thao tác ở vùng bị che, chỉ cho phép bấm vào vùng được highlight. Người chơi không thể làm sai luồng.
- Có bàn tay chỉ và hộp thoại gợi ý đặt cạnh mục tiêu.

### 4.2 Kịch bản 4 bước tân thủ
| Bước | Nội dung | Mục tiêu highlight |
|---|---|---|
| 1 | Chào mừng, giới thiệu sảnh chính và các tài nguyên (Vàng, Kim Cương, Thể lực) | Khu vực thanh tài nguyên |
| 2 | Triệu hồi tướng đầu tiên | Nút Summon |
| 3 | Xếp tướng vào đội hình | Nút Đội hình và ô lưới đội hình |
| 4 | Vào ải 1-1 và hoàn thành trận đầu tiên | Nút Chiến dịch và ải 1-1 |

Mỗi bước dùng một điều kiện hoàn thành riêng (người chơi bấm đúng nút, hoặc xếp đúng tướng, hoặc thắng ải 1-1). Đạt điều kiện thì mới sang bước kế.

### 4.3 Lưu tiến độ `TutorialStep` lên Firestore
- Trường `TutorialStep` (kiểu `int`) nằm trong document người chơi trên Firestore. Giá trị 0 nghĩa là chưa học, 1 đến 4 là bước đang làm, 5 là đã hoàn tất.
- Mỗi khi hoàn thành một bước, `TutorialService` ghi giá trị mới qua Repository. Khi người chơi thoát giữa chừng và đăng nhập lại, tutorial tiếp tục từ đúng bước cũ.
- Tài khoản mới tạo mặc định `TutorialStep = 0`. Tài khoản đã hoàn tất (`TutorialStep >= 5`) sẽ không hiện tutorial nữa.
- Việc ghi dữ liệu theo đúng kiến trúc Service → Repository → Firestore, cùng quy ước với các document khác của người chơi.

---

## 5. Các tính năng game khác đã làm

Đăng nhập Email và Google (giữ phiên đăng nhập), kiểm tra phiên bản game, hộp thư hệ thống, giftcode, gacha banner, túi đồ, trang bị, nâng cấp tướng, chiến đấu theo lượt trên lưới (hệ thống effect, skill, VFX, animation, shader anime toon).

---

# PHẦN II. WEBSITE: VALKYRIA OF VEYRA (VoVWeb)

**Thư mục:** `D:\VoVWeb`
**Mục đích:** Website giới thiệu game cho người chơi, kèm hệ thống quản trị (Admin, Manager) để vận hành game live: tài khoản, nội dung, sự kiện, gacha, giftcode, thư và hỗ trợ người chơi.

## 6. Kiến trúc và công nghệ

| Lớp | Công nghệ |
|---|---|
| Frontend | Next.js (App Router), React 19, TypeScript, Tailwind CSS 4, TipTap (trình soạn thảo), HTML5 Canvas |
| Backend | NestJS 12 (tiền tố `/api`, cổng 3001), TypeScript, class-validator |
| Dữ liệu | Firebase Authentication, Firestore (nhiều database theo từng server game) |
| Lưu trữ file | Cloudflare R2 (S3 API, presigned URL) cho ảnh banner, icon vật phẩm và bản build Unity WebGL |
| Kiểm thử | Vitest (11 file spec ở backend, 17 file test ở frontend) |
| CI/CD | GitHub Actions: lint, build, test cho cả frontend và backend. Nhánh `production` tự deploy Firestore Rules |
| Triển khai | Frontend trên Vercel, backend trên Render hoặc Railway |

Cấu trúc thư mục:
- `frontend/src/app`: các route (trang chủ, blog, events, login, profile, support, admin, manager).
- `frontend/src/components`: chia theo nhóm `home`, `modals`, `admin`, `manager`, `profile`, `events`, `common`.
- `frontend/src/services`: lớp gọi API và Firebase, mỗi nghiệp vụ một service.
- `backend/src/modules`: `auth`, `players`, `servers`, `events`, `gacha`, `giftcodes`, `items`, `mail`, `player-data`.
- `firestore.rules` và `firestore.server.rules`: luật bảo mật Firestore, áp dụng cho database chính và từng server game.

## 7. Trang web dành cho người chơi

- **Trang chủ** gồm các section tách thành component riêng: Navbar, Hero, Milestone, Tin tức, Nhân vật (Valkyria), Thế giới, Bảng xếp hạng, Thư viện media, Cộng đồng và Footer.
- **Phong cách:** giao diện dark fantasy tím và đen, điểm nhấn cyan và vàng. Có hiệu ứng sao rơi bằng Canvas, nhạc nền bật tắt được trên Navbar, và thẻ nhân vật hoặc địa điểm có hiệu ứng nghiêng 3D khi rê chuột.
- **Modal:** xem trailer, nhập giftcode, và vào chơi game (`PlayModal`).
- **Bảng xếp hạng** lấy dữ liệu người chơi từ backend. Trạng thái máy chủ lấy từ API `/health`.
- **Blog:** trang chi tiết bài viết `/blog/[id]`, nội dung do Manager soạn bằng TipTap.
- **Sự kiện web** (`/events`): người chơi tham gia minigame, nhận vé, làm nhiệm vụ, quay thưởng, nhập mã giới thiệu và nhận quà qua thư trong game.
- **Đăng nhập và hồ sơ:** trang `/login`, trang `/profile`. Tài khoản bị khóa sẽ hiện thông báo riêng (`BannedNotificationModal`).
- **Điều khoản:** hiển thị điều khoản dịch vụ bằng `TermsModal`.
- Giao diện đã tối ưu cho nhiều kích thước màn hình.

## 8. Backend NestJS

Backend gồm 9 module. Các nhóm API chính:

| Module | Chức năng |
|---|---|
| `auth` | Đăng ký, đăng nhập, lấy thông tin tài khoản hiện tại (`/auth/me`) |
| `players` | Danh sách và thông tin người chơi (phục vụ bảng xếp hạng) |
| `servers` | Liệt kê server, tạo server mới, đặt luật từng server, bảo trì toàn cục |
| `events` | CRUD sự kiện, upload gói Unity WebGL, nhiệm vụ, quay thưởng, giới thiệu bạn, nhận vật phẩm, nhật ký hoạt động |
| `gacha` | CRUD mùa gacha và banner, nhân bản mùa, bật hoặc tắt, tham chiếu tướng và vật phẩm, upload ảnh, dọn ảnh rác |
| `giftcodes` | CRUD giftcode, tạo hàng loạt (`batch`), bật hoặc tắt, danh sách công khai |
| `items` | CRUD cấu hình vật phẩm, upload icon, dọn file tạm, nạp dữ liệu mẫu |
| `mail` | Soạn và gửi thư hệ thống, đổi trạng thái, xóa, tra cứu người nhận |
| `player-data` | Xem dữ liệu game của người chơi theo server, xem nhật ký hoạt động, thu hồi vật phẩm và trang bị |

Điểm đáng chú ý:
- **Nhiều server (multi-shard):** mỗi server game dùng một database Firestore riêng. Workflow CI đọc danh sách server đang hoạt động rồi tự cập nhật `firebase.json` trước khi deploy rules.
- **Sự kiện chạy Unity WebGL ngay trên web:** backend nhận gói build (loader, data, framework, wasm; hỗ trợ nén gzip hoặc brotli), lưu lên R2 và phục vụ lại. Template HTML (`vov-event-layout`, `vov-event-crimson`) và cầu nối `VoVBridge.jslib` cho phép Unity giao tiếp với trang web.
- **Rèn trang bị tùy chỉnh** (`equipment-forger`): Manager tạo trang bị với chỉ số tự chọn và gửi kèm thư cho người chơi.
- **Ghi nhật ký:** mỗi module có endpoint `logs/activities` để truy vết thao tác.

## 9. Phân hệ Admin (`/admin`)

- **Quản lý tài khoản:** thêm, sửa, khóa (có lý do và thời hạn) và mở khóa tài khoản. Có thống kê số tài khoản theo cách đăng ký (Email, Google, Khách) và theo ngày (collection `Counters`).
- **Phân quyền Manager chi tiết (RBAC):** 4 nhóm quyền lớn, mỗi nhóm có quyền con:
  - Quản lý nội dung (`CONTENT_OPS`): blog, Facebook.
  - Dữ liệu game (`GAME_DATA_OPS`): nhân vật, vật phẩm, gacha.
  - Sự kiện (`EVENT_OPS`): sự kiện, giftcode.
  - Hỗ trợ người chơi (`SUPPORT_OPS`): thư, dữ liệu người chơi, phiếu hỗ trợ.

  Quyền lưu trong `Users/{uid}/Permissions/{groupId}`. Sidebar, route và nút thao tác của Manager đều kiểm tra quyền.
- **Quản lý máy chủ:** tạo server, đặt luật, bảo trì.
- **Nhật ký hoạt động tập trung** (`/admin/logs`): chia tab theo phân hệ (tài khoản, blog, sự kiện, máy chủ, dữ liệu game, gacha, hệ thống). Mỗi loại log có cấu trúc riêng. Nhật ký chỉ Admin xem được, Manager không thấy.
- **Cài đặt hệ thống:** điều khoản, chính sách.
- **Bảo mật giao diện:** không hiển thị tên hạ tầng (Firestore, Firebase), ID kỹ thuật hay token ra giao diện quản trị.

## 10. Phân hệ Manager (`/manager`)

- **Nội dung:**
  - Blog: soạn bằng TipTap (bảng, ảnh, video, màu chữ, highlight), lưu nháp và xuất bản.
  - Facebook: xem bài đăng và tương tác trên Fanpage, tạo bài đăng, định dạng nội dung (`facebookFormatter`).
- **Dữ liệu game:**
  - Valkyria: danh sách, thêm, sửa, xem chi tiết, xóa.
  - Vật phẩm: quản lý cấu hình vật phẩm kèm upload icon.
  - Thế giới (`/manager/gamedata/worlds`).
- **Gacha:** quản lý mùa và banner, chọn vật phẩm cho pool, upload ảnh banner, xác nhận trước khi kích hoạt.
- **Sự kiện:** tạo và sửa sự kiện (nhiệm vụ, phần thưởng kèm tỉ lệ và độ hiếm UR/SSR/SR/R, số vé ban đầu, thời gian), upload bản build Unity.
- **Giftcode:** tạo từng mã hoặc hàng loạt, giới hạn lượt dùng, bật hoặc tắt.
- **Hỗ trợ người chơi:**
  - Soạn và gửi thư hệ thống kèm vật phẩm.
  - Rèn và gửi trang bị tùy chỉnh.
  - Xem dữ liệu game của người chơi theo từng server.
  - Thu hồi vật phẩm hoặc trang bị đã cấp nhầm.
  - Xem nhật ký hoạt động của người chơi để hỗ trợ.

## 11. Bảo mật, kiểm thử và vận hành

- **Firestore Rules** (hai bộ, khoảng 52 KB) kiểm soát quyền đọc ghi theo vai trò Player, Manager, Admin.
- **Unit test:** có test cho các service (admin, blogs, characters, events, giftcodes, itemConfig, logs, mail, playerData, players, serverManagement, settings, ticket), tiện ích định dạng, dữ liệu phân quyền ở frontend, và các module auth, events, gacha, giftcodes, items, mail, player-data, servers ở backend.
- **CI:** chạy song song cho frontend và backend trên Node 24. Khi merge vào `production` sẽ tự deploy Firestore Rules.
- **Biến môi trường:** có `.env.example`, file `.env` thật không đưa lên Git.

## 12. Hạng mục chưa hoàn thành

- **Hệ thống phiếu hỗ trợ (Ticket):** đã có khung giao diện (`TicketSupportManager`, `ProcessTicketModal`, `ticket.service`) nhưng các trang `/support`, `/manager/support/tickets`, `/admin/tickets` và module `tickets` ở backend còn trống.
- Bảng xếp hạng đang kết hợp dữ liệu mẫu cho một số trường (cảnh giới, tiến độ).

---

# PHẦN III. ỨNG DỤNG AI VÀ AGENT TRONG PHÁT TRIỂN DỰ ÁN

## 13. Cách làm việc với AI Agent

Cả hai dự án đều được phát triển cùng một AI coding agent chạy trong thư mục dự án. Agent đọc code, sửa file, chạy lệnh build và test. Em đóng vai trò đặt yêu cầu, duyệt kết quả và quyết định hướng đi.

Quy trình lặp lại cho mỗi tính năng:
1. **Đặt yêu cầu** bằng một prompt nêu rõ mục tiêu, phạm vi và ràng buộc.
2. **Agent khảo sát** code hiện có, đề xuất cách làm và thực hiện.
3. **Kiểm tra:** em chạy thử, đọc diff, yêu cầu sửa nếu sai.
4. **Ghi lại bài học** vào file luật (`AGENTS.md`, `.agents/rules/*.md`) để các lần sau agent không lặp lại lỗi.
5. **Commit** theo từng tính năng, với thông điệp mô tả tính năng bằng tiếng Việt.

## 14. Bằng chứng trong repository

### 14.1 Dự án web (`VoVWeb`)
| Tệp | Nội dung | Vai trò |
|---|---|---|
| `AGENTS.md` (gốc, 9 mục) | Tech stack, chuẩn UI/UX, quy tắc chia component, đặt tên route, cấu trúc log, thống kê `Counters`, phân quyền Manager, bảo mật giao diện | Bộ nhớ dài hạn của agent giữa các phiên. Mỗi mục là một bài học rút ra sau khi agent làm sai |
| `.agents/rules/project_rules.md` | Bản rút gọn của luật: phạm vi công nghệ, căn giữa giao diện, không dồn code vào `page.tsx`, biến môi trường | Luật tự động nạp cho mọi yêu cầu (`globs: **/*`) |
| `frontend/AGENTS.md`, `frontend/CLAUDE.md` | Khối luật do Next.js sinh ra, nhắc agent đọc tài liệu phiên bản Next.js đang dùng trước khi viết code | Tránh agent dùng API cũ của Next.js |
| `.github/workflows/node.js.yml` | CI chạy lint, build, test | Kiểm chứng tự động phần code do agent viết |
| Lịch sử Git (33 commit) | Mỗi commit là một tính năng hoàn chỉnh | Dấu vết các yêu cầu đã giao cho agent |

### 14.2 Dự án game (`ValkyriaOfVerya`)
Thư mục `.agents/rules/` có 7 file luật, mỗi file ghi một nhóm quy tắc:
- `architecture_mvc_service_repository.md`: kiến trúc 5 lớp View, Controller, Service, Repository, Firebase. Cấm trộn UI, logic và truy cập dữ liệu trong một MonoBehaviour.
- `firebase_backend_and_role_management.md`: client không được tự ghi dữ liệu gameplay (vàng, gem, gacha, exp đều do Cloud Function xử lý), phù hợp với Firestore Rules khóa ghi từ client.
- `combat_architecture_and_summon_system.md`: lưới chiến đấu 3x3, các class nhân vật.
- `character_animation_and_vfx_system.md`: Animator, sự kiện animation theo frame, điểm neo VFX.
- `character_and_combat_preload_rules.md`: nạp trước tài nguyên chiến đấu vào RAM ở `LoadingScene`, checklist khi thêm nhân vật mới.
- `performance_and_asset_workflow.md`: tối ưu mobile. Agent phải nhắc người dùng tự tạo asset trong Unity Editor thay vì tự sinh file.
- `vfx_texture_generation_and_integration.md`: quy trình viết prompt tạo ảnh texture VFX theo 4 nhóm hiệu ứng.

Thư mục `Docs/` chứa các tài liệu thiết kế do agent soạn từ yêu cầu của em: `Firebase_Architecture_Blueprint.md`, `Gacha_Banner_Architecture_Blueprint.md`, `Bao_Cao_Tien_Do_Formation_Gacha.md`.

### 14.3 Các prompt thực tế suy ra từ lịch sử commit của web
Repository không lưu nguyên văn đoạn chat với agent. Thông điệp commit cho thấy yêu cầu em đã giao ở từng giai đoạn:

| Ngày | Commit | Yêu cầu tương ứng đã giao cho agent |
|---|---|---|
| 05/10 | Khởi tạo dự án | Dựng khung web Next.js và NestJS |
| 06/10 | Chức năng đăng nhập, đăng ký tài khoản | Làm luồng đăng nhập và đăng ký |
| 04/11 | Chức năng admin, quản lý blog, bài đăng | Làm trang admin và quản lý blog |
| 17/11 | Quản lý sự kiện, dữ liệu game cho web | Làm CRUD sự kiện và dữ liệu game |
| 17/11 | Logic nhận lượt quay khi nhập mã giới thiệu | Làm luồng thưởng lượt quay hai chiều giữa người mời và người được mời |
| 19/11 | Quản lý dữ liệu vật phẩm cho manager | Làm CRUD vật phẩm cho Manager |
| 22/11 | Tạo mã quà tặng | Làm quản lý giftcode |
| 23/11 | Gửi thư cho manager | Làm tính năng gửi thư hệ thống |
| 25/11 | Nhận quà event qua thư | Gửi phần thưởng sự kiện qua hộp thư |
| 27/11 | Xem dữ liệu game của người chơi cho manager | Làm màn xem dữ liệu người chơi theo server |
| 27/11 | Cấu hình CI, unit test, deploy Firestore Rules | Dựng CI, viết test, tự deploy rules |
| 27/11 | Tối ưu giao diện cho mọi kích thước màn hình | Làm giao diện responsive |
| 28/11 | Theo dõi log hoạt động người chơi cho manager | Làm màn log hoạt động |
| 28/11 | Tặng kèm trang bị tùy chỉnh qua thư | Làm tính năng rèn trang bị gửi qua thư |

Các lỗi lặp lại được chuyển thành luật. Ví dụ trong `AGENTS.md`: "Tuyệt đối KHÔNG dùng" một số từ ngữ sai bối cảnh, "Tuyệt đối KHÔNG hiển thị Logs ở phân hệ Manager", "Tuyệt đối KHÔNG gộp tất cả log vào một bảng", "KHÔNG lưu mảng Permissions trong document cha". Mỗi câu cấm cho thấy agent từng làm sai ở điểm đó và em đã sửa lại bằng một yêu cầu mới.

## 15. Mẫu prompt dùng để làm các tính năng trong báo cáo

Cấu trúc prompt em dùng gồm 5 phần: **Bối cảnh** (đã có gì), **Mục tiêu** (cần làm gì), **Ràng buộc** (kiến trúc, luật), **Tiêu chí hoàn thành** (kiểm tra thế nào), **Phạm vi** (không làm gì). Các prompt dưới đây là bản mẫu theo cấu trúc đó.

### 15.1 Sảnh chính
```
Bối cảnh: Game Unity, kiến trúc MVC 5 lớp trong .agents/rules. Dữ liệu người chơi
nằm ở PlayerDataManager (Profile, Wallet).
Mục tiêu: Làm LobbyScene hiển thị Avatar, Level, Thể lực (Energy/MaxEnergy), Vàng,
Kim Cương ở thanh trên cùng, và các nút mở panel Tướng, Túi đồ, Trang bị, Thư,
Giftcode, Chiến dịch, Gacha, Đội hình.
Ràng buộc: View chỉ giữ tham chiếu UI và phát event. Controller xử lý logic. Số lớn
rút gọn bằng CurrencyFormatter. Không đọc Firestore trực tiếp từ View.
Hoàn thành khi: đổi Wallet thì UI cập nhật ngay, mở lại Lobby không lỗi null.
```

### 15.2 Bản đồ vượt ải PVE
```
Bối cảnh: Đã có BattleScene và hệ thống đội hình 3x3.
Mục tiêu: Làm chế độ Chiến dịch gồm nhiều chương, mỗi chương nhiều ải. Có ải thường
và ải tinh anh. Mỗi ải chấm 1-3 sao theo 3 điều kiện: thắng, số lượt, không ai chết.
Có rương thưởng theo mốc sao của chương.
Ràng buộc: Cấu hình bằng ScriptableObject để designer chỉnh trong Editor. Trừ thể
lực và cộng thưởng chạy ở Cloud Function, client không tự cộng (xem luật Firebase).
Sau trận quay lại Lobby và mở đúng ải vừa đánh.
Hoàn thành khi: thắng ải 1-1 thì ải 1-2 mở khóa, sao chỉ tăng chứ không giảm.
```

### 15.3 Hệ thống cốt truyện
```
Mục tiêu: Làm Dialogue System kiểu Visual Novel: khung thoại, chân dung hai bên,
tên người nói, hiệu ứng Typewriter, bấm để hiện hết câu, nút Skip và Auto.
Mỗi ải có thoại trước và sau trận. Chuyển cảnh bằng fade.
Ràng buộc: Dữ liệu thoại là ScriptableObject. Dùng maxVisibleCharacters để rich text
không bị lộ thẻ. Dialogue chỉ phát qua một Controller, không gắn vào BattleScene.
```

### 15.4 Hệ thống tân thủ
```
Mục tiêu: Làm Tutorial gồm 4 bước (giới thiệu Lobby, Summon, xếp đội hình, đánh ải
1-1). Dùng UI Masking để làm tối màn hình và khoét lỗ highlight đúng nút cần bấm,
chặn bấm ra ngoài vùng sáng.
Lưu TutorialStep vào document người chơi trên Firestore để thoát game vào lại vẫn
tiếp tục đúng bước.
Ràng buộc: Ghi TutorialStep qua Repository và Cloud Function, tuân thủ luật khóa
ghi từ client. Tài khoản đã hoàn tất thì không hiện lại.
```

### 15.5 Web: phân quyền Manager
```
Bối cảnh: Web có Admin và Manager. Cần Admin cấp quyền chi tiết cho từng Manager.
Mục tiêu: Khai báo nhóm quyền lớn và quyền con trong src/data/permissions.ts, làm
trang /admin/permissions, modal phân quyền, và ẩn menu, chặn route, vô hiệu hóa nút
của Manager theo quyền.
Ràng buộc: Lưu ở Users/{uid}/Permissions/{groupId}, không lưu mảng quyền trong
document cha. Mỗi lần thêm module mới cho Manager phải cập nhật luôn bảng quyền.
```

### 15.6 Web: nhật ký hoạt động
```
Mục tiêu: Làm trang /admin/logs có tab riêng cho từng phân hệ (tài khoản, blog,
server, gacha...). Mỗi loại log có cấu trúc dữ liệu riêng, lưu theo
Logs/{Module}/{SubModule}/{logId}.
Ràng buộc: Chỉ Admin xem được. Không hiển thị mã nội bộ như termId. Không gộp mọi
log vào một bảng.
```

### 15.7 Web: CI/CD
```
Mục tiêu: Tạo GitHub Actions chạy lint, build, test cho frontend và backend song
song. Khi push vào nhánh production thì tự deploy Firestore Rules, và tự đọc danh
sách server từ Firestore để cập nhật firebase.json.
```

### 15.8 Mẫu prompt sửa lỗi và nâng cấp
```
Lỗi: Tạo tài khoản trong trang admin nhưng không thấy ghi nhận ở thống kê.
Hành vi mong đợi: Counters/AccountStats tăng đúng loại tài khoản, chỉ đếm Player.
Hãy tìm nguyên nhân gốc, sửa, rồi thêm test cho trường hợp này.
```
```
Kiểm tra giao diện manager trên màn hình điện thoại và máy tính bảng, sửa các chỗ
bị tràn hoặc lệch, giữ nguyên chức năng.
```

## 16. Nguyên tắc viết prompt hiệu quả rút ra từ dự án

1. **Nêu bối cảnh bằng file luật, không lặp lại trong từng prompt.** Kiến trúc, quy ước đặt tên và các điều cấm nằm sẵn trong `AGENTS.md` và `.agents/rules`, agent đọc mỗi phiên. Prompt chỉ cần nói tính năng cần làm.
2. **Một prompt một tính năng.** Mỗi commit tương ứng một tính năng nên dễ kiểm tra và dễ hoàn tác.
3. **Nêu rõ điều cấm.** Các câu như "không đọc Firestore từ View" hoặc "client không tự cộng vàng" ngăn agent chọn cách làm nhanh nhưng sai kiến trúc.
4. **Có tiêu chí hoàn thành** để agent tự chạy test hoặc build kiểm tra trước khi báo xong.
5. **Biến lỗi thành luật.** Khi agent làm sai, em sửa rồi ghi quy tắc vào `AGENTS.md`. Số luật tăng dần theo thời gian và tỉ lệ làm sai lặp lại giảm.
6. **Giữ người quyết định ở các điểm quan trọng:** bảo mật, cấu trúc dữ liệu, và các thao tác phải làm tay trong Unity Editor.
7. **Luôn kiểm chứng.** Em chạy thử trong Unity hoặc trình duyệt, đọc diff, và dùng CI để bắt lỗi. Không tin kết quả chỉ vì agent báo hoàn thành.

## 17. Hiệu quả và hạn chế

**Hiệu quả:**
- Dựng nhanh khung tính năng lặp lại nhiều (CRUD cho blog, vật phẩm, giftcode, gacha, sự kiện).
- Giữ kiến trúc nhất quán nhờ file luật.
- Viết unit test, dựng CI và soạn tài liệu thiết kế nhanh hơn làm tay.

**Hạn chế và cách xử lý:**
- Agent có thể dùng API cũ hoặc làm trái kiến trúc: xử lý bằng file luật và khối nhắc đọc tài liệu Next.js.
- Agent không thao tác được trong Unity Editor (tạo Prefab, gắn Inspector, cấu hình Material): người dùng tự làm các bước đó theo hướng dẫn của agent.
- Agent dễ làm đúng cú pháp nhưng sai nghiệp vụ: nên nêu tiêu chí hoàn thành và tự kiểm tra bằng tay.
- Với tính năng nhạy cảm (tiền tệ, quyền, xóa dữ liệu), em bắt buộc đọc lại code do agent viết.

## 18. Nội dung do AI tạo ra

Phần này liệt kê các loại sản phẩm do AI agent tạo ra hoặc viết theo yêu cầu. Người dùng duyệt, chỉnh sửa và chịu trách nhiệm về kết quả cuối cùng.

### 18.1 Mã nguồn
| Nhóm | Sản phẩm AI tạo ra |
|---|---|
| Game (C#, Unity) | Các lớp Model, Repository, Service, Controller, View theo kiến trúc 5 lớp. Logic chiến dịch (`CampaignService`, `CampaignRepository`), giao diện chương và ải (`StoryPanelView`), sảnh chính, hộp thư, giftcode, trang bị, nâng cấp tướng |
| Game (chiến đấu) | Lưới 3x3, hàng đợi lượt, hệ thống hiệu ứng trạng thái (`StunStatusEffect`, `DotStatusEffect`, `ShieldStatusEffect`...), kỹ năng từng tướng, nạp trước tài nguyên ở `LoadingScene` |
| Game (công cụ Editor) | Các script trong `Assets/Editor` giúp dựng scene và đồng bộ cấu hình (ví dụ `SetupFormationUIUtility`, `HeroConfigSyncEditor`, `ItemConfigSyncEditor`) |
| Backend game | Cloud Functions trong `functions/modules` (battle, equipment, gacha, giftcode, hero, item, mail, server) |
| Web frontend (TypeScript) | Trang chủ, trang Admin, trang Manager, trình soạn blog TipTap, quản lý gacha, sự kiện, giftcode, thư và dữ liệu người chơi |
| Web backend (NestJS) | 9 module cùng DTO, kiểm tra dữ liệu đầu vào và xử lý tải file lên R2 |
| Bảo mật | Hai bộ Firestore Rules (`firestore.rules`, `firestore.server.rules`) |
| Kiểm thử và CI | Unit test Vitest (11 file backend, 17 file frontend) và workflow GitHub Actions |

### 18.2 Tài liệu
- File luật cho agent: `AGENTS.md` và 7 file trong `.agents/rules` của game, `.agents/rules/project_rules.md` của web.
- Tài liệu thiết kế trong `Docs/`: `Firebase_Architecture_Blueprint`, `Gacha_Banner_Architecture_Blueprint`, `Bao_Cao_Tien_Do_Formation_Gacha`.
- File báo cáo này.

### 18.3 Nội dung và tài nguyên
- Văn bản trong giao diện, mô tả vật phẩm, nội dung mẫu cho blog và tin tức.
- Dữ liệu mẫu (`mockManagerData.ts`, nạp mẫu vật phẩm qua `seed-samples`).
- Prompt tạo ảnh texture cho hiệu ứng VFX theo quy trình trong `vfx_texture_generation_and_integration.md`. Ảnh được tạo bằng công cụ sinh ảnh rồi người dùng đưa vào Unity.
- Template HTML của sự kiện web (`vov-event-layout.html`, `vov-event-crimson.html`) và cầu nối `VoVBridge.jslib`.

### 18.4 Phần AI không tạo ra
- Ý tưởng game, cốt truyện (vùng đất Veyra, nhân vật Chủ Huy), thiết kế tướng và cân bằng chỉ số.
- Việc cấu hình trong Unity Editor: tạo Prefab, gắn tham chiếu Inspector, Material, Animator. AI chỉ hướng dẫn từng bước.
- Mô hình 3D, hình ảnh gốc (`Assets/Creepy_Cat`, ảnh nhân vật và nền trong `frontend/public/images`) và các SDK bên thứ ba (Firebase, Google Sign-In).
- Quyết định kiến trúc, quyền hạn, bảo mật, và việc duyệt mã trước khi commit.

### 18.5 Kiểm soát chất lượng với nội dung AI tạo ra
- Chạy thử trong Unity và trình duyệt, đọc diff trước khi commit.
- CI chạy lint, build và test mỗi lần push.
- Firestore Rules khóa ghi từ client, nên lỗi hoặc gian lận phía client không ghi được vào dữ liệu gameplay.
- Các lỗi lặp lại được ghi thành luật để AI không tái phạm.

---

# TỔNG KẾT CHUNG

| Hạng mục | Trạng thái |
|---|---|
| Game: Sảnh chính (Avatar, Level, Thể lực, Vàng, Kim Cương) | Hoàn thành |
| Game: Bản đồ vượt ải PVE (ải thường, tinh anh, 1-3 sao, rương mốc sao) | Hoàn thành |
| Game: Hệ thống cốt truyện (khung thoại, Typewriter, chuyển cảnh) | Hoàn thành |
| Game: Hệ thống hướng dẫn tân thủ (Masking, 4 bước, lưu Firestore) | Hoàn thành |
| Web: Trang chủ và trang người chơi | Hoàn thành |
| Web: Backend NestJS (9 module) | Hoàn thành |
| Web: Admin (tài khoản, phân quyền, server, log) | Hoàn thành |
| Web: Manager (nội dung, dữ liệu game, gacha, sự kiện, giftcode, hỗ trợ) | Hoàn thành |
| Web: CI/CD và unit test | Hoàn thành |
| Web: Hệ thống phiếu hỗ trợ (Ticket) | Chưa hoàn thành |
| Ứng dụng AI Agent (file luật, quy trình prompt, tài liệu thiết kế) | Hoàn thành |
