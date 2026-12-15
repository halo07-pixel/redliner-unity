# Bàn giao Tiến độ — Redliner (Unity 6 URP)

> Cập nhật lần cuối: 2026-12-15 (Hoàn tất **Giai đoạn U0**: khởi tạo project `redliner-unity` từ bản mẫu Godot `redliner` sau Gói 1C; sẵn sàng bắt đầu **Giai đoạn U1**).

---

## 1. Trạng thái Hiện tại (U0 đã hoàn tất)
- **Project**: Unity `6000.7.0f1` (`Universal 3D` URP `17.7.0`), đã đăng ký vào Unity Hub tại `D:\nham\gugugaga\redliner-unity`.
- **Packages đã có trong `Packages/manifest.json`**: `com.unity.render-pipelines.universal` (`17.7.0`), `com.unity.cinemachine` (`3.1.8`), `com.unity.inputsystem` (`6.7.0`), `com.unity.pipeline` (`1.1.0`), `com.unity.ugui` (`2.7.0`).
- **Packages cần cài ngay đầu U1** (dùng `unity command package add` sau khi chấp nhận terms / mở Editor):
  - `com.unity.animation.rigging`
  - `com.unity.visualeffectgraph`
  - `com.unity.test-framework`
- **Tài nguyên đã chuyển từ `D:\nham\gugugaga\redliner`**:
  - `Assets/_Project/Art/Characters/`: `player.fbx`, `boss.fbx`, `boss_frost.fbx`, `boss_sky.fbx` (đã sửa quy ước trục `+Z` tiến / `+Y` lên và hoán đổi tên `_L`/`_R` chuẩn Unity Humanoid).
  - `Assets/_Project/Art/Textures/Spells/`: 20 file PNG vòng phép & khiên.
  - `Assets/_Project/Data/redliner_reference_data.json`: toàn bộ thông số từ `data/**/*.tres`.
  - `GEMINI.md`, `docs/unity_blueprint.md`, `docs/interfaces.md`, `.gitignore`, `.agents/skills/` (9 skill gamedev đa-engine kèm 33 skill của plugin `using-unity`).

## 2. Lưu ý quan trọng đầu phiên U1
- Chạy `unity.exe terms status` trước: hiện `6000.7.0f1` đang `not-accepted`; hãy hỏi người dùng xác nhận điều khoản Unity Editor Software Terms (`https://unity.com/legal/editor-terms-of-service/software`) để chạy `unity.exe terms accept 6000.7.0f1` (hoặc mở Editor lần đầu bấm Accept) trước khi chạy `unity open` / `unity command`.
- Tham khảo skill `using-unity` (`unity-cli`, `unity-package-management`, `unity-pipeline`, `fix-3d-physics-collisions`, `create-ui`) theo đúng `GEMINI.md`.

## 3. Mục tiêu Kế tiếp
- **Giai đoạn U1**: Cài 3 package còn thiếu (`animation.rigging`, `visualeffectgraph`, `test-framework`) → cấu hình Import FBX (`player.fbx`, `boss.fbx`, `boss_frost.fbx` sang **Humanoid Avatar**) → dựng Scene đấu trường mẫu có bậc thềm `0.16 m` → dựng **Player Controller + Mecanim Animator + Animation Rigging (IK chân bám bậc) + Cinemachine 3 (Orbit & Lock-On) + Ragdoll `ConfigurableJoint`**, kèm EditMode/PlayMode test và ảnh chụp xác nhận.
