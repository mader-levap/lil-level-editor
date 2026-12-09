# Draft: Stride issue for `Quaternion.SquadSetup`

Ready to paste into a new issue at https://github.com/stride3d/stride/issues (bug report).
Background and our workaround: [STRIDE-MATH.md](STRIDE-MATH.md), section 1.

Before posting, search the issues once more (searched 2026-12-09 for "SquadSetup", "squad quaternion" and "Squad"
in title/body, in stride3d/stride and sharpdx/SharpDX: no results).

---

**Title:** `Quaternion.SquadSetup` uses `Exponential(q)` instead of `Invert(q)`, so squad interpolation is wrong

**Release Type:** Official Release

**Version:** 4.4.3 (code unchanged on `master` at `0285db72`)

**Platform(s):** All (pure math, `Stride.Core.Mathematics`)

**Describe the bug**

`Quaternion.SquadSetup` computes wrong control points for `Quaternion.Squad`. Curves still pass through the key
rotations (squad returns q1 and q2 at t = 0 and t = 1 whatever the control points are), but between keys the rotation
sags towards the identity. A rotation that should stay still dips to about half its angle in the middle of a segment.

The problem is here:
https://github.com/stride3d/stride/blob/0285db72/sources/core/Stride.Core.Mathematics/Quaternion.cs#L1213-L1229

```csharp
Exponential(ref q1, out var q1Exp);
Exponential(ref q2, out var q2Exp);

Quaternion[] results = new Quaternion[3];
results[0] = q1 * Exponential(-0.25f * (Logarithm(q1Exp * q2) + Logarithm(q1Exp * q0)));
results[1] = q2 * Exponential(-0.25f * (Logarithm(q2Exp * q3) + Logarithm(q2Exp * q1)));
```

The squad control point of key qᵢ is

```text
aᵢ = qᵢ · exp( −¼ · ( log(qᵢ⁻¹ · qᵢ₊₁) + log(qᵢ⁻¹ · qᵢ₋₁) ) )
```

(K. Shoemake, "Quaternion Calculus and Fast Animation", SIGGRAPH 1987 course notes; E. B. Dam, M. Koch,
M. Lillholm, "Quaternions, Interpolation and Animation", DIKU 1998).

The code uses `Exponential(qᵢ)` where `qᵢ⁻¹` belongs. For a unit quaternion with angle θ about axis n,
`Exponential(q)` is a rotation by 2·sin(θ/2) about n, while q⁻¹ is a rotation by −θ about n. They only agree for the
identity, which is probably why this went unnoticed. The code seems to come from SharpDX.

`Squad`, `Exponential`, `Logarithm` and `Slerp` are fine; only `SquadSetup` is affected.

**To Reproduce**

Console app, `net10.0`, `<PackageReference Include="Stride.Core.Mathematics" Version="4.4.3" />`:

