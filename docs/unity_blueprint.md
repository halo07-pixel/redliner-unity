# Bản thiết kế Chuyển giao Redliner → Unity 6 URP

> Tài liệu này tổng hợp toàn bộ kiến trúc, bài học vật lý và thiết kế **Small Magic x Grimoire Showdown** từ repo gốc `D:\nham\gugugaga\redliner` sang `D:\nham\gugugaga\redliner-unity`.

---

## 1. Tài nguyên đã chuyển sẵn từ repo Godot
- **Model 3D FBX (Blender 5.3)** tại `Assets/_Project/Art/Characters/`:
  - `player.fbx` (52 xương kèm `Clavicle_L/R`, `UpperArmTwist_L/R`, `ForearmTwist_L/R`, skinning vai/hông đa vòng, 24 clip anim gồm `idle`, `walk`, `run`, `roll`, `jump_*`, `fall`, `get_up*`, `attack_a/b`, `spell_*`, `grip`).
  - `boss.fbx` (*Thiết Khôi*), `boss_frost.fbx` (*Băng Vệ* + `cast_frost`), `boss_sky.fbx` (*Thiên Khôi* + `Wing_L/R` + `sky_hover/sky_dive`).
  - **Quan trọng**: Tất cả FBX đã hoán đổi tên xương `_L`/`_R` chuẩn giải phẫu Unity (`+Z` forward, `+Y` up, `+X` phải, `-X` trái) và giữ nguyên 6 xương socket: `Socket_Head`, `Socket_Back`, `Socket_HandRight`, `Socket_HandLeft`, `Socket_HipRight`, `Socket_HipLeft`.
- **20 Texture vòng phép & khiên** tại `Assets/_Project/Art/Textures/Spells/` (`ring_*`, `barrage_*`, `ward_*`).
- **Toàn bộ số liệu gốc `.tres`** tại `Assets/_Project/Data/redliner_reference_data.json` (8 phép, 9 chiêu Boss, 3 BossProfile, 3 ArenaTheme, 4 ItemData, 4 ChallengeProfile).

---

## 2. Chiến lược Nhân vật (Cập nhật Rebuild 2026-12-15)
1. **Dựng mới nhân vật Humanoid chuẩn Unity** (không dùng tiếp bộ điều khiển & rig chuyển từ Godot chưa đạt feel): khung xương đầy đủ, khớp nối rõ ràng, tương thích 100% **Mecanim Humanoid Animator** / mocap Mixamo và giữ nguyên quy ước 6 xương socket (`Socket_Head`, `Socket_Back`, `Socket_HandRight`, `Socket_HandLeft`, `Socket_HipRight`, `Socket_HipLeft`) để gắn trang bị/vũ khí/vòng phép.
2. `boss.fbx`, `boss_frost.fbx` dùng **Rig → Humanoid**; `boss_sky.fbx` giữ **Generic** (do có `Wing_L`/`Wing_R`).
3. **Ưu tiên Game Feel trước khi làm nội dung:** Tập trung tối đa vào **Bay 3D mượt mà** (`Double-tap Space` vào bay, Hover chiến đấu `WASD`, `Shift` Boost theo hướng camera, `Q` Air-Dash đổi hướng gấp), **Camera & Độ dật** (Dynamic FOV/Pull-back, Dutch tilt, Directional Recoil, Trauma Shake, Hit-Stop, Impact Frame) trên nền **Map Greybox** (mặt phẳng grid + cột cơ bản).
4. **Phép kế thừa (tạm bỏ RUNE để test):** Test trực tiếp `arcane_barrage` & `arcane_barrage_grand` trước (kèm phá hủy cột đá `Rigidbody`), sau đó mới mở rộng đủ 8–9 phép và gắn lại mini-game RUNE.

---

## 3. Lộ trình Rebuild trong `redliner-unity`

| Giai đoạn | Mục tiêu cốt lõi | Công nghệ Unity sử dụng |
| :--- | :--- | :--- |
| **Giai đoạn 1 (Đã duyệt — Bàn giao triển khai)** | Nhân vật Humanoid chuẩn Unity + `CharacterController` 3D (Ground + Flight Hover + `Shift` Boost + `Q` Snap Air-Dash + Ragdoll) + **Cinemachine 3** (Orbit lệch vai, Lock-On, Dynamic FOV/Pull-back, Dutch bank, Directional Recoil, Trauma Shake) + Hit-Stop & Impact Frame + Trail/Ground Skim Wake + **Map Greybox** (mặt phẳng grid + cột cơ bản) | `Cinemachine 3`, `Input System`, `URP Volume`, `CharacterController`, `ConfigurableJoint`, EditMode + PlayMode NUnit |
| **Giai đoạn 2 — Phép kế thừa (Bỏ RUNE) & Phá hủy** | `Health`/`Mana`/`Stamina` + `SpellCaster` (Direct Cast bỏ qua RUNE, giữ hook `CastChallenge`) + `arcane_barrage` & `arcane_barrage_grand` (vòng phép nổi quanh người, đạn đuổi `SphereCast`, độ dật cam, impact frame) + **Cột đá vỡ `Rigidbody` debris** | `VFX Graph` / `Shader Graph`, `PhysX Rigidbody`, `SphereCast`, NUnit Tests |
| **Giai đoạn 3 — Mở rộng Phép, RUNE, Khiên & Boss Rush** | Hoàn thiện đủ 8–9 phép + bật lại mini-game RUNE (`CastChallenge`) + Khiên `F` (`Barrier` Parry `0.35 s`) + 3 Boss (`Thiết Khôi`, `Băng Vệ`, `Thiên Khôi`) + `BossPoise` & 3 Phản ứng Nguyên tố + Audio Mixer | `PhysX`, `VFX Graph`, `AudioMixer`, `SaveSystem` |
