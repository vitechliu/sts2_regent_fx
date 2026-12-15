using MegaCrit.Sts2.Core.Helpers;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Planets use actor alpha independently of the cloud layers.
// Render a pose-only mirror into our own bounded target. Native nodes, their
// materials, visibility layers and animation state are never modified.
internal sealed class DecisionsActorMask : IDisposable {
    private static GDScript? _poseScript;
    internal static void Preload() => _poseScript ??= ResourceLoader.Load<GDScript>(VisualAssets.Root + "decisions-actor-pose.gd");
    private readonly SubViewport _viewport;
    private readonly Node2D _source;
    private readonly ShaderMaterial _alpha = new() {
        Shader = VisualAssets.Shader("decisions-actor-alpha")
    };
    private readonly List<Mirror> _mirrors = [];
    private float _scanAt;
    internal Texture2D Texture => _viewport.GetTexture();
    internal Transform2D WorldToUv { get; private set; }

    internal DecisionsActorMask(Node parent, Node2D source) {
        _source = source;
        _viewport = new() {
            Name = "DecisionsActorMask",
            Size = new(512, 384),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        parent.AddChildSafely(_viewport);
        Scan(source);
    }

    private void Scan(Node node) {
        if (node is Node2D n && n.IsVisibleInTree() && !_mirrors.Any(m => m.Source == n)) {
            if (node.GetClass() == "SpineSprite")
                _mirrors.Add(new(n, _viewport, _alpha));
            else if (node is Sprite2D sprite)
                _mirrors.Add(new(sprite, _viewport, _alpha));
        }

        foreach (var child in node.GetChildren())
            Scan(child);
    }

    internal void Update(Transform2D galaxy, float scale, float age) {
        // Same bounded region as the planets/halos, independent of resolution.
        var localToUv = new Transform2D(new(1 / (640 * scale), 0), new(0, 1 / (480 * scale)), new(.5f, .5f));
        WorldToUv = localToUv * galaxy.AffineInverse();
        var toPixels = new Transform2D(new(512, 0), new(0, 384), Vector2.Zero) * WorldToUv;
        if (age >= _scanAt) {
            Scan(_source);
            _scanAt = age + .5f;
        }

        foreach (var mirror in _mirrors)
            mirror.Update(toPixels);
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private sealed class Mirror : IDisposable {
        internal readonly Node2D Source;
        private readonly Node2D _copy;
        private readonly GodotObject? _pose;
        private static readonly StringName UpdateSkeleton = "update_skeleton", Release = "release";
        private readonly Variant[] _zero = [0f];
        internal Mirror(Node2D source, Node parent, ShaderMaterial alpha) {
            Source = source;
            _copy = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
            _copy.Call("set_update_mode", 2);
            _copy.Call("set_skeleton_data_res", source.Call("get_skeleton_data_res"));
            foreach (string kind in new[] {
                "normal",
                "additive",
                "multiply",
                "screen"
            }

            )
                _copy.Set(kind + "_material", alpha);
            parent.AddChildSafely(_copy);
            Preload();
            _pose = _poseScript!.New(source, _copy).AsGodotObject();
        }

        internal Mirror(Sprite2D source, Node parent, ShaderMaterial alpha) {
            Source = source;
            _copy = new Sprite2D {
                Material = alpha
            };
            parent.AddChildSafely(_copy);
        }

        internal void Update(Transform2D toPixels) {
            _copy.Visible = GodotObject.IsInstanceValid(Source) && Source.IsInsideTree() && Source.IsVisibleInTree();
            if (!_copy.Visible)
                return;
            _copy.Transform = toPixels * Source.GlobalTransform;
            float alpha = Source.SelfModulate.A;
            for (CanvasItem? item = Source; item != null; item = item.GetParent() as CanvasItem)
                alpha *= item.Modulate.A;
            _copy.Modulate = new(1, 1, 1, alpha);
            if (_copy is Sprite2D sprite && Source is Sprite2D original) {
                sprite.Texture = original.Texture;
                sprite.Hframes = original.Hframes;
                sprite.Vframes = original.Vframes;
                sprite.Frame = original.Frame;
                sprite.Offset = original.Offset;
                sprite.Centered = original.Centered;
                sprite.FlipH = original.FlipH;
                sprite.FlipV = original.FlipV;
                sprite.RegionEnabled = original.RegionEnabled;
                sprite.RegionRect = original.RegionRect;
            } else
                _copy.Call(UpdateSkeleton, _zero);
        }

        public void Dispose() {
            if (_pose != null) {
                _pose.Call(Release);
                _pose.Dispose();
            }

            _copy.QueueFree();
        }
    }

    public void Dispose() {
        foreach (var mirror in _mirrors)
            mirror.Dispose();
        _alpha.Dispose();
        _viewport.QueueFree();
    }
}
