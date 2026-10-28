# Quy Chuẩn Toàn Diện: Tạo Ảnh & Tích Hợp Texture Cho Mọi Thể Loại VFX (Universal VFX Texture Guide)

Tài liệu này là quy chuẩn kỹ thuật độc lập mở rộng, bao quát **TẤT CẢ các thể loại hiệu ứng (VFX)** trong dự án **Valkyria of Verya**: từ Sấm Sét, Lửa, Phép Thuật, đến Khói Bụi, Máu Me, Đạn Xuyên Phá, Vệt Kiếm Khí và Hắc Ám.

---

## 1. Phân Loại 4 Nhóm Hiệu Ứng Cốt Lõi (4 Core VFX Archetypes)

Trước khi viết prompt tạo ảnh, **BẮT BUỘC PHẢI XÁC ĐỊNH HIỆU ỨNG THUỘC NHÓM NÀO** trong 4 nhóm dưới đây:

```
                  ┌──────────────────────────────────────────────┐
                  │          PHÂN LOẠI HIỆU ỨNG VFX             │
                  └──────────────────────┬───────────────────────┘
                                         │
        ┌────────────────────────────────┼────────────────────────────────┐
        ▼                                ▼                                ▼
  [NHÓM 1: PHÁT SÁNG]            [NHÓM 2: KHÓI/VẬT LÝ]            [NHÓM 3: VỆT CHÉM/ĐẠN]
  - Sét, Lửa, Laser, Aura        - Khói, Bụi, Máu, Độc            - Kiếm khí, Ribbon Trail
  - Nền ĐEN TUYỆT ĐỐI            - Nền TRONG SUỐT (PNG Alpha)     - Mặt nạ Grayscale Strip
  - Blend: Additive (One One)    - Blend: Alpha (SrcAlpha)        - Blend: Additive / Alpha
```

---

### NHÓM 1: Năng Lượng & Phát Sáng (Energy / Glow / Additive VFX)
* **Áp dụng cho:** Sét (`Hitomi`), Lửa thần, Laser, Vòng ma pháp, Khiên hào quang, Muzzle flash, Quả cầu sấm, Tia năng lượng.
* **Quy tắc tạo ảnh:**
  * **Nền:** **Đen tuyệt đối (`#000000`)**, không viền xám.
  * **Hòa trộn (Blending):** `Additive (Blend One One)` trong Shader. Nền đen `#000000` biến thành trong suốt 100%.
  * **Màu sắc:** Lõi cực sáng gần trắng (`#FFFFFF`, `#E0FAFF`) + Hào quang ngoài bão hòa rực rỡ để kích hoạt Post-Processing Bloom.
  * **Góc nhìn:** Top-down 2D orthographic đối với ấn chú/vòng chân; căn trục đối với tia năng lượng.

---

