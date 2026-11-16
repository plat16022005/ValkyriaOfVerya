# Kiến Trúc Bắt Buộc: MVC + Service + Repository (Valkyria of Verya)

Quy tắc này là **QUY CHUẨN KIẾN TRÚC TỐI CAO** áp dụng cho toàn bộ mã nguồn C# (Unity Client) và Backend (Firebase Cloud Functions) của dự án.
Mọi AI Agent và lập trình viên khi làm việc bắt buộc phải tuân thủ nghiêm ngặt mô hình phân tách trách nhiệm 5 tầng dưới đây.

---

## 1. SƠ ĐỒ LUỒNG ĐIỀU PHỐI TỔNG THỂ (DATA & CONTROL FLOW)

```
       ┌────────────────────────────────────────────────────────┐
       │                      NGƯỜI DÙNG                        │
       └──────────────────────────┬─────────────────────────────┘
                                  │ (Tương tác click, nhập liệu)
                                  ▼
 ┌─────────────────────────────────────────────────────────────────────────────┐
 │                                   VIEW                                      │
 │ - Nhiệm vụ: Đưa dữ liệu ra màn hình (TextMeshPro, Slider, Image, VFX, Anim)  │
 │ - Bắt sự kiện người dùng và bắn C# Event (OnLoginClick, OnUpgradeClick...)   │
 │ - TUYỆT ĐỐI CẤM: Gọi Service, gọi Repository, gọi Firebase, xử lý logic     │
 └───────────────────────────────┬─────────────────────────────────────────────┘
                                 │ (Bắn Event)
                                 ▼
 ┌─────────────────────────────────────────────────────────────────────────────┐
 │                                CONTROLLER                                   │
 │ - Nhạc trưởng điều phối: Lắng nghe Event từ View                            │
 │ - GỌI SERVICE để thực thi logic nghiệp vụ (Kiểm tra, tính toán)             │
 │ - GỌI VIEW để cập nhật giao diện (ShowLoading, UpdateUI, ShowError...)      │
 └───────────────────────────────┬─────────────────────────────────────────────┘
                                 │ (Ủy thác nghiệp vụ)
                                 ▼
 ┌─────────────────────────────────────────────────────────────────────────────┐
 │                                  SERVICE                                    │
 │ - Chứa toàn bộ LOGIC XỬ LÝ NGHIỆP VỤ (Business Logic, Tính toán, State)    │
 │ - Quản lý trạng thái trong bộ nhớ RAM (PlayerDataManager, SessionManager)   │
 │ - TUYỆT ĐỐI CẤM: Gọi trực tiếp Firebase SDK thô                             │
 │ - BẮT BUỘC: Giao tiếp với dữ liệu thông qua REPOSITORY                      │
 └───────────────────────────────┬─────────────────────────────────────────────┘
                                 │ (Yêu cầu dữ liệu)
                                 ▼
 ┌─────────────────────────────────────────────────────────────────────────────┐
 │                                REPOSITORY                                   │
 │ - Tầng DUY NHẤT chịu trách nhiệm tương tác với FIREBASE                     │
 │ - Có Interface (I*Repository) và Singleton (*Repository.Instance)           │
 └───────────────────────┬─────────────────────────────┬───────────────────────┘
                         │                             │
    (GHI hoặc ĐỌC nhạy cảm)                           (Chỉ ĐỌC cấu hình tĩnh)
                         ▼                             ▼
       ┌──────────────────────────────────┐   ┌────────────────────────────────┐
       │          CLOUD FUNCTION          │   │      FIRESTORE CLIENT SDK      │
       │  (Bắt buộc khi GHI dữ liệu;      │   │  (Chỉ đọc cấu hình công khai:  │
       │  Ưu tiên khi ĐỌC dữ liệu nhạy    │   │  GameInfo, ServerList public)  │
       │  cảm, tài sản, đối soát chống    │   │                                │
       │  gian lận qua Admin SDK)         │   │                                │
       └──────────────────────────────────┘   └────────────────────────────────┘
```

---

## 2. QUY TẮC CHI TIẾT TỪNG TẦNG

### A. Tầng MODEL (`Assets/Scripts/Model/`)
* **Chức năng**: Chứa các đối tượng dữ liệu thuần túy (POCO / DTO).
* **Đặc điểm**:
  * Hỗ trợ attributes: `[Serializable]`, `[FirestoreData]`, `[FirestoreProperty]`.
  * Có hàm chuyển đổi an toàn: `FromDictionary(IDictionary<string, object> dict)`.
