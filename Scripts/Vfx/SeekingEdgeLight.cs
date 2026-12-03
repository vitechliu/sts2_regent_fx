using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace RegentFX.Scripts.Vfx;

/// <summary>
/// A light-only view of the SAME World2D and original particle simulations.
/// Adds a private culling bit without changing original textures, colors, emission,
/// materials, visibility, draw order or animation. Only our eye reads this view.
/// </summary>
internal sealed class SeekingEdgeLight : IDisposable {
    private static readonly Dictionary<CanvasItem, (int Count, uint Original)> Layers = new();
    private const uint LightLayer = 1u << 19;
    private static readonly string[] LightNames = ["Spikes", "Spikes2", "light_small2", "ForgeSparks"];
    private readonly List<CanvasItem> _routed = new();
    private readonly SeekingEdgeEye _eye;
    private readonly SubViewport _viewport;
    private readonly ShaderMaterial _material;
    private bool _disposed;

    private SeekingEdgeLight(SeekingEdgeEye eye, NSovereignBladeVfx blade, ShaderMaterial material) {
        _eye = eye;
        _material = material;
        var container = blade.GetNode<Node2D>("SpineSword/SwordBone/ScaleContainer");
        var route = new HashSet<CanvasItem>();
        foreach (string name in LightNames) {
            for (Node? node = container.GetNodeOrNull<CanvasItem>(name); node != null && node is not Viewport; node = node.GetParent()) {
                if (node is CanvasItem item) route.Add(item);
            }
        }
        foreach (var item in route) {
            if (Layers.TryGetValue(item, out var state)) Layers[item] = (state.Count + 1, state.Original);
            else {
                Layers[item] = (1, item.VisibilityLayer);
                item.VisibilityLayer |= LightLayer;
            }
            _routed.Add(item);
        }
        _viewport = new SubViewport {
            Name = "SeekingEdgeSharedLight", Size = new Vector2I(384, 192),
            World2D = eye.GetWorld2D(), TransparentBg = true, Disable3D = true,
            CanvasCullMask = LightLayer, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        eye.AddChildSafely(_viewport);
        material.SetShaderParameter("shared_light", _viewport.GetTexture());
        material.SetShaderParameter("has_shared_light", true);
        // Constant sampling radius; do not allocate a parameter name every frame.
        material.SetShaderParameter("light_spread", new Vector2(9.5f / 512, 9.5f / 256));
    }

    public static SeekingEdgeLight? Create(SeekingEdgeEye eye, NSovereignBladeVfx blade, ShaderMaterial material) {
        if (Mathf.Abs(eye.GlobalTransform.Determinant()) < 0.000001f) return null;
        return new SeekingEdgeLight(eye, blade, material);
    }

    public void UpdateCamera() {
        if (Mathf.Abs(_eye.GlobalTransform.Determinant()) < 0.000001f) return;
        _viewport.CanvasTransform = new Transform2D(0, Vector2.One * 0.375f, 0, new Vector2(185.625f, 105.375f))
            * _eye.GlobalTransform.AffineInverse();
    }

    public void Dispose() {
        if (_disposed) return;
        _disposed = true;
        foreach (var item in _routed) {
            if (!Layers.TryGetValue(item, out var state)) continue;
            if (state.Count > 1) Layers[item] = (state.Count - 1, state.Original);
            else {
                if (GodotObject.IsInstanceValid(item)) item.VisibilityLayer =
                    (item.VisibilityLayer & ~LightLayer) | (state.Original & LightLayer);
                Layers.Remove(item);
            }
        }
        _routed.Clear();
        if (GodotObject.IsInstanceValid(_viewport)) _viewport.QueueFreeSafely();
    }
}
