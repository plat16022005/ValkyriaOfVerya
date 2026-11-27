# TRƯỜNG ĐẠI HỌC CÔNG NGHỆ KỸ THUẬT TP.HCM
## KHOA CÔNG NGHỆ THÔNG TIN
### BỘ MÔN CÔNG NGHỆ PHẦN MỀM

---

**PHẠM LÊ ANH TUẤN: 23110356**

**Đề tài:**

# XÂY DỰNG HỆ THỐNG GAME TURN-BASED VỚI UNITY

**TIỂU LUẬN CHUYÊN NGÀNH**

**Giáo viên hướng dẫn:**  
ThS. Nguyễn Trần Thi Văn

**KHÓA 2023 - 2027**

---

# NHIỆM VỤ THỰC HIỆN TIỂU LUẬN CHUYÊN NGÀNH

- **Họ tên SV:** Phạm Lê Anh Tuấn
- **MSSV:** 23110356
- **Chuyên ngành:** Công nghệ phần mềm
- **Tên đề tài:** Xây dựng hệ thống game Turn-based với Unity

## Nội dung thực hiện:

---

## I. Ứng dụng Game

### 1. Lý thuyết
- Tìm hiểu tổng quan về Unity 3D, Universal Render Pipeline (URP) và quy trình phát triển game bằng Unity.
- Tìm hiểu các nguyên lý lập trình hướng đối tượng (OOP), nguyên tắc thiết kế SOLID, các Design Pattern, kiến trúc phân tầng (MVC, Service – Repository) và ngôn ngữ mô hình hóa UML trong thiết kế hệ thống phần mềm.
- Tìm hiểu nguyên tắc bảo mật "Never Trust the Client" và kiến trúc ủy quyền máy chủ (Server-Authoritative) thông qua Firebase Cloud Functions và Firestore Security Rules để chống chỉnh sửa dữ liệu trái phép từ phía người chơi.
- Tìm hiểu kiến trúc, cơ chế điều phối lượt và cách tổ chức hệ thống chiến đấu theo lưới (Grid-based) trong game Turn-based.
- Tìm hiểu phương pháp quản lý, lưu trữ dữ liệu bằng Cloud Firestore, xử lý nghiệp vụ phía máy chủ với Firebase Cloud Functions và thiết lập quy tắc bảo mật (Firestore Security Rules).
- Tìm hiểu Firebase Authentication, cơ chế xác thực người dùng và phân quyền truy cập dữ liệu.
- Tìm hiểu các công cụ và quy trình hỗ trợ dựng, chỉnh sửa, tối ưu mô hình 3D, Animation và hiệu ứng hình ảnh (VFX) phục vụ phát triển game.

### 2. Thực hành
Xây dựng game Turn-based với Unity có các tính năng chính sau:

- **Hệ thống tài khoản và phiên truy cập:**
  - Đăng ký và đăng nhập tài khoản bằng Email/Password.
  - Đăng nhập bằng tài khoản Google.
  - Lựa chọn máy chủ (Server), kiểm tra cấu hình hệ thống và điều khoản sử dụng.
  - Đăng xuất và quản lý phiên đăng nhập của người chơi.

- **Hệ thống quản lý nhân vật và trang bị:**
  - Hiển thị thông tin, vai trò, kỹ năng và chỉ số chi tiết của nhân vật.
  - Nâng cấp cấp độ (Level), nâng bậc phẩm chất (Quality) và nâng sao (Star) cho nhân vật.
  - Quản lý, trang bị, tháo gỡ và cường hóa vật phẩm/trang bị.
  - Tính toán và cập nhật chỉ số nhân vật theo cấp độ, phẩm chất và trang bị.

- **Hệ thống đội hình (Formation):**
  - Lựa chọn nhân vật tham gia chiến đấu.
  - Kéo thả, sắp xếp vị trí nhân vật trên lưới đội hình chiến đấu.
  - Quản lý số lượng nhân vật và lưu trữ cấu hình đội hình.

- **Hệ thống chọn chế độ chiến đấu và vượt ải:**
  - Xây dựng giao diện lựa chọn chế độ chiến đấu (Cốt truyện/Chiến dịch, Đấu trường, Đột kích).
  - Quản lý bản đồ chương (Chapter), danh sách màn chơi (Stage) và trạng thái mở khóa.
  - Hiển thị mục tiêu màn chơi, điều kiện đạt sao, lực chiến đề cử, năng lượng tiêu hao và phần thưởng vượt ải.
  - Đánh giá số sao đạt được, tích lũy tiến trình sao của chương và nhận thưởng rương mốc sao.

