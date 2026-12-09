# Stride math notes

Lessons about `Stride.Core.Mathematics` (Stride 4.4.3) learned in this project.

## 1. `Quaternion.SquadSetup` and `Quaternion.Squad` are broken — do not use them

Found in machinima phase 1 (`Docs/Extra/MACHINIMA.md`). Not reported upstream as of 2026-12-09; a ready-to-paste
issue is in [Issues/STRIDE-ISSUE-SQUADSETUP.md](Issues/STRIDE-ISSUE-SQUADSETUP.md).

Two separate problems: `SquadSetup` computes wrong control points (most of this section), and `Squad` blends with
the shortest-path `Slerp`, which breaks large turns (subsection "Second problem" below).

### Symptom

Smooth rotation built with `Quaternion.SquadSetup` + `Quaternion.Squad` passes through every key rotation, but between
keys it sags towards the identity rotation. A rotation held still (same key four times) dips to about half its angle
in the middle of the segment; a steady 30°-per-key yaw gives 22.88° instead of 45° half way between 30° and 60°.

### Cause

`sources/core/Stride.Core.Mathematics/Quaternion.cs`, `SquadSetup` (lines 1213–1229 at commit `0285db72`, which is
also what 4.4.3 ships):

```csharp
Exponential(ref q1, out var q1Exp);
Exponential(ref q2, out var q2Exp);
...
results[0] = q1 * Exponential(-0.25f * (Logarithm(q1Exp * q2) + Logarithm(q1Exp * q0)));
results[1] = q2 * Exponential(-0.25f * (Logarithm(q2Exp * q3) + Logarithm(q2Exp * q1)));
```

The squad control point of key qᵢ (Shoemake 1987; Dam, Koch, Lillholm 1998) is

```text
aᵢ = qᵢ · exp( −¼ · ( log(qᵢ⁻¹ · qᵢ₊₁) + log(qᵢ⁻¹ · qᵢ₋₁) ) )
```

`qᵢ⁻¹ · qᵢ₊₁` is the rotation from qᵢ to its neighbour. Stride uses `Exponential(qᵢ)` where `qᵢ⁻¹` belongs.
These are different rotations:

- For a unit quaternion q = (sin(θ/2)·n, cos(θ/2)) — angle θ about axis n — Stride's `Exponential` ignores W and
  returns (sin|v|·v/|v|, cos|v|) with v = sin(θ/2)·n. That is a rotation by **2·sin(θ/2)** about **n**.
- q⁻¹ is a rotation by **−θ** about **n**: other angle, other direction.

`Exponential`, `Logarithm` and `Slerp` are correct. `Squad` has its own problem, see "Second problem" below.

The code is inherited from SharpDX. The last commits to the file (2023–2025) are refactors and do not touch it.

### Why it is easy to miss

- **Keys are always hit.** `Squad` at t = 0 and t = 1 returns q₁ and q₂ whatever the control points are, so tests
  that sample only at keys pass.
- **Exact at identity.** `Exponential(identity) = identity = identity⁻¹`; all-identity input gives a correct result.
- **Small angles.** For small θ, 2·sin(θ/2) ≈ θ, so the error grows only with larger rotations.

### Worked example (matches the measured value)

Four times the same q (yaw 0.7 rad, pitch 0.2 rad, so θ ≈ 41.6°). Correct squad holds q still, because
log(q⁻¹·q) = 0 makes both control points equal q.

Stride: `Exponential(q)` rotates by 2·sin(20.8°) ≈ 40.6° about the same axis; `Exponential(q) · q` rotates by ≈ 82.2°,
its log is ≈ 41.1° (half-angle); the control point becomes ≈ 41.6° − 41.1° ≈ 0.5°, almost the identity. So at
t = 0.5 the result is about slerp(q, identity, 0.5) ≈ 21°. Measured: 21.05°.

### Second problem: `Squad` takes the shortest path

`Squad` (lines 1183–1188) blends with `Slerp`, which negates `end` when the dot product is negative (`Sign(dot)`,
lines 1109 and 1117). Squad's control points lie *outside* the segment (a quarter of the neighbouring turns beyond each
key), so for a large turn the inner pair spans more than 180°. Two keys 140° apart with repeated ends give control
points at −35° and 175°: 210° apart, so the shortest path goes the other way around and the middle lands 90° off.
This happens once neighbouring keys differ by more than about 120°. Squad needs a slerp that follows the arc as given;
shortest-path alignment belongs to the keys, not to the blends.

We hit this in the machinima: a two-waypoint look-at pass with a 140° turn swung the camera about 86° off mid-way.

### Measured (4.4.3 binary, standalone repro)

| Case | Expected at t = 0.5 | Stride as is | Fixed setup + Stride `Squad` | Fixed setup + no-flip squad |
|---|---|---|---|---|
| A: q0 = q1 = q2 = q3 (yaw 0.7, pitch 0.2 rad) | 41.65° | 21.05° | 41.65° | 41.65° |
| B: yaw 0°, 30°, 60°, 90°; middle of 30° → 60° | 45.00° | 22.88° | 45.00° | 45.00° |
| C: all identity | 0.00° | 0.00° | 0.00° | 0.00° |
| D: yaw 0°, 0°, 140°, 140°; middle of 0° → 140° | 70.00° | 39.04° | 20.00° (90° off) | 70.00° |

The repro code is in the issue draft.

### Side note: multiplication order

Stride's `left * right` (`Quaternion.Multiply`) computes the Hamilton product **right ⊗ left** (checked in the source), so the
rotation `left` is applied first, then `right`. Mind this when porting textbook quaternion
formulas. For `SquadSetup` it does not matter: with Stride's order the expression is the mirrored form of the same
formula (q·exp(X) = exp(qXq⁻¹)·q), so replacing `Exponential(q)` with `Invert(q)` fixes the setup.

### What we do

- `MchTrackSampler` (`Extra/Machinima/Evaluation/`) computes control points itself (`SquadControl`) with an explicit
  Hamilton product (`Hamilton`) and its own unit-quaternion `Log`/`Exp`, and blends with its own `SlerpNoFlip`.
  Stride's shortest-path `Slerp` is still used for plain two-key slerp (Linear interpolation), where it is right.
- Guarding tests in `MchTrackSamplerTests`: `Sample_SmoothSteadyYaw_StaysSteady` (case B),
  `Sample_OppositeSignQuaternions_TakeShortWay(Smooth)` (case A; it found the setup bug) and
  `Sample_SmoothLargeTurn_TurnsTheRightWay` (case D; it found the `Squad` bug).
- When Stride fixes both, the sampler could switch back to `SquadSetup` + `Squad`; the tests above show whether it works.