```csharp
using System.Globalization;
using Stride.Core.Mathematics;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// Rotation angle of a unit quaternion, in degrees.
static float Deg(Quaternion q) => MathUtil.RadiansToDegrees(2f * MathF.Acos(MathF.Min(1f, MathF.Abs(Quaternion.Normalize(q).W))));

// Stride's SquadSetup with the inverse where it uses Exponential(q).
static Quaternion[] FixedSquadSetup(Quaternion value1, Quaternion value2, Quaternion value3, Quaternion value4)
{
    Quaternion q0 = (value1 + value2).LengthSquared() < (value1 - value2).LengthSquared() ? -value1 : value1;
    Quaternion q2 = (value2 + value3).LengthSquared() < (value2 - value3).LengthSquared() ? -value3 : value3;
    Quaternion q3 = (value3 + value4).LengthSquared() < (value3 - value4).LengthSquared() ? -value4 : value4;
    Quaternion q1 = value2;
    Quaternion q1Inv = Quaternion.Invert(q1);
    Quaternion q2Inv = Quaternion.Invert(q2);
    return
    [
        q1 * Quaternion.Exponential(-0.25f * (Quaternion.Logarithm(q1Inv * q2) + Quaternion.Logarithm(q1Inv * q0))),
        q2 * Quaternion.Exponential(-0.25f * (Quaternion.Logarithm(q2Inv * q3) + Quaternion.Logarithm(q2Inv * q1))),
        q2,
    ];
}

static void Run(string name, Quaternion a, Quaternion b, Quaternion c, Quaternion d, Quaternion expected)
{
    Quaternion[] s = Quaternion.SquadSetup(a, b, c, d);
    Quaternion[] f = FixedSquadSetup(a, b, c, d);
    Quaternion stride = Quaternion.Squad(b, s[0], s[1], s[2], 0.5f);
    Quaternion fixedResult = Quaternion.Squad(b, f[0], f[1], f[2], 0.5f);
    Console.WriteLine(name);
    Console.WriteLine($"  expected rotation angle at t=0.5: {Deg(expected),7:0.00} deg");
    Console.WriteLine($"  Stride SquadSetup + Squad:        {Deg(stride),7:0.00} deg   (error vs expected: {Deg(Quaternion.Invert(expected) * stride):0.00} deg)");
    Console.WriteLine($"  fixed SquadSetup + Squad:         {Deg(fixedResult),7:0.00} deg   (error vs expected: {Deg(Quaternion.Invert(expected) * fixedResult):0.00} deg)");
}

// A: the same rotation four times; squad must hold it still.
Quaternion q = Quaternion.RotationYawPitchRoll(0.7f, 0.2f, 0f);
Run("Case A: q0 = q1 = q2 = q3 (yaw 0.7, pitch 0.2 rad)", q, q, q, q, q);

// B: steady yaw 0, 30, 60, 90 degrees; the middle of 30 -> 60 must be 45.
Quaternion Yaw(float degrees) => Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(degrees), 0f, 0f);
Run("Case B: yaw 0, 30, 60, 90 deg; middle of 30 -> 60", Yaw(0), Yaw(30), Yaw(60), Yaw(90), Yaw(45));

// C: all identity; the current code is exact here.
Run("Case C: all identity", Quaternion.Identity, Quaternion.Identity, Quaternion.Identity, Quaternion.Identity, Quaternion.Identity);
```

Output:

```text
Case A: q0 = q1 = q2 = q3 (yaw 0.7, pitch 0.2 rad)
  expected rotation angle at t=0.5:   41.65 deg
  Stride SquadSetup + Squad:          21.05 deg   (error vs expected: 20.60 deg)
  fixed SquadSetup + Squad:           41.65 deg   (error vs expected: 0.00 deg)
Case B: yaw 0, 30, 60, 90 deg; middle of 30 -> 60
  expected rotation angle at t=0.5:   45.00 deg
  Stride SquadSetup + Squad:          22.88 deg   (error vs expected: 22.12 deg)
  fixed SquadSetup + Squad:           45.00 deg   (error vs expected: 0.00 deg)
Case C: all identity
  expected rotation angle at t=0.5:    0.00 deg
  Stride SquadSetup + Squad:           0.00 deg   (error vs expected: 0.00 deg)
  fixed SquadSetup + Squad:            0.00 deg   (error vs expected: 0.00 deg)
```

**Expected behavior**

Case A returns q unchanged (41.65°) and case B returns 45°, as the fixed setup does.

**Suggested fix**

Use the inverse instead of the exponential:

```csharp
Invert(ref q1, out var q1Inv);
Invert(ref q2, out var q2Inv);

Quaternion[] results = new Quaternion[3];
results[0] = q1 * Exponential(-0.25f * (Logarithm(q1Inv * q2) + Logarithm(q1Inv * q0)));
results[1] = q2 * Exponential(-0.25f * (Logarithm(q2Inv * q3) + Logarithm(q2Inv * q1)));
results[2] = q2;
```

Note on order: Stride's `left * right` is the Hamilton product right ⊗ left. With that order the expression above is
the mirrored form of the textbook formula (q·exp(X) = exp(q·X·q⁻¹)·q), which gives the same control point, so no other
change is needed. The repro checks this numerically. `Conjugate` could replace `Invert` when inputs are known to be
normalized.

A regression test could be case B: `Squad` at t = 0.5 with steady-yaw keys must equal the middle yaw.

**Additional context**

Found while building camera flythroughs with squad interpolation. We work around it by computing the control points
ourselves.
