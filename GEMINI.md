# Quy trình & Quy tắc Làm việc — Redliner (Unity 6 URP)

> File này áp dụng tự động cho **mọi phiên làm việc** trong workspace `redliner-unity`.

## 1. Đọc ngữ cảnh bắt buộc trước khi làm bất cứ thứ gì

Trước khi phân tích, đề xuất hoặc sửa file, **bắt buộc** đọc theo thứ tự:
1. `docs/handover.md` — tiến độ hiện tại, mục tiêu và các quyết định đã chốt.
2. `docs/unity_blueprint.md` — bản đồ chuyển đổi từ bản mẫu Godot sang Unity 6 URP & Small Magic / Grimoire Showdown.
3. `docs/interfaces.md` — hợp đồng C# (events, ScriptableObjects, interface giữa các module).
4. Skill `using-unity` trong plugin Unity (33 skill Unity 6 chính thức, đọc đúng `references/<skill>/<skill>.md`) và bộ 9 skill gamedev trong `.agents/skills/` (`ponytail`, `ponytail-review`, `physics-tuning`, `camera-systems`, `game-feel`, `audio-design`, `shader-programming`, `create-game-assets`, `performance-optimization`).

---

## 2. Quy trình 5 Bước Bắt Buộc (Approval-First)

Mọi yêu cầu tính năng mới từ người dùng phải đi theo đúng trình tự:

### Bước 1: Phân tích & Đề xuất (KHÔNG CODE)
- Đọc các file liên quan trong `Assets/_Project/`.
- Đọc skill tương ứng trong `using-unity` (`unity-cli`, `unity-pipeline`, `unity-package-management`, `fix-3d-physics-collisions`, `create-ui`, `urp-postprocessing`, `craft-game-floors`) kết hợp `.agents/skills/` (`physics-tuning`, `camera-systems`, `game-feel`, `audio-design`, `shader-programming`, `ponytail`).
- Trình bày phương án kỹ thuật, danh sách file dự kiến (`[NEW]`, `[MODIFY]`, `[DELETE]`) và rủi ro/thay đổi interface nếu có.
- **Không tự ý viết code hay tạo asset khi chưa được duyệt.**

### Bước 2: Chờ Người Dùng Duyệt
- Dừng lại và chờ người dùng xác nhận duyệt rõ ràng.

### Bước 3: Triển khai
- Làm việc trên nhánh `feature/<ten-ngan>` (gộp `main` ở Bước 5 khi được lệnh).
- Kiến trúc C#:
  - **"Call down, event up"**: Logic thuần nằm ở lớp C# POCO (`EditMode` test được không cần MonoBehaviour); `MonoBehaviour` chỉ gắn kết Unity Engine; FX/Audio/UI chỉ nghe C# event / `ScriptableObject` event channel.
  - Dùng **Unity Input System** mới, **Cinemachine 3**, **Animator Humanoid + Animation Rigging**, **URP + Shader Graph / VFX Graph**.
  - Dùng `Unity CLI` (`unity command` / `unity pipeline` / `unity test`) khi thao tác với Editor đang mở, không tự sửa tay YAML `.unity`/`.prefab`/`.mat` phức tạp nếu Pipeline làm được.
  - Không đặt số ma thuật rải rác; giữ mỗi file C# `< 500–800` dòng, đơn trách nhiệm.
  - Không commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `.csproj`, `.slnx`.

### Bước 4: Kiểm thử & Chụp Ảnh Kiểm Chứng
1. **Kiểm tra biên dịch & dự án**:
   ```powershell
   unity.exe projects verify --non-interactive "D:\nham\gugugaga\redliner-unity"
   ```
2. **Chạy Unity Test Framework (EditMode & PlayMode)** qua `unity.exe test` (hoặc `Unity.exe -batchmode -runTests`): mọi test liên quan phải pass (`0 failed`).
3. **Chụp screenshot / kiểm tra Play Mode**: Khi có Editor chạy với `com.unity.pipeline`, dùng `unity command` theo quy trình của skill `unity-pipeline` / `playmode-verification-loop.md` để xác nhận khung hình đang chạy thực tế và gửi ảnh kiểm chứng cho người dùng.

### Bước 5: Cập nhật Bàn giao & Gộp Nhánh
- Cập nhật `docs/handover.md` (và `docs/interfaces.md` nếu đổi hợp đồng C#).
- Chỉ commit/gộp vào `main` khi người dùng xác nhận.

---

## 3. Giao tiếp & Công cụ cục bộ
- **Unity CLI**: `unity.exe` (`1.3.0+`)
- **Unity Editor**: `D:\Unity\Editors\6000.7.0f1\Editor\Unity.exe` (`Unity 6`, URP `17.7.0`)
- **Blender 5.3** (xuất/sửa model từ repo gốc `D:\nham\gugugaga\redliner`): `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`
- Giao tiếp bằng **tiếng Việt**, ngắn gọn, trung thực tuyệt đối với kết quả quan sát được.
