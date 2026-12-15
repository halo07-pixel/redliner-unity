# Bàn giao Tiến độ — Redliner (Unity 6 URP)

> Cập nhật lần cuối: 2026-12-15 (Chốt kế hoạch **Đập đi xây lại từ đầu — Giai đoạn 1** qua `/grill-me`; sẵn sàng bàn giao cho phiên triển khai).

---

## 1. Quyết định Tổng thể (Đập đi xây lại — Kế thừa có chọn lọc)
Model và bộ điều khiển chuyển giao từ Godot (`player.fbx` & U1 cũ) chưa đạt cảm giác mong muốn, nên dự án chuyển sang **dựng lại từ đầu phần Nhân vật, Điều khiển, Bay, Camera, Game Feel và Scene Test**, chỉ kế thừa tài nguyên & lõi hữu ích:
- **Giữ lại & kế thừa:**
  - `Assets/_Project/Data/redliner_reference_data.json` (số liệu 8 phép, Boss, Item gốc).
  - `Assets/_Project/Art/Textures/Spells/` (20 texture vòng phép `ring_*`, `barrage_*`, `ward_*`).
  - `Assets/_Project/Scripts/Core/RedlinerPalette.cs`, `Ease.cs`, `RedlinerRuneRing.shader`, `TwilightRuinsVolumeProfile.asset`, `TimeManager.asset` (`Fixed Timestep = 0.02`).
- **Đập đi xây lại:**
  - Nhân vật Humanoid chuẩn Unity (khung xương đầy đủ, khớp nối rõ ràng, tương thích 100% Mixamo/Unity Animator + 6 `Socket_*`).
  - Bộ di chuyển, Bay 3D, Camera, Game Feel và Scene Greybox (`Arena_Greybox.unity`).

## 2. Trạng thái Hiện tại (Trước khi bắt đầu Rebuild)
- **Project**: Unity `6000.7.0f1` (`Universal 3D` URP `17.7.0`), `unity.exe terms status` `accepted`, `com.unity.pipeline` (`1.1.0`).
- **Packages trong `Packages/manifest.json`**:
  - `com.unity.animation.rigging` (`6.7.0`), `com.unity.visualeffectgraph` (`17.7.0`), `com.unity.test-framework` (`1.9.0`), `com.unity.cinemachine` (`3.1.8` / `6.7.0` builtin), `com.unity.inputsystem` (`6.7.0`), `com.unity.render-pipelines.universal` (`17.7.0`), `com.unity.ugui` (`2.7.0`).
- **Tài liệu tham khảo trực quan (`BASEON/`)**:
  - `BASEON/1/*.mp4`: Bay tự do 3D kiểu *Frieren* (hover chiến đấu, boost tốc độ cao, nghiêng thân, speed lines, ground wake, camera pull-back/FOV, vòng phép quanh người, hit-stop, impact frame, độ dật camera).
  - `BASEON/2.mp4`: Sân tập Greybox (mặt phẳng grid + cột cơ bản), bụi chân/đáp đất/va chạm đồng bộ animation.

## 3. Nhiệm vụ Bàn giao cho Phiên Kế tiếp — Giai đoạn 1 (Đã được User duyệt)
Tạo nhánh mới `feature/rebuild-flight-feel` và triển khai trọn **Giai đoạn 1 (KHÔNG làm phép ở bước này)**, sau đó chạy **Bước 4** (verify, EditMode + PlayMode tests, chụp ảnh Play Mode gửi user):

1. **Nhân vật Humanoid chuẩn Unity:**
   - Dựng khung xương Humanoid chuẩn Unity + `Player_Humanoid.prefab` (`Animator`, 6 `Socket_*`, `Ragdoll` 11 `ConfigurableJoint` kích hoạt khi va chạm mạnh/đòn nặng).
2. **Locomotion + Bay 3D (`CharacterController` + bộ giải vận tốc/quán tính thuần C#):**
   - Mặt đất: chạy, nhảy (coyote time + jump buffer), lăn né, leo bậc.
   - **Bay (`Double-tap Space` trên không):**
     - **Hover chiến đấu:** `WASD` bay lượn theo mặt phẳng camera, `Space` lên / `Ctrl` (`C`) xuống; chạm đất hoặc toggle để đáp.
     - **`Shift` (High-Speed Boost):** bay tốc độ cao theo hướng tâm camera, chúi thân (`pitch`), nghiêng cánh (`bank`), speed lines & *Ground Skim Wake* khi bay sát đất.
     - **`Q` (Air-Dash / Snap Boost):** lướt tăng tốc tức thì trên không và **đổi hướng gấp** ngay theo hướng input/camera.
3. **Camera, Độ dật & Hiệu ứng (`Cinemachine 3` + `URP`):**
   - Orbit lệch vai nhẹ + Lock-On (`Tab`/chuột giữa) + `Deoccluder`.
   - Dynamic FOV & Distance Pull-back theo tốc độ bay; Camera Bank (Dutch tilt) khi rẽ gắt.
   - Directional Recoil (độ dật ngược hướng), Trauma Shake (`unscaledDeltaTime`), Hit-Stop an toàn chồng hit, Impact Frame (chớp tương phản ngắn, kèm giới hạn an toàn & tùy chọn giảm rung/chớp).
4. **Map Greybox (`Arena_Greybox.unity`):**
   - Mặt phẳng rộng dùng Grid Prototype Material + các cột trụ/khối hộp cơ bản nhiều độ cao + `TrainingDummy` để test Lock-On & va chạm.
5. **Skill bắt buộc đọc & áp dụng khi code/verify (theo `GEMINI.md`):**
   - `.agents/skills/`: `camera-systems`, `game-feel`, `physics-tuning`, `performance-optimization`, `ponytail`, `ponytail-review`.
   - `using-unity` (`references/`): `unity-cli`, `unity-pipeline`, `urp-postprocessing`, `fix-3d-physics-collisions`, `craft-game-floors`.

## 4. Mục tiêu Giai đoạn 2 (Sau khi User nghiệm thu Giai đoạn 1)
- Xây dựng lõi `HealthModel`/`HealthComponent`, `ManaModel`, `StaminaModel` + `SpellCaster` chế độ **Direct Cast (tạm bỏ qua RUNE)** để test 2 phép ưu tiên: `arcane_barrage` (chuột trái) & `arcane_barrage_grand` (chuột phải / `E`) cùng **phá hủy cột đá thành mảnh `Rigidbody`**, độ dật camera và impact frame.