* **Cấm kỵ**: Tuyệt đối KHÔNG chứa code gọi mạng, không chứa logic nghiệp vụ, không tham chiếu tới View hay Controller.
* **⚠️ NGUYÊN TẮC VÀNG: TÁI SỬ DỤNG & ĐỒNG NHẤT DỮ LIỆU (SINGLE MODEL POLICY)**:
  * **Rà soát Model trước tiên**: Trước khi định nghĩa bất kỳ class dữ liệu nào để lưu trữ nội bộ (trong RAM, Singleton như `PlayerDataManager`) hoặc up/sync lên Firestore, **BẮT BUỘC** phải rà soát trong thư mục `Assets/Scripts/Model/` xem đã có class nào phù hợp chưa:
    * **Nếu ĐÃ CÓ** (ví dụ `UserHeroData`): Bắt buộc phải tái sử dụng và mở rộng trực tiếp class đó (thêm attributes `[FirestoreData]`, `[FirestoreProperty]`, hàm `FromDictionary`), **TUYỆT ĐỐI CẤM** tạo thêm class DTO/POCO trùng lặp (như lỗi tự tạo `PlayerHeroEntry` trong khi đã có sẵn `UserHeroData`) gây phân mảnh và phải viết code chuyển đổi qua lại.
    * **Nếu CHƯA CÓ**: Lúc này mới được tạo class Model mới trong `Assets/Scripts/Model/`.
  * **Dùng chung 1 Class duy nhất (Single Model)**: Dữ liệu dùng để lưu trữ trong game (RAM / Singleton / Service) và dữ liệu dùng để đồng bộ / up lên Firestore **BẮT BUỘC PHẢI DÙNG CHUNG MỘT CLASS DUY NHẤT**. Tuyệt đối không tạo 2 class khác nhau cho cùng một loại thực thể dữ liệu.

---

### B. Tầng VIEW (`Assets/Scripts/View/` hoặc `Assets/Scripts/UI/.../View/`)
* **Chức năng**: **CHỊU TRÁCH NHIỆM ĐƯA RA MÀN HÌNH**.
  * Cập nhật các thành phần UI: Text, Slider, Image, Canvas, VFX, Animations.
  * Bắt sự kiện UI (Button click, Toggle, Input) và phát ra ngoài bằng C# `event Action`.
* **Cấm kỵ**:
  * **CẤM** gọi trực tiếp `Service`.
  * **CẤM** gọi `Repository`.
  * **CẤM** gọi Firebase.
  * **CẤM** chứa logic tính toán nghiệp vụ (kinh tế game, công thức sát thương, trừ vàng/ngọc...).

---

### C. Tầng CONTROLLER (`Assets/Scripts/Controller/` hoặc `Assets/Scripts/UI/.../Controller/`)
* **Chức năng**: **ĐIỀU PHỐI GIỮA VIEW VÀ SERVICE**.
  * Lắng nghe sự kiện từ View (ví dụ: `view.OnSubmitLogin += HandleLogin`).
  * Gọi **Service** để thực thi logic nghiệp vụ tương ứng.
  * Nhận kết quả từ Service và gọi lại các phương thức công khai của **View** để hiển thị phản hồi (ví dụ: `view.SetStatus()`, `view.ShowPopupError()`).
* **Ví dụ mẫu**:
  ```csharp
  public class AuthController : MonoBehaviour
  {
      [SerializeField] private LoginSceneView view;
      [SerializeField] private FirebaseAuthService authService; // Service

      private void Start()
      {
          view.OnSubmitLogin += HandleLogin; // Lắng nghe View
      }

      private void HandleLogin(string email, string password)
      {
          view.ShowLoading(true); // Gọi View hiển thị
          authService.SignInWithEmail(email, password, // Gọi Service xử lý
              onSuccess: user => {
                  view.ShowLoading(false);
                  view.OpenEnterGame(); // Gọi View cập nhật
              },
              onFailure: error => {
                  view.ShowLoading(false);
                  view.ShowErrorDialog(error); // Gọi View báo lỗi
              }
          );
      }
  }
  ```

---

### D. Tầng SERVICE (`Assets/Scripts/Service/`)
* **Chức năng**: **CHỨA TOÀN BỘ LOGIC XỬ LÝ NGHIỆP VỤ (BUSINESS LOGIC)**.
  * Xử lý thuật toán, kiểm tra hợp lệ dữ liệu (validation), logic chiến đấu, tiến trình tải màn chơi.
  * Quản lý trạng thái bộ nhớ RAM trong phiên chơi (`PlayerDataManager.Instance`, `PlayerSessionManager.Instance`).
  * Cung cấp các C# Observer Events (`OnWalletUpdated`, `OnProfileUpdated`) để các hệ thống khác đăng ký lắng nghe khi dữ liệu thay đổi.
