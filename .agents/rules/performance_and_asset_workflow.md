# Quy Chuẩn Quản Lý Tài Nguyên & Tối Ưu Hiệu Năng Mobile (Performance & Asset Rules)

Tài liệu này ghi nhớ quy tắc bắt buộc về việc tối ưu hiệu năng thiết bị (đặc biệt là dòng Mobile) và kết hợp cơ chế dự phòng an toàn (Safe Fallback).

---

## 1. Nguyên Tắc Cốt Lõi: Nhắc Người Dùng Tạo Bằng Tay
* **Bắt buộc nhắc người dùng tạo thủ công:** Đối với bất kỳ tài nguyên nào (Material, Physic Material, AudioMixer, Sprite Atlas, ScriptableObject, v.v.) mà việc tạo trước bằng tay và gán qua Inspector/Prefab mang lại hiệu năng cao nhất (gom Draw Call Batching, tránh tìm kiếm chuỗi, tránh lỗi Shader Stripping khi build Mobile), AI **BẮT BUỘC PHẢI NHẮC NGƯỜI DÙNG TỰ TẠO TRONG UNITY EDITOR** và hướng dẫn từng bước rõ ràng.
* **Không tự tiện sinh file asset:** Không tự động tạo các file asset ngầm phía sau nếu đó là thứ người dùng nên tự tay tạo và quản lý trong Editor.

---

## 2. Cơ Chế Dự Phòng (Safe Fallback) Phòng Hờ Quên
* **Luôn có đoạn tìm kiếm dự phòng trong code:** Để phòng trường hợp người dùng lỡ quên gán tài nguyên trong Inspector/Prefab, trong code **VẪN PHẢI CÓ** đoạn tìm kiếm dự phòng (ví dụ: `Shader.Find`, nạp fallback sprite, fallback config) để game không bao giờ bị lỗi hiển thị, vỡ đồ họa hay crash lúc chạy.
* **Tối ưu hóa đoạn tìm kiếm dự phòng (Bắt buộc Cache):**
  * Đoạn tìm kiếm dự phòng tuyệt đối không được gọi liên tục mỗi khi spawn hoặc update.
  * Phải sử dụng biến `static` (Shared Cached Instance / Singleton) để **chỉ tìm kiếm đúng 1 lần duy nhất**.
  * Tất cả các đối tượng phát sinh sau đó nếu bị quên gán sẽ dùng chung tài nguyên static này để vẫn duy trì được Draw Call Batching và không gây rác bộ nhớ (Zero Memory Leak).
* **Cảnh báo nhắc nhở:** Khi hệ thống buộc phải kích hoạt đoạn tìm kiếm dự phòng, phải xuất một dòng `Debug.LogWarning` (được bọc trong `#if UNITY_EDITOR`) để nhắc nhở người dùng gán trực tiếp trên Inspector trước khi build game chính thức.

---

## 3. Định Hướng Kiến Trúc Tương Lai: Hệ Thống Tiền Nạp & Làm Ấm VFX (Zero-Hitch VFX Preload & Warmup)

Nhằm loại bỏ triệt để hiện tượng khựng giật (Micro-Stutter / Frame Hitching) khi tướng kích hoạt chiêu thức hoặc nhận hiệu ứng trạng thái (Status Effect / Passive) lần đầu trong trận đấu:

1. **Tiền Nạp Prefab Vào Bộ Nhớ Đệm (Static Prefab Preload & Cache):**
   * Toàn bộ danh sách VFX gắn liền với bộ kỹ năng của các Tướng tham chiến (ví dụ: `VFX/ShieldRing`, `VFX/VFX_ShieldMika`, `VFX_Dash_Tunnel_Default`...) sẽ được nạp trước vào RAM (`static Dictionary<string, GameObject>`) ngay khi tải trận đấu (`Awake` / `Scene Loading`).
   * Tuyệt đối không để `Resources.Load` chạy đồng bộ trên Main Thread giữa lúc combat đang diễn ra gay cấn.

2. **Làm Ấm Shader & GPU Upload (Shader Variant Pre-warm):**
   * Khởi tạo sẵn và cho render ẩn một frame ngoài tầm nhìn (hoặc sử dụng `ShaderWarmup`) trong màn hình tải trận.
   * Đảm bảo card đồ họa (GPU Driver) đã biên dịch xong toàn bộ Shader Variant và đẩy Texture lên VRAM trước khi tiếng còi khai cuộc vang lên.

3. **Cơ Chế Bật/Tắt Thay Vì Sinh/Hủy (Active/Inactive Pooling Cho VFX Bám Thân):**
   * Đối với các hiệu ứng lướt (Dash Aura / Mach Tunnel) hay hào quang bám thân: Tạo sẵn 1 instance ngay lúc Hero vào trận và đặt `SetActive(false)`.
   * Khi lao tới: Bật `SetActive(true)`.
   * Khi hết lướt: Tắt `SetActive(false)`. Loại bỏ 100% chi phí `Instantiate()` và `Destroy()` runtime.

4. **Tránh Nhân Bản Vật Liệu (Zero Material Leaks):**
   * Khi cần đổi màu hiệu ứng thời gian thực (Tinting), sử dụng `MaterialPropertyBlock` thay vì truy cập `renderer.material` để tránh việc Unity tạo bản sao Material trong RAM và phân mảnh bộ nhớ.
