# Quy Tắc Kiến Trúc Firebase: Firestore & Cloud Functions

Quy tắc này áp dụng cho toàn bộ dự án **ValkyriaOfVerya** khi làm việc với tầng Dữ liệu (Repository), Firebase Firestore và Cloud Functions.

---

## 1. Quy Tắc Ghi Dữ Liệu (Write Operations) - BẮT BUỘC QUA CLOUD FUNCTION
- **Bắt buộc**: Bất cứ khi nào cần ghi, tạo mới, cập nhật hoặc xóa dữ liệu trên Firestore, **PHẢI tạo Cloud Function (Callable `onCall`)** trên server để thực thi thông qua Firebase Admin SDK.
- **Tầng Repository trong Unity**:
  - Các Repository không được gọi trực tiếp `SetAsync`, `UpdateAsync`, `DeleteAsync`, `RunTransactionAsync` của Firestore SDK.
  - Repository bắt buộc phải ủy thác (gọi) Cloud Function tương ứng thông qua `FirebaseFunctionsCaller` (hoặc cơ chế tương đương).
  - Giữ nguyên chữ ký Interface của Repository (`I*Repository`) để các Service tầng trên không bị phá vỡ.
- **Mục tiêu**: Bảo vệ kinh tế game (chống cheat/hack), đảm bảo tính nguyên tử (Atomic Transactions cho Counter/Guest/Quà tặng), và quản lý xác thực tập trung.

---

## 2. Quy Tắc Đọc Dữ Liệu (Read Operations) - LINH HOẠT THEO TÍNH CHẤT DỮ LIỆU
Việc đọc dữ liệu được quyết định dựa trên bản chất của loại dữ liệu đó:

1. **Đọc trực tiếp từ Firestore SDK (`GetSnapshotAsync`)**:
   - Áp dụng cho: Cấu hình game (`GameInfo/Information`), hồ sơ người chơi cá nhân (`Users/{userId}`), dữ liệu cần tốc độ tải tức thì, dữ liệu cần bộ nhớ đệm ngoại tuyến (Offline Cache).
   - Tối ưu chi phí và loại bỏ hoàn toàn độ trễ Cold Start của Cloud Functions.

2. **Tạo Cloud Function để đọc (`onCall` / `onRequest`)**:
   - Áp dụng cho: 
     - Dữ liệu cần lọc hoặc che giấu thông tin nhạy cảm trước khi trả về client (Data Sanitization).
     - Dữ liệu tổng hợp phức tạp (Aggregation), ghép nhiều nguồn, tính toán chỉ số trước khi trả về (ví dụ: Bảng xếp hạng Leaderboard, lịch sử trận đấu).
     - Dữ liệu cần đối soát điều kiện chống gian lận trước khi tiết lộ quà thưởng bí mật.

---

## 3. Quản Lý Role & Phân Quyền (RBAC)
- Toàn bộ quyền hạn (`player`, `manager`, `admin`) được quản lý trong hệ sinh thái Firebase.
- **Token Auth**: Sử dụng Firebase Custom Claims (`request.auth.token.role`) để phân quyền 0ms trong `firestore.rules` và Web Router.
- **Firestore Document**: Lưu trường `Role` trong `Users/{userId}` để quản trị viên có thể xem và chỉnh sửa trực tiếp trên Firebase Console Web.
- **Đồng bộ tự động**: Duy trì Trigger `onDocumentWritten("Users/{userId}")` trong Cloud Functions để tự động nạp Custom Claim ngay khi trường `Role` bị thay đổi trên Firestore.
- **Mặc định**: Mọi tài khoản tạo mới luôn có `Role = "player"`.
