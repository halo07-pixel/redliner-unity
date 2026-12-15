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

## 2. Chiến lược Nhân vật: "Khung Humanoid trước — Đổi Skin Asset Store sau"
1. Cấu hình `player.fbx`, `boss.fbx`, `boss_frost.fbx` dùng **Rig → Humanoid** (`Create From This Model`). Vì `boss_sky.fbx` có thêm `Wing_L`/`Wing_R` nên giữ **Generic** (hoặc Humanoid + Transform mask riêng cho cánh).
2. Toàn bộ animation di chuyển/chiến đấu gắn qua **Mecanim Humanoid Animator Controller** để tận dụng trực tiếp **mocap Mixamo / Asset Store** (thay cho pose viết toán tay).
3. Trang bị (`baton`, `backpack`, `hat`, vũ khí sau này) chỉ bám vào 6 `Socket_*` Transform → khi đổi model Asset Store ở giai đoạn sau, toàn bộ combat & trang bị chạy lại ngay mà không phải sửa code.

---

## 3. Lộ trình 4 Giai đoạn trong `redliner-unity`

| Giai đoạn | Mục tiêu cốt lõi | Công nghệ Unity sử dụng |
| :--- | :--- | :--- |
| **U0 (Đã xong)** | Tạo project Unity 6 URP, chuyển `.fbx`, texture, JSON số liệu, tài liệu & git | `Unity 6 (6000.7.0f1)`, `URP 17.7`, `Cinemachine 3.1.8`, `Input System 6.7` |
| **U1 — Nhân vật, Camera, IK & Ragdoll** | Sân đấu tròn 3D (có bậc `0.16 m`) + Player Humanoid + Mocap + **IK chân leo bậc (`TwoBoneIKConstraint`)** + **Cinemachine 3** (Orbit + TargetGroup Lock-On + Deoccluder + Impulse Shake) + Roll né co Collider + **Ragdoll `ConfigurableJoint` khớp gối/khuỷu + Get-up blend** | `com.unity.animation.rigging`, `Cinemachine 3`, `Input System`, `CharacterController` / `Rigidbody` + `ConfigurableJoint`, PlayMode Test |
| **U2 — Combat, Khiên Parry, Phép RUNE & VFX Graph** | `Health`/`Stamina`/`Mana`/`Loadout`/`Inventory` + Mini-game RUNE (`CastChallenge`) + `SpellCaster` 8 phép + Khiên `F` (`Barrier` có cửa sổ **Parry `0.35 s`** phản đạn Boss) + **VFX Graph & Shader Graph** cho vòng phép, tia, kiếm khí, sét, băng | `VFX Graph`, `Shader Graph`, `uGUI`/`UI Toolkit`, EditMode + PlayMode NUnit Tests |
| **U3 — Boss, Đấu trường Phá hủy (*Small Magic*) & Boss Rush** | 3 Boss (`Thiết Khôi`, `Băng Vệ`, `Thiên Khôi`) + `TrainingDummy` DPS + **Cột đá vỡ `BreakableProp` thành mảnh `Rigidbody`** + **Phép thứ 9 Hố Đen (`GravityWell`)** hút mảnh vỡ/đạn + **`BossPoise` stagger** + **3 Phản ứng Nguyên tố** + `ArenaDirector` (Boss Rush / Sandbox) + Audio Mixer | `PhysX Rigidbody`, `VFX Graph`, `AudioMixer`, `SaveSystem` |
