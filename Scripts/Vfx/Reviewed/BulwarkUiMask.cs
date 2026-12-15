using MegaCrit.Sts2.Core.Helpers;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace RegentFX.Scripts.Vfx.Reviewed;

// The wall draws above world VFX, but creature UI must remain
// readable. Render only the owner's real UI silhouette into a bounded mask.
// No original node is reparented, reordered, hidden, or assigned a new z-index.
internal partial class BulwarkUiMask : Node {
    internal readonly SubViewport View = new() {
        Size = new(512, 256),
        TransparentBg = true,
        Disable3D = true,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Always
    };
    internal Vector3 MapX, MapY;
    private readonly Control? _source;
    private Control? _copy;
    private readonly List<(CanvasItem Source, CanvasItem Copy)> _pairs = [];
    private readonly List<Node> _watched = [];
    private bool _dirty;
    internal BulwarkUiMask(NCreature actor) {
        _source = actor.GetNodeOrNull<Control>("HealthBar");
        Name = "BulwarkUiSilhouette";
    }

    public override void _Ready() {
        this.AddChildSafely(View);
        Rebuild();
    }

    private void Changed(Node child) => _dirty = true;
    private void Unwatch() {
        foreach (var n in _watched)
            if (GodotObject.IsInstanceValid(n)) {
                n.ChildEnteredTree -= Changed;
                n.ChildExitingTree -= Changed;
            }

        _watched.Clear();
    }

    private void Rebuild() {
        if (_source == null)
            return;
        if (_copy != null) {
            View.RemoveChild(_copy);
            _copy.Free();
        }

        Unwatch();
        _pairs.Clear();
        _copy = (Control)_source.Duplicate(0);
        void Pair(Node a, Node b) {
            // DuplicateFlags.Scripts is deliberately absent. Verify/strip before
            // entering the tree so no native UI controller or signal runs twice.
            b.SetScript(default);
            b.ProcessMode = ProcessModeEnum.Disabled;
            if (a is CanvasItem ca && b is CanvasItem cb)
                _pairs.Add((ca, cb));
            a.ChildEnteredTree += Changed;
            a.ChildExitingTree += Changed;
            _watched.Add(a);
            for (int i = 0; i < a.GetChildCount(); i++)
                Pair(a.GetChild(i), b.GetChild(i));
        }

        Pair(_source, _copy);
        View.AddChildSafely(_copy);
        _dirty = false;
    }

    internal void Sync(Node2D front) {
        if (_source == null || !GodotObject.IsInstanceValid(_source) || _copy == null)
            return;
        if (_dirty)
            Rebuild();
        foreach (var(source, copy)in _pairs) {
            copy.Visible = source.IsVisibleInTree();
            copy.Modulate = source.Modulate;
            copy.SelfModulate = source.SelfModulate;
            copy.ZIndex = source.ZIndex;
            if (source is Control a && copy is Control b) {
                b.Size = a.Size;
                b.PivotOffset = a.PivotOffset;
                b.Scale = a.Scale;
                b.Rotation = a.Rotation;
                b.Position = a.Position;
                if (a is Label label && b is Label mirrored) {
                    mirrored.Text = label.Text;
                    mirrored.VisibleCharacters = label.VisibleCharacters;
                    int size = label.GetThemeFontSize("font_size");
                    if (mirrored.GetThemeFontSize("font_size") != size)
                        mirrored.AddThemeFontSizeOverride("font_size", size);
                    var color = label.GetThemeColor("font_color");
                    if (mirrored.GetThemeColor("font_color") != color)
                        mirrored.AddThemeColorOverride("font_color", color);
                    color = label.GetThemeColor("font_outline_color");
                    if (mirrored.GetThemeColor("font_outline_color") != color)
                        mirrored.AddThemeColorOverride("font_outline_color", color);
                }

                if (a is TextureRect tex && b is TextureRect mirroredTex)
                    mirroredTex.Texture = tex.Texture;
            } else if (source is Node2D a2 && copy is Node2D b2)
                b2.Transform = a2.Transform;
        }

        _copy!.Position = new(256, 64);
        _copy.Scale = Vector2.One;
        _copy.Rotation = 0;
        _copy.PivotOffset = Vector2.Zero;
        var map = _source.GetGlobalTransform().AffineInverse() * front.GetGlobalTransform();
        MapX = new(map.X.X / 512, map.Y.X / 512, (map.Origin.X + 256) / 512);
        MapY = new(map.X.Y / 256, map.Y.Y / 256, (map.Origin.Y + 64) / 256);
    }

    public override void _ExitTree() => Unwatch();
}
