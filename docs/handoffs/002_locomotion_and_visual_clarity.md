# Bản Bàn Giao 002: Thế đứng cơ bản, Di chuyển 8 hướng Ginga & Nâng độ sắc nét URP

- **Trạng thái:** Hoàn thành (Completed)
- **Ngày tạo:** 2026-12-15
- **Tiếp nối từ:** [001_project_foundation.md](001_project_foundation.md)

---

## 1. Mục tiêu
1. Tận dụng đầy đủ 3 clip Idle/Stance (`capoeira`, `capoeira (2)`, `capoeira (3)`) và bộ Ginga (`ginga forward`, `ginga backward`, `ginga sideways 1`, `ginga sideways 2`, `ginga variation 1`) thành hệ thống **3 Thế đứng cơ bản** + **Di chuyển 8 hướng mượt mà** (Blend Tree 2D).
2. Khắc phục hiện tượng mờ / răng cưa trong Unity 6 URP bằng cách bật **MSAA 4x**, **Render Scale 1.15x**, **Shadow 4096**, và nâng texture sàn `GridFloor.png` lên `1024x1024` (`anisoLevel = 16`).

## 2. Chi tiết Kỹ thuật
1. **Animator (`CapoeiraController.controller`):**
   - Thêm parameter `StanceIndex` (`Int`, 0..2).
   - 3 trạng thái đứng im cơ bản: `Idle_Stance_0` (`capoeira`), `Idle_Stance_1` (`capoeira (2)`), `Idle_Stance_2` (`capoeira (3)`), chuyển qua lại khi `MoveSpeed < 0.05` theo `StanceIndex`.
   - Trạng thái `Locomotion` (khi `MoveSpeed >= 0.05`): **2D Freeform Directional Blend Tree** (`MoveX`, `MoveZ`):
     - `(0, 0)` -> `capoeira`
     - `(0, 1)` -> `ginga forward`
     - `(0, 1.5)` -> `ginga variation 1` (Sprint)
     - `(0, -1)` -> `ginga backward`
     - `(-1, 0)` -> `ginga sideways 1`
     - `(1, 0)` -> `ginga sideways 2`
   - Bật `Bake Into Pose` (`lockRootPositionXZ`, `lockRootRotation`, `keepOriginalPositionY`) cho toàn bộ clip `capoeira*` và `ginga*`.
2. **Input & Controller (`CapoeiraPlayerController.cs`):**
   - Bấm phím **`C`** để đổi qua lại giữa 3 thế đứng cơ bản (`StanceIndex` 0 → 1 → 2).
   - Tính `MoveX` / `MoveZ` theo hướng di chuyển cục bộ (`transform.InverseTransformDirection`) nhân với hệ số sprint (`1.5f` khi giữ `Shift`).
3. **URP Visual Clarity (`PC_RPAsset.asset` + `GridFloor`):**
   - `msaaSampleCount = 4` (MSAA 4x).
   - `renderScale = 1.15f` (Supersampling nhẹ giúp cạnh model X Bot sắc nét).
   - `mainLightShadowmapResolution = 4096`.
   - `GridFloor.png` tăng lên `1024x1024`, `FilterMode.Trilinear`, `anisoLevel = 16`.

## 3. Tiêu chí Nghiệm thu
- [x] `CapoeiraPlayerController.cs`, `SandboxHUD.cs`, `RedlinerSandboxBuilder.cs` biên dịch sạch (`0` lỗi).
- [x] Nhân vật đứng im có 3 thế đứng đổi được bằng phím `C`, di chuyển `WASD` đủ tiến/lùi/ngang Ginga không trượt chân.
- [x] `PC_RPAsset.asset` đã bật MSAA 4x, Render Scale 1.15x, Shadow 4096; `GridFloor.png` đạt `1024x1024`.
- [x] Đã commit & push lên `origin/main`.