### NHÓM 2: Vật Lý, Khói Bụi, Máu, Độc, Hắc Ám (Opaque / Smoke / Blood / Dark VFX)
* **Áp dụng cho:** Khói thuốc súng nòng súng (`Irina`), Bụi mù nứt đất, Máu văng (`VFX_Blood`), Sương độc xanh rêu, Băng tuyết đục, Hắc ám/Bóng tối (Dark Void/Shadows).
* **VẤN ĐỀ TỬ HUYỆT NẾU DÙNG NỀN ĐEN:** Trong chế độ Additive, màu đen = trong suốt, nên bạn **không thể** làm khói đen, hắc ám hay máu đỏ sẫm che phủ màn hình nếu dùng nền đen Additive!
* **Quy tắc tạo ảnh:**
  * **Nền:** **Nền Trong Suốt (Transparent PNG with Alpha Channel)** HOẶC **Mặt nạ Grayscale (Grayscale Mask)** trên nền đen với kênh Alpha riêng biệt.
  * **Hòa trộn (Blending):** `Alpha Blended (Blend SrcAlpha OneMinusSrcAlpha)`.
  * **Màu sắc:** Màu sắc thực tế, có độ đục (Opacity). Ví dụ: Khói xám tro mềm, Máu đỏ đậm burgundy (#8B0000), Bọt độc xanh neon đục.
  * **Cạnh viền:** Cạnh hạt viền xốp, nhiều đốm chấm ngẫu nhiên để mô phỏng khói/chất lỏng tán sắc.

---

### NHÓM 3: Vệt Chém Kiếm Khí & Vệt Đạn Kéo Dài (Slash Waves & Ribbon Trails)
* **Áp dụng cho:** Sóng kiếm lưỡi liềm (Sword Crescent Slash), Vệt đạn bắn tỉa (`Irina Bullet Trail`), Vệt lướt chém phi thân.
* **Quy tắc tạo ảnh:**
  * **Định dạng:** Dải texture hình trăng khuyết (Crescent Arc) hoặc dải dốc ngang (Horizontal Gradient Strip).
  * **Màu sắc:** Sử dụng **Thang độ xám (Grayscale: Trắng sang Đen)**.
    * Lý do: Màu sắc chiêu thức (Vàng kim, Đỏ rực, Xanh lôi) sẽ do hệ thống **Particle System / TrailRenderer (Gradient Tint)** hoặc Material Color tự tô màu thời gian thực! Việc dùng Grayscale giúp 1 Texture có thể tái sử dụng cho 10 tướng với 10 màu khác nhau.
  * **Căn chỉnh UV:** Căn thẳng theo trục ngang (Trái: Đuôi mờ -> Giữa: Thân dày -> Phải: Mũi nhọn sắc lẹm).

---

### NHÓM 4: Đầu Đạn Vật Lý & Mảnh Vỡ 3D (Projectiles & Debris)
* **Áp dụng cho:** Đầu đạn súng ngắm (`IrinaBullet`), Phi tiêu ninja, Mũi tên, Mảnh đá vỡ khi giáng sét nứt đất.
* **Quy tắc tạo dựng:**
  * Thường kết hợp: Một **3D Mesh Low-poly nhỏ** (vỏ đạn kim loại với Material PBR / Unlit) + Đi kèm Particle bốc khói/lửa đuôi (Nhóm 2 & Nhóm 3).
  * Nếu dùng Sprite 2D Billboard: Cắt hình viên đạn trên nền trong suốt (Transparent PNG), mũi đạn hướng sang bên phải (+X) hoặc lên trên (+Y).

---

## 2. Bảng Tra Cứu Nhanh Cho Từng Tướng & Kỹ Năng

| Tướng / Kỹ Năng | Loại VFX Cần Tạo | Nhóm VFX | Quy Cách Ảnh (Prompting Standard) | Shader & Blending |
| :--- | :--- | :---: | :--- | :--- |
| **Hitomi (Lôi Điện)** | Vòng ma pháp, vòng điện chân, tia sét giáng | **Nhóm 1** | Nền đen tuyệt đối `#000000`, 2D Top-down, Lõi trắng + Viền Cyan HDR. | `SG_LightningBeam` (Additive) |
| **Irina (Xạ Thủ)** | Tia lửa nòng súng (Muzzle Flash) | **Nhóm 1** | Nền đen `#000000`, tia sao 4 cánh phát sáng rực rỡ màu cam/vàng. | Additive (`Blend One One`) |
| **Irina (Xạ Thủ)** | Vệt khói đầu nòng sau khi bắn | **Nhóm 2** | Nền trong suốt PNG, khói xám nhạt cuộn xốp, Alpha mờ dần. | Alpha Blended (`SrcAlpha`) |
| **Irina (Xạ Thủ)** | Vệt đường đạn kéo dài (Tracer Trail) | **Nhóm 3** | Grayscale Ribbon Strip, dải sáng mờ dần 2 đầu, tỉ lệ `2:1` hoặc `4:1`. | Additive / Vertex Color Tint |
| **Ayu / Rui (Kiếm Thuật)** | Vệt chém lưỡi liềm (Slash Crescent) | **Nhóm 3** | Grayscale Crescent Arc, mũi sắc nhọn, viền ngoài cong mịn, nền đen. | Additive Ribbon Mesh |
| **Mika (Hóa Thú / Băng)** | Mảnh băng nhọn, sương mù lạnh | **Nhóm 2** | Tinh thể băng sắc nét, nền trong suốt PNG, xanh ngọc đục. | Alpha Blend / Transparent Refraction |
| **Chung (Trúng đòn)** | Máu văng (`VFX_Blood`), Bụi đất nổ | **Nhóm 2** | Giọt nước/đốm văng ngẫu nhiên, nền trong suốt PNG, màu đỏ thẫm/nâu đất. | Alpha Blended (`SrcAlpha`) |

---

## 3. Quy Chuẩn Kỹ Thuật Độc Lập Cho Import & Code

1. **Quy Tắc Đặt Tên File:**
   * Năng lượng: `Tex_<TênChiêu>_Additive.jpg`
   * Khói / Máu / Vật lý: `Tex_<TênChiêu>_Alpha.png`
   * Vệt chém / Trail: `Tex_<TênChiêu>_Mask.png`

2. **Cấu Hình Texture Import Trong Unity:**
   * **Nhóm 1 (Additive):** Format JPG/PNG, `Alpha Source: None` hoặc `Input Texture Alpha`, `sRGB: 1`.
   * **Nhóm 2 (Alpha Blend):** Format PNG, `Alpha Source: Input Texture Alpha`, `Alpha Is Transparency: TRUE`.
   * **Nhóm 3 (Mask / Trail):** Format PNG, `Wrap Mode: Clamp` (cực kỳ quan trọng để không bị vệt sọc lặp lại ở 2 đầu dải đạn/vệt chém).

3. **Nguyên Tắc Bất Di Bất Dịch Về Vòng Đời (Lifecycle):**
   * Bất kể là đạn bay, khói súng, hay vết máu: Spawner **BẮT BUỘC** phải có thời gian tự hủy dự phòng `Destroy(instance, lifetime)` hoặc dùng Object Pool (`Queue<GameObject>`).
   * Không bao giờ để hiệu ứng sót lại trong Scene Hierarchy sau khi clip tấn công kết thúc!