* **Cấm kỵ**:
  * **CẤM Service gọi trực tiếp Firebase SDK thô** (`FirebaseFirestore.DefaultInstance.Collection(...)`).
  * Bất cứ khi nào Service cần đọc hoặc ghi dữ liệu Firebase, **BẮT BUỘC PHẢI GỌI QUA REPOSITORY**.

---

### E. Tầng REPOSITORY (`Assets/Scripts/Repository/`)
* **Chức năng**: **TẦNG DUY NHẤT TƯƠNG TÁC VỚI FIREBASE**.
  * Đóng gói toàn bộ logic truy xuất dữ liệu Firebase, che giấu chi tiết mạng khỏi các tầng trên.
  * Luôn định nghĩa Interface (`I*Repository`) đi kèm Singleton implementation (`*Repository.Instance`).

#### ⚠️ QUY TẮC FIREBASE TRONG REPOSITORY (BẮT BUỘC KHẮC GHI):

1. **KHI CÓ DỮ LIỆU CẦN GHI $\rightarrow$ BẮT BUỘC PHẢI TẠO CLOUD FUNCTION**:
   * Mọi hành động: Tạo tài khoản, khởi tạo tân thủ, tăng/giảm Vàng, Kim cương, Thể lực, nhận thưởng trận chiến, quay gacha, nâng cấp tướng, đổi trang bị... **TUYỆT ĐỐI CẤM GHI TỪ CLIENT** (`SetAsync`, `WriteBatch` bị cấm).
   * **Bắt buộc** phải tạo Cloud Function (`onCall`) trong `functions/modules/` chạy qua Firebase Admin SDK.
   * Repository phía Client chỉ gửi request thông qua `FirebaseFunctionsCaller.CallFunction(...)`.

2. **KHI ĐỌC DỮ LIỆU**:
   * **Dữ liệu quan trọng, nhạy cảm (Tài sản, Ví tiền, Kho tướng, Thông tin bảo mật, Bảng xếp hạng chống gian lận)**:
     * **NÊN / BẮT BUỘC VIẾT CLOUD FUNCTION** để Server xác thực quyền (`request.auth.uid`), lọc dữ liệu nhạy cảm (Sanitization) và đối soát trước khi trả về.
   * **Dữ liệu cấu hình công khai, tĩnh (GameInfo, ServerList public, GachaBanners, HeroConfigs, ItemConfigs)**:
     * Được phép đọc trực tiếp từ Firestore SDK (`GetSnapshotAsync`) qua Repository để tối ưu độ trễ (0ms Cold Start) và hỗ trợ Offline Cache.
     * **Lưu ý Zero-Trust**: Dữ liệu nạp vào Singleton phía Client (`SystemConfigManager`, `PlayerDataManager`...) **chỉ dùng để hiển thị UI**. Mọi logic xử lý thật (quay Gacha, nhận thưởng, kiểm tra sở hữu tướng/vật phẩm, tính lực chiến) trên Cloud Function bắt buộc phải đọc lại bản gốc trực tiếp từ Firestore qua Admin SDK, và các document công khai không được chứa metadata quản trị nhạy cảm (như email `UpdatedBy`).

---

## 3. CHECKLIST KIỂM TRA NHANH MỖI KHI VIẾT CODE

Trước khi tạo hoặc chỉnh sửa bất kỳ module nào:
- [ ] **Model (Single Model Policy)**: Đã kiểm tra trong `Assets/Scripts/Model/` để tái sử dụng class có sẵn chưa? Dữ liệu lưu trữ nội bộ (RAM/Singleton) và dữ liệu đồng bộ lên Firestore có đang dùng chung 1 class duy nhất không?
- [ ] **View**: Có đang chỉ thuần túy làm nhiệm vụ hiển thị và phát event không? (Không được chứa logic, không gọi Service/Firebase).
- [ ] **Controller**: Có đóng vai trò gọi Service xử lý rồi gọi View cập nhật không?
- [ ] **Service**: Có chứa logic nghiệp vụ và gọi dữ liệu thông qua Repository không? (Cấm gọi raw Firebase).
- [ ] **Repository**: Có là nơi duy nhất tương tác với Firebase không?
- [ ] **Ghi Firebase**: Đã tạo Cloud Function trong `functions/modules/` cho thao tác ghi chưa? (Cấm ghi trực tiếp từ Client).
- [ ] **Đọc dữ liệu nhạy cảm**: Đã viết Cloud Function để bảo mật dữ liệu nhạy cảm chưa?
- [ ] **Zero-Trust Singleton**: Singleton trên Client có chỉ đóng vai trò hiển thị UI không? Cloud Function có tự đọc cấu hình gốc từ Firestore và đối soát quyền sở hữu thay vì tin tham số từ Client gửi lên không?

