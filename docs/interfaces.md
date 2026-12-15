# Hợp đồng Giao diện C# — Redliner (Unity 6)

> Chuyển thể từ hợp đồng đã kiểm chứng ở bản mẫu Godot (`redliner/docs/interfaces.md`), chuẩn hóa cho C# / ScriptableObject / NUnit.

## 1. Quy ước chung
- **Call down, event up**: Component cha gọi phương thức xuống component con; con báo ngược bằng `event Action<...>` hoặc `ScriptableObject` channel.
- **Lớp dữ liệu thuần (`Assets/_Project/Scripts/Core/` & `Spells/`)**: Tách khỏi `MonoBehaviour` (ví dụ `HealthModel`, `StaminaModel`, `ManaModel`, `CastChallengeModel`, `RuneSequence`, `SpellBookModel`, `SkillBarModel`, `WardModel`) để chạy **EditMode Unit Tests** tức thì.
- **Nhóm Layer 3D PhysX** (tương ứng bản Godot):
  - `World` (Sân, cột đá, bậc thềm, tường)
  - `PlayerBody` (Collider nhân vật — không va chạm capsule-trên-đầu với `EnemyBody`)
  - `EnemyBody` (Collider Boss — tách layer với `PlayerBody`)
  - `PlayerHurtbox` / `EnemyHurtbox` (Trigger nhận sát thương)
  - `RagdollBones` / `Debris` (Xương ragdoll và mảnh đá vỡ `Rigidbody`)
  - `Projectile` (Đạn Boss & Kiếm khí — chống xuyên bằng `Physics.SphereCast` / swept segment)

## 2. Hợp đồng Lõi (`Scripts/Combat/` & `Scripts/Spells/`)

### `HealthComponent` / `HealthModel`
- `float Current { get; }`, `float Max { get; }`, `bool IsDead { get; }`, `float DamageMultiplier { get; set; }`
- `event Action<float, float> Changed` `(current, max)`
- `event Action<float, GameObject> Damaged` `(amount, source)`
- `event Action Died`
- `float TakeDamage(float amount, GameObject source = null)` · `void Heal(float amount)` · `void Reset()` · `void SetInvulnerable(bool value)`

### `StaminaModel` & `ManaModel`
- `TryUse(float cost) -> bool`, `Drain(float amount)`, `Restore(float amount)`, `Tick(float deltaTime)`
- `ManaModel.ApplyStats(float maxMana, float regenRate)` · `Refund(float amount)`

### `CastChallengeModel` & `RuneSequence`
- Phím hợp lệ: `Z, X, V, B, G, C` (`F` dành cho Khiên Kết Giới — cấm nằm trong pool RUNE).
- `event Action<IReadOnlyList<KeyCode>> Started`, `Beat(int index)`, `Step(int index)`, `Finished(ChallengeResult result)`
- Hỗ trợ tùy chọn `AllZMode` (mặc định bật hoặc đổi trong Pause Menu).

### `SpellSkillSO` (`ScriptableObject`) & `SpellCaster`
- `enum EffectKind { Beam, SelfBuff, Barrage, Nova, Strike, Slash, Prison, Siphon, GravityWell }`
- `enum Phase { Idle, Cast, Challenge, Charge, Ready, Release, Recover }`
- `SpellCaster` phát: `PhaseChanged(Phase, int level)`, `ChargeUpdated(float progress, int level)`, `Released(SpellSkillSO, int level, Vector3 aimPoint)`, `Fizzled()`, `Interrupted()`, `Denied(string reason)`.

### `BarrierComponent` (`WardModel` — Phím `F`)
- Chặn cung phía trước (`±70°` theo hướng thân nhân vật), có **cửa sổ Parry (`0.35 s`)** kể từ lúc mới dựng/gia cố:
  - Chặn thường: trừ HP kết giới (`40 / 90 / 160` theo cấp `1 / 2 / 3`), bỏ đẩy lùi.
  - **Parry trong `0.35 s`**: không mất HP kết giới, hoàn mana, phát `event Action<Vector3, GameObject> Parried` và phản đạn Boss `2×` sát thương!

### `BossPoise` & `ElementalStatus` (Giai đoạn U3 — *Small Magic x Grimoire Showdown*)
- `BossPoise`: thanh phá thế (`100 / 140 / 180`), hồi sau `4 s` không bị đánh; về `0` kích hoạt `Boss.EnterStagger(2.0f)` nhân `1.75×` sát thương.
- `ElementalStatus`: ghi dấu `Burning` (`Nova`), `Chilled` (`Prison`), `Shocked` (`Strike`) và kích hoạt 3 phản ứng: **Shatter (Nhiệt Sốc)**, **Overload (Quá Tải)**, **Superconduct (Siêu Dẫn)**.
