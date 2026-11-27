---
description: Quy tắc bắt buộc tuân thủ kiến trúc 5 lớp (MVC + Service + Repository) khi viết hoặc sửa code trong dự án Valkyria of Verya.
---

# Quy Tắc Kiến Trúc: MVC + Service + Repository (5-Layer Strict Architecture)

Mọi tính năng mới hoặc việc chỉnh sửa, refactor tính năng cũ trong dự án **BẮT BUỘC** phải tuân thủ nghiêm ngặt kiến trúc 5 lớp chuẩn dưới đây. Tuyệt đối **KHÔNG** viết gộp logic UI, Business Logic và Database/Network vào chung một file MonoBehaviour.

---

## 1. Sơ Đồ Luồng Dữ Liệu (Data & Control Flow)

```text
[ View ] <──(Events / Render)──> [ Controller ] ──(Calls)──> [ Service ] ──(Calls)──> [ Repository ] ──> [ Firebase / Cloud Functions / Local Cache ]
                                        ▲                         │
                                        └───(Domain Events)───────┘
```

- **Chiều đi (User Action)**: `View` phát sự kiện (`event Action`) -> `Controller` bắt sự kiện và gọi `Service` -> `Service` xử lý nghiệp vụ và gọi `Repository` -> `Repository` giao tiếp với Firebase / Server.
- **Chiều về (Data Update)**: `Repository` trả Model / phát sự kiện realtime -> `Service` cập nhật cache / tính toán nghiệp vụ và phát Domain Event -> `Controller` nhận dữ liệu và ra lệnh `View` hiển thị (`Render` / `Display`).
- **Nguyên tắc một chiều**: Không một lớp nào được phép đi tắt (skip layer) qua lớp liền kề.

---

## 2. Trách Nhiệm & Điều Cấm Của Từng Lớp

### Lớp 1: Model (`Assets/Scripts/Model/`)
- **Bản chất**: Plain Old C# Object (POCO), `class` hoặc `struct` thuần túy, `[Serializable]`, hoặc `[FirestoreData]`.
- **Trách nhiệm**:
  - Định nghĩa cấu trúc dữ liệu (Hero, Equipment, Item, Mail, Wallet, Config, DTO, ViewData...).
  - Chỉ chứa dữ liệu và các hàm helper tính toán nội tại đơn giản (không phụ thuộc hệ thống bên ngoài).
- **NGHIÊM CẤM**:
  - Không kế thừa `MonoBehaviour`.
  - Không gọi `Service`, `Repository`, `View`, `Controller`, hay `Firebase`.

### Lớp 2: View (`Assets/Scripts/UI/.../*View.cs`, `*SlotView.cs`)
- **Bản chất**: `MonoBehaviour` gắn trên các GameObject UI (Canvas, Panel, Slot, HUD).
- **Trách nhiệm**:
  - Giữ tham chiếu đến các thành phần UI thuần túy (`TextMeshProUGUI`, `TMP_InputField`, `Button`, `Image`, `Slider`, `Toggle`, `ScrollRect`, `Animator`, `GameObject` panel).
  - Cung cấp các hàm public chỉ để cập nhật giao diện (`Render...`, `Display...`, `Set...`, `Show...`, `Hide...`).
  - Lắng nghe thao tác người dùng (`Button.onClick`, `Toggle.onValueChanged`, `IBeginDragHandler`...) và phát ra C# `event Action<...>` cho `Controller`.
- **NGHIÊM CẤM**:
  - **TUYỆT ĐỐI KHÔNG** gọi bất kỳ `*Service.Instance`, `*Repository.Instance`, `PlayerDataManager.Instance`, `SystemConfigManager.Instance`, `PlayerSessionManager.Instance`, hay `Firebase*` nào trong `View`.
  - **TUYỆT ĐỐI KHÔNG** tự ý chuyển Scene (`SceneManager.LoadScene`, `AdditiveSceneNavigator`) hay xử lý logic nghiệp vụ (kiểm tra đủ vàng, tính toán chỉ số nâng cấp, lọc dữ liệu kho đồ từ DB) bên trong `View`.
  - Mọi dữ liệu hiển thị trên `View` phải được `Controller` truyền vào qua tham số hàm.

### Lớp 3: Controller (`Assets/Scripts/UI/.../*Controller.cs`)
- **Bản chất**: `MonoBehaviour` (hoặc Presenter/Controller) đóng vai trò cầu nối điều phối giữa `View` và `Service`.
- **Trách nhiệm**:
  - Tham chiếu tới `View` tương ứng (và tự động tìm/gắn `View` bằng `GetComponent` / `AddComponent` nếu chưa được kéo trong Inspector).
  - Đăng ký (`+=`) trong `OnEnable`/`Start` và hủy đăng ký (`-=`) trong `OnDisable`/`OnDestroy` các sự kiện UI từ `View` cũng như các sự kiện dữ liệu từ `Service`.
  - Khi `View` báo sự kiện thao tác người dùng -> gọi hàm tương ứng ở `Service` và truyền callback kết quả về cho `View` hiển thị.
- **NGHIÊM CẤM**:
  - **TUYỆT ĐỐI KHÔNG** gọi trực tiếp `*Repository.Instance` hoặc `FirebaseAuth` / `FirebaseFirestore` / `FirebaseFunctions`. Mọi truy xuất dữ liệu phải đi qua lớp `Service`.
  - **TUYỆT ĐỐI KHÔNG** giữ tham chiếu trực tiếp đến các thành phần UI con (`TextMeshProUGUI`, `Image`, `Button`, `Slider`, `TMP_InputField`...) để tự đổi `.text`, `.sprite`, `.interactable` trong `Controller`. Phải ủy quyền toàn bộ thao tác UI cho `View`.

