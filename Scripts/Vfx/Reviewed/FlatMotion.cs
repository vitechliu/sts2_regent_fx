using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Shared precomputed layer crossings. Interpolate the two screen axes
// and the angle where the visible arc switches parents. No per-point 3D rotation.
internal sealed class FlatMotion {
    private static readonly Lazy<FlatMotion> Motion = new(() => VisualAssets.DecodeAnimation<FlatMotion>("flat-motion"));
    internal static FlatMotion Data => Motion.Value;
    public float[][] Orbits { get; set; } = [];
    public float[][] Rings { get; set; } = [];
    public float[][] Crossings { get; set; } = [];

    internal readonly record struct Pose(Vector2 U, Vector2 V, float Seam, float Tint);
    internal static Pose Sample(float[] curve, float turns, int stride) {
        float x = (turns - MathF.Floor(turns)) * (curve.Length / stride - 1);
        int n = Math.Min(curve.Length / stride - 2, (int)x), start = n * stride;
        float Value(int k) => Mathf.Lerp(curve[start + k], curve[start + k + stride], x - n);
        return new(new(Value(0), Value(1)), new(Value(2), Value(3)), Value(4), stride == 6 ? Value(5) : 1);
    }
}