- **Hệ thống chiến đấu Turn-based:**
  - Khởi tạo trận chiến trên lưới (Battle Grid) giữa đội hình người chơi và Enemy theo màn chơi (Campaign/Stage).
  - Xây dựng hàng đợi lượt đánh (Turn Queue) và cơ chế xác định thứ tự lượt.
  - Quản lý tài nguyên chiến đấu gồm Điểm kỹ năng (Skill Point) và Nộ khí (Rage).
  - Thực hiện hành động trong lượt: đánh thường, kỹ năng chủ động, kỹ năng tối thượng (Ultimate) và xác định phạm vi mục tiêu (Target Scope).
  - Xây dựng cơ chế tính toán sát thương, hồi phục và xử lý hiệu ứng trạng thái (Buff/Debuff, Khiên, Choáng, sát thương theo thời gian).
  - Hỗ trợ các tiện ích chiến đấu: Tự động đánh (Auto-Battle), tăng tốc độ trận đấu (Speed Up), bỏ qua trận đấu (Skip) và bảng thống kê sát thương.
  - Xử lý điều kiện thắng, thua, kết thúc trận đấu và trao thưởng vượt ải.

- **Hệ thống cửa hàng (Shop), chiêu mộ (Gacha) và tiện ích:**
  - Xây dựng hệ thống cửa hàng (Shop) cho phép mua vật phẩm, trang bị và tài nguyên bằng tiền tệ trong game.
  - Xây dựng hệ thống chiêu mộ nhân vật (Gacha Banner) theo tỷ lệ cấu hình.
  - Quản lý túi đồ (Inventory), hộp thư hệ thống (Mailbox) và nhập mã quà tặng (Giftcode).

- **Hệ thống dữ liệu và đồng bộ:**
  - Lưu trữ cấu hình tĩnh của game bằng `ScriptableObject` kết hợp dữ liệu từ Cloud Firestore.
  - Lưu trữ và đồng bộ thông tin tài khoản, nhân vật, trang bị, túi đồ và tiến trình vượt ải của người chơi trên Firebase.

- **Hệ thống giao diện và hiệu ứng:**
  - Xây dựng giao diện đăng nhập, sảnh chính (Lobby), quản lý nhân vật, túi đồ, cửa hàng, chiêu mộ, chọn màn chơi, đội hình và chiến đấu.
  - Hiển thị thanh máu, nộ khí, hiệu ứng kỹ năng (VFX), sát thương nổi (Floating Damage Text) và kết quả trận đấu.

- **Tối ưu và kiểm thử:**
  - Kiểm thử các chức năng và luồng nghiệp vụ của game.
  - Kiểm tra tính chính xác, toàn vẹn và bảo mật dữ liệu khi đồng bộ với Firebase.
  - Tối ưu hiệu năng, nạp trước tài nguyên (Preload/Cache) và quản lý chuyển cảnh trong game.

---

## II. Hệ thống Web

### 1. Lý thuyết
- Tìm hiểu kiến trúc ứng dụng Web 3 tầng (3-Tier Client–Server) tách biệt giữa Frontend (Next.js App Router, React) và Backend RESTful API (NestJS) theo nguyên tắc tách biệt giao diện và xử lý nghiệp vụ.
- Tìm hiểu kiến trúc hướng thành phần (Component-Based Architecture) ở phía Frontend và kiến trúc phân mô-đun nhiều lớp (Modular Layered Architecture: Controller – DTO/Validation – Business Service – Integration) kết hợp Dependency Injection (DI) ở phía Backend.
- Tìm hiểu cơ chế xác thực người dùng bằng Firebase Authentication (JWT / ID Token) và mô hình phân quyền truy cập chi tiết 2 cấp độ theo vai trò (Fine-grained RBAC: User/Player, Manager, Admin).
- Tìm hiểu kiến trúc cơ sở dữ liệu đa phân vùng (Master–Shard Multi-Database) trên Cloud Firestore và giải pháp lưu trữ đối tượng đám mây bằng Cloudflare R2 (Presigned URL, S3 API).
- Tìm hiểu cơ chế tích hợp Facebook Graph API để quản lý bài đăng truyền thông và tự động phản hồi bình luận trên mạng xã hội.
- Tìm hiểu cơ chế nhúng và giao tiếp hai chiều (`window.postMessage`) giữa nền tảng Web và khung trò chơi sự kiện (Unity WebGL Iframe).
- Tìm hiểu kiến trúc ghi nhận nhật ký kiểm toán 2 cấp độ (Hybrid Audit Logs) và phương pháp thống kê dữ liệu chuỗi thời gian (Time-series Analytics).

### 2. Thực hành
Xây dựng hệ thống Web cổng thông tin và quản trị vận hành được phân chia theo các tác nhân (Actor) chính sau:

- **Phân hệ dành cho Người dùng / Người chơi – User (Player):**
  - Đăng ký, đăng nhập tài khoản bằng Email/Password hoặc tài khoản Google; khôi phục mật khẩu và đăng xuất.
  - Xem và quản lý thông tin hồ sơ cá nhân, mã định danh (UID) và trạng thái tài khoản.
  - Tra cứu thông tin trên cổng trang chủ: giới thiệu nhân vật.
  - Theo dõi danh sách tin tức, thông báo sự kiện và đọc chi tiết các bài viết Blog.
  - Tham gia các sự kiện tương tác và chơi trực tiếp Minigame WebGL ngay trên trình duyệt.
  - Thực hiện nhiệm vụ sự kiện, nhập mã mời bạn bè để nhận lượt chơi.
  - Quản lý kho vật phẩm trúng thưởng trên Web và chọn máy chủ/nhân vật để nhận phần thưởng.
  - Tạo và gửi phiếu báo lỗi / yêu cầu hỗ trợ (Support Ticket), theo dõi trạng thái xử lý và nhận phản hồi từ hệ thống.