### Lớp 4: Service (`Assets/Scripts/Service/`)
- **Bản chất**: Singleton hoặc Service class quản lý Business Logic (nghiệp vụ game) và State/Cache trong phiên chơi.
- **Trách nhiệm**:
  - Chứa toàn bộ quy tắc nghiệp vụ: kiểm tra điều kiện nâng cấp, tính toán preview chỉ số, phân loại vật phẩm, kiểm tra bảo trì/whitelist, quản lý luồng tải dữ liệu người chơi.
  - Gọi một hoặc nhiều `Repository` để đọc/ghi dữ liệu.
  - Phát sự kiện (`event Action`) khi dữ liệu hoặc trạng thái nghiệp vụ thay đổi để các `Controller` cập nhật `View`.
- **NGHIÊM CẤM**:
  - Không biết đến sự tồn tại của `View`, `Controller`, hay các component UI (`UnityEngine.UI`, `TMPro`).
  - Không viết truy vấn Firebase SDK (`FirebaseFirestore.DefaultInstance.Collection(...)`, `HttpsCallableReference`) trực tiếp trong `Service` — việc đó thuộc về `Repository`.

### Lớp 5: Repository (`Assets/Scripts/Repository/`)
- **Bản chất**: Lớp truy cập dữ liệu (Data Access Layer) cài đặt interface `I*Repository`.
- **Trách nhiệm**:
  - Giao tiếp trực tiếp với Firebase Firestore, Firebase Functions (`HttpsCallable`), Firebase Auth, hoặc Local Storage (`PlayerPrefs`, file cache).
  - Chuyển đổi (Parse / Serialize) dữ liệu thô từ Server/Firestore (`IDictionary`, `DocumentSnapshot`) sang các đối tượng `Model` chuẩn trước khi trả về cho `Service`.
  - Quản lý vòng đời của các Realtime Listener (`ListenerRegistration`) và cung cấp hàm hủy (`StopListening`).
- **NGHIÊM CẤM**:
  - Không chứa logic nghiệp vụ game hay tham chiếu đến UI (`View` / `Controller`).

---

## 3. Quy Tắc Tách Cặp View - Controller & Tự Động Kết Nối (Auto-Wiring / Scene Safety)

1. **Mỗi cụm UI phải có cặp `*View` và `*Controller` tách biệt**:
   - Không tạo các file lai ghép kiểu `*UI.cs` vừa giữ `TextMeshProUGUI`/`Button` vừa gọi `*Service.Instance`.
   - Ví dụ chuẩn:
     - `MailboxPanelView.cs` + `MailboxPanelController.cs`
     - `InventoryView.cs` + `InventoryController.cs`
     - `EquipmentPanelView.cs` + `EquipmentPanelController.cs`
     - `HeroLevelUpView.cs` + `HeroLevelUpController.cs`
     - `LobbySceneView.cs` + `LobbySceneController.cs`
2. **Bảo toàn tuyệt đối Scene Setup (Auto-Wiring)**:
   - Khi tạo mới hoặc tách `View` và `Controller`, **BẮT BUỘC** phải viết cơ chế tự động kết nối (`AutoFindReferences()` trong `View`, và `GetComponent<T>() ?? gameObject.AddComponent<T>()` giữa `View` và `Controller` trong `Awake()`) để Scene hoạt động ổn định ngay lập tức mà không bắt người dùng phải gắn lại component hay kéo lại từng tham chiếu trong Unity Inspector.
   - Khi refactor một script đang gắn sẵn trên Scene/Prefab, phải **giữ nguyên GUID** và các `[SerializeField]` đang được serialize trong Scene trên component gốc (hoặc tự động đồng bộ sang component tách ra trong `Awake()`) để không bao giờ làm mất tham chiếu (`Missing Script` hoặc `None` reference) trong Unity Editor.

---

## 4. Checklist Tự Kiểm Tra Trước Khi Hoàn Tất Code UI

Trước khi kết thúc bất kỳ task nào liên quan đến UI, hãy kiểm tra:
- [ ] Trong các file `*View.cs` có bất kỳ từ khóa `Service.Instance`, `Repository.Instance`, `PlayerDataManager.Instance`, `SystemConfigManager.Instance` nào không? (Nếu có -> **VI PHẠM**, phải chuyển sang `Controller`).
- [ ] Trong các file `*Controller.cs` có bất kỳ từ khóa `Repository.Instance` nào không? (Nếu có -> **VI PHẠM**, phải gọi qua `Service`).
- [ ] Trong các file `*Controller.cs` có khai báo `TextMeshProUGUI`, `TMP_Text`, `Image`, `Button`, `Slider` trực tiếp không? (Nếu có -> **VI PHẠM**, phải tách sang `View`).
- [ ] Các sự kiện đăng ký (`+=`) trong `Controller` và `View` đã được hủy đăng ký (`-=`) đầy đủ trong `OnDisable` / `OnDestroy` chưa?
- [ ] Scene và Prefab có tự động chạy ổn định (Auto-Wire component & reference) mà không cần thao tác kéo thả thủ công trong Unity Editor không?
