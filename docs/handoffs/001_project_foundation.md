# Bản Bàn Giao 001: Nền tảng Dự án, Skill, Quy trình & Action Combat Sandbox

- **Trạng thái:** Hoàn thành (Completed)
- **Ngày tạo:** 2026-12-15
- **Engine:** Unity 6 (`6000.7.0f1`) — Universal Render Pipeline (URP 3D)
- **GitHub Repo:** `https://github.com/halo07-pixel/redliner-unity` (Ghi đè nhánh chính theo yêu cầu của User)

---

## 1. Mục tiêu & Phạm vi
Khởi tạo dự án Unity 6 URP 3D sạch từ đầu, tích hợp bộ skill AI + các repo mã nguồn mở cho Ponytail Physics & Magic VFX, tận dụng triệt để `Capoeira Pack.zip` (`X Bot.fbx` + 39 animation) để dựng **Third-Person Action Combat Sandbox** trên mặt phẳng khổng lồ (`200m x 200m`).

## 2. Bộ Skill & Repo Mã nguồn mở
1. **Unity Official Plugin (`using-unity`, 33 skills có sẵn):**
   - `new-unity-project`, `unity-cli`, `unity-pipeline`, `fix-3d-physics-collisions`, `urp-postprocessing`, `shader-graph-create-custom-node`, `craft-game-floors`, `unity-package-management`...
2. **Game Physics Skill:**
   - Tải từ `gamedev-skills/awesome-gamedev-agent-skills` (nếu khả dụng) vào `.agents/skills/unity-physics/`.
3. **Ponytail Physics Repo:**
   - Clone `LoveGraphics/Dynamic-Hair-Bone` (MIT, nhẹ, PBD/Verlet chống giãn khi xoay nhanh) vào `Assets/ThirdParty/DynamicHairBone` (hoặc `EZhex1991/EZSoftBone`).
4. **Magic Spell VFX Samples:**
   - Clone `DJ-Huang/UnityVFXLibrary` (hoặc `Unity-Technologies/VisualEffectGraph-Samples`) vào `References/VFXSamples/` (ngoài `Assets/` để tham khảo/trích xuất chọn lọc, không gây lỗi compile trong Unity 6 URP).

## 3. Cấu trúc Thư mục Dự án (`Assets/_Project/`)
- `Assets/_Project/Animations/` — `X Bot.fbx`, 39 animation Capoeira (Humanoid), `CapoeiraController.controller`.
- `Assets/_Project/Materials/` — Grid ground material, URP lit/emissive materials cho X Bot, bia vật lý, magic VFX.
- `Assets/_Project/Prefabs/` — `Player_XBot.prefab`, `PonytailRig.prefab`, `MagicOrbProjectile.prefab`, `MagicImpactVFX.prefab`, `PhysicsTargetBlock.prefab`.
- `Assets/_Project/Scenes/` — `Sandbox_Arena.unity` (Scene chính).
- `Assets/_Project/Scripts/`
  - `Player/CapoeiraLocomotion.cs` — Di chuyển 8 hướng theo Camera, Ginga, Jump, Esquiva Dodge, Combo State Machine.
  - `Player/ThirdPersonOrbitCamera.cs` — Camera góc nhìn thứ 3 mượt mà (xoay chuột, khóa con trỏ, zoom).
  - `Player/PonytailBuilder.cs` / cấu hình `DynamicHairBone` gắn vào xương `Head` của `X Bot`.
  - `Combat/MagicSpellCaster.cs` — Phóng phép (Magic Orb / Shockwave) đồng bộ với đòn đánh Capoeira hoặc phím tắt.
  - `Combat/MagicProjectile.cs` — Quỹ đạo phép, va chạm vật lý, gây lực đẩy (`AddForce` / `AddExplosionForce`) lên các khối bia trên mặt phẳng và spawn Impact VFX.
  - `UI/SandboxHUD.cs` — HUD tối giản hiển thị điều khiển, tên đòn thế đang đánh, nút reset bia vật lý.

## 4. Mapping 39 Animation Capoeira (Tận dụng triệt để `Capoeira Pack.zip`)
- **Idle / Locomotion (Ginga):**
  - `capoeira.fbx`, `capoeira (2).fbx`, `capoeira (3).fbx` (Idle / Stance)
  - `ginga forward.fbx`, `ginga backward.fbx`, `ginga sideways 1.fbx`, `ginga sideways 2.fbx`, `ginga variation 1/2/3.fbx`
- **Dodge / Acrobatics:**
  - `esquiva 1.fbx` .. `esquiva 5.fbx`
  - `au.fbx`, `au to role.fbx`, `ginga sideways to au.fbx`, `macaco side.fbx`, `troca 1.fbx`
- **Attack Combos & Magic Triggers:**
  - Light/Fast: `bencao.fbx`, `pontera.fbx`, `martelo 2.fbx`, `martelo 3.fbx`, `chapa 2.fbx`
  - Spin/Heavy: `armada.fbx`, `armada to esquiva.fbx`, `chapa-giratoria.fbx`, `chapa giratoria 2.fbx`, `meia lua de compasso.fbx`, `meia lua de compasso back.fbx`, `meia lua de frente.fbx`, `queshada 1.fbx`, `queshada 2.fbx`
  - Low/Sweep/Special: `rasteira 1.fbx`, `rasteira 2.fbx`, `martelo do chau.fbx`, `martelo do chau sem mao.fbx`, `chapaeu de couro.fbx`

## 5. Tiêu chí Nghiệm thu (Verification Checklist)
- [x] `WORKFLOW.md`, `docs/handoffs/001_project_foundation.md`, `HANDOFF_LATEST.md` tồn tại đầy đủ.
- [x] Repo Ponytail Physics (`Dynamic-Hair-Bone`) & Magic VFX Samples (`UnityVFXLibrary`) đã tải về đúng vị trí; bộ skill `unity-physics`, `unity-animation`, `shader-programming`, `game-feel`, `game-visuals`, `camera-systems` đã có trong `.agents/skills/`.
- [x] Dự án Unity 6 (`6000.7.0f1`) URP 3D khởi tạo sạch, 0 lỗi compile C# (`consoleErrors: 0`).
- [x] `Capoeira Pack.zip` đã giải nén, `X Bot.fbx` và 39 animation đã cấu hình Humanoid.
- [x] Scene `Sandbox_Arena.unity` có mặt phẳng lớn `200m x 200m`, `X Bot` gắn Ponytail vật lý động (`PonytailRigBuilder` + `HairChain`), di chuyển Ginga, né Esquiva/Au, đánh combo Capoeira + phóng phép đẩy văng khối vật lý.
- [x] Đã commit & force-push sạch lên `https://github.com/halo07-pixel/redliner-unity`.