- **Phân hệ dành cho Quản lý vận hành – Manager (Thực hiện các chức năng theo quyền hạn được Admin cấp):**
  - Quản lý Blog & Tin tức: soạn thảo, chỉnh sửa, lưu bản nháp, xuất bản hoặc xóa bài viết.
  - Quản lý Fanpage Facebook: theo dõi chỉ số tương tác (lượt thích, bình luận, chia sẻ), đăng bài trực tiếp từ Web lên Fanpage và cấu hình/bật tắt Bot tự động trả lời bình luận.
  - Quản lý dữ liệu nhân vật và vật phẩm: thêm mới, chỉnh sửa, xóa thông tin nhân vật, cân bằng chỉ số/kỹ năng; quản lý danh mục vật phẩm, nguyên liệu và trang bị.
  - Quản lý sự kiện chiêu mộ (Banner Gacha): tạo mới, nhân bản mùa phát hành, cấu hình thời gian, chi phí, tỷ lệ rơi, cơ chế bảo hiểm (Pity), tải ảnh Banner và bật/tắt trạng thái hoạt động.
  - Quản lý sự kiện Minigame Web: khởi tạo sự kiện, tải lên và hợp nhất gói tài nguyên trò chơi (`.html`/`.zip`), cấu hình nhiệm vụ và phần thưởng.
  - Quản lý mã quà tặng (Giftcode): tạo mã dùng chung, sinh hàng loạt lô mã dùng 1 lần, thiết lập phần thưởng, thời hạn, phạm vi máy chủ và bật/tắt mã.
  - Hỗ trợ người chơi (Hòm thư hệ thống): soạn và gửi thư thông báo, thư đền bù cá nhân hoặc phát quà toàn máy chủ; thu hồi và xóa thư hệ thống.
  - Quản lý dữ liệu người chơi theo từng cụm máy chủ: tra cứu hồ sơ nhân vật, cấp độ, lực chiến, số dư tiền tệ, kho tướng, trang bị, tiến trình vượt ải, kiểm tra túi đồ và xóa/thu hồi vật phẩm của người chơi.
  - Tiếp nhận và xử lý phiếu báo lỗi (Ticket): nhận Ticket được chuyển từ Admin, kiểm tra dữ liệu và xem nhật ký hoạt động (Log) của người chơi tại máy chủ để xác minh nguyên nhân, quyết định phương án giải quyết, thực hiện xử lý lỗi (thu hồi vật phẩm lỗi, khôi phục hoặc gửi quà đền bù qua hòm thư) và cập nhật kết quả đóng Ticket.

- **Phân hệ dành cho Quản trị viên cấp cao – Admin:**
  - Quản lý tài khoản người dùng: tìm kiếm, lọc danh sách tài khoản, khóa/mở khóa tài khoản vi phạm kèm lý do.
  - Thống kê người dùng: theo dõi số lượng tài khoản theo phương thức đăng ký (Email, Google, Guest) và biểu đồ tăng trưởng người chơi mới theo ngày.
  - Quản lý phân quyền quản trị (RBAC): cấp và thu hồi quyền hạn chi tiết 2 cấp độ (Nhóm chức năng lớn và từng quyền thao tác con) cho tài khoản Manager.
  - Quản lý hạ tầng và đa máy chủ: theo dõi trạng thái cụm máy chủ, tự động khởi tạo máy chủ mới, bật/tắt chế độ bảo trì từng máy chủ hoặc toàn hệ thống, phát thông báo khẩn (Broadcast).
  - Cấu hình hệ thống và pháp lý: quản lý thông tin cấu hình chung, phiên bản ứng dụng; biên tập và cập nhật phiên bản Điều khoản dịch vụ & Chính sách bảo mật.
  - Giám sát nhật ký hoạt động (Audit Logs): tra cứu độc quyền lịch sử thao tác quản trị và vận hành được phân tách theo từng phân hệ nghiệp vụ.
  - Quản lý và điều phối phiếu báo lỗi (Support Ticket): tiếp nhận, xem danh sách các Ticket báo lỗi từ người dùng, phân loại mức độ ưu tiên, chỉ định/chuyển giao Ticket cho Manager phụ trách xử lý và giám sát tiến độ giải quyết.

- **Hệ thống dữ liệu và lưu trữ đám mây:**
  - Xử lý nghiệp vụ, xác thực phân quyền và truy xuất dữ liệu thông qua Backend API (NestJS) kết nối với Cloud Firestore.
  - Tải lên, hợp nhất và phân phối hình ảnh, gói tài nguyên sự kiện thông qua đám mây Cloudflare R2.

- **Hệ thống giao diện, tối ưu và kiểm thử:**
  - Xây dựng giao diện Web tách biệt theo 3 phân hệ (User Portal, Manager Portal, Admin Control) tương thích đa thiết bị.
  - Kiểm thử các chức năng, API, quy tắc phân quyền bảo mật và tối ưu tốc độ tải trang trên trình duyệt.
