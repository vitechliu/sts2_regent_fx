using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Patches;

namespace RegentFX.Scripts.Vfx.Reviewed;

// A row maps world coordinates onto the three solid surfaces of one foreground blade.
// The native sword scene shares its textures across instances; pose and form are per sword.
internal sealed class NeutronSwordOcclusion : IDisposable {
    private const string Container = "SpineSword/SwordBone/ScaleContainer/";
    private const int MapWidth = 6;
    private static readonly StringName CountKey = "sword_count";
    private readonly NCreature _actor;
    private readonly ShaderMaterial[] _materials;
    private readonly Dictionary<NSovereignBladeVfx, Parts> _swords = [];
    private Image? _maps;
    private ImageTexture? _mapTexture;
    private ImageTexture? _bladeMask;
    private bool _eyeTexturesBound;
    public int FrontSwordCount { get; private set; }

    private sealed record Parts(TextureRect Outline, TextureRect Hilt, TextureRect LargeHilt);

    internal NeutronSwordOcclusion(NCreature actor, ShaderMaterial[] materials) {
        _actor = actor;
        _materials = materials;
        actor.ChildEnteredTree += AddSword;
        actor.ChildExitingTree += RemoveSword;
        foreach (var child in actor.GetChildren()) AddSword(child);
    }

    private void AddSword(Node child) {
        if (child is not NSovereignBladeVfx sword) return;
        var outline = sword.GetNodeOrNull<TextureRect>(Container + "BladeOutline2");
        var hilt = sword.GetNodeOrNull<TextureRect>(Container + "Hilt");
        var largeHilt = sword.GetNodeOrNull<TextureRect>(Container + "Hilt2");
        if (outline?.Texture == null || hilt?.Texture == null || largeHilt?.Texture == null) return;

        _swords[sword] = new Parts(outline, hilt, largeHilt);
    }

    private void RemoveSword(Node child) {
        if (child is NSovereignBladeVfx sword) _swords.Remove(sword);
    }

    private void BindTexture(StringName key, Texture2D texture) {
        foreach (var material in _materials) material.SetShaderParameter(key, texture);
    }

    private static ImageTexture CreateBladeMask(Texture2D texture) {
        // The native outline uses white edges on opaque black. Fill the span between edges.
        using var source=texture.GetImage();
        if(source.IsCompressed())source.Decompress();
        source.Convert(Image.Format.Rgba8);
        int w=source.GetWidth(),h=source.GetHeight();var pixels=source.GetData();
        var mask=new byte[w*h*2];
        for(int y=0;y<h;y++){
            int left=w,right=-1;
            for(int x=0;x<w;x++){
                int i=(y*w+x)*4;
                if(Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]))*pixels[i+3]>=230*255){left=Math.Min(left,x);right=x;}
            }
            for(int x=0;x<w;x++){int i=(y*w+x)*2;mask[i]=255;mask[i+1]=(byte)(x>=left&&x<=right?255:0);}
        }
        using var image=Image.CreateFromData(w,h,false,Image.Format.La8,mask);
        return ImageTexture.CreateFromImage(image);
    }

    private void EnsureMapCapacity(int count) {
        if (_maps != null && _maps.GetHeight() >= count) return;
        _maps?.Dispose();
        _maps = Image.CreateEmpty(MapWidth, count, false, Image.Format.Rgbaf);
        if (_mapTexture == null) {
            _mapTexture = ImageTexture.CreateFromImage(_maps);
            BindTexture("sword_maps", _mapTexture);
        } else {
            _mapTexture.SetImage(_maps);
        }
    }

    private void WriteMap(int row, int column, CanvasItem item, Vector2 size, Vector2 offset, float flag = 0) {
        var normalize = new Transform2D(new Vector2(1 / size.X, 0), new Vector2(0, 1 / size.Y), -offset / size);
        var map = normalize * item.GetGlobalTransform().AffineInverse();
        _maps!.SetPixel(column, row, new Color(map.X.X, map.Y.X, map.Origin.X, flag));
        _maps.SetPixel(column + 1, row, new Color(map.X.Y, map.Y.Y, map.Origin.Y));
    }

    private void WriteRect(int row, int column, TextureRect rect, float flag = 0) {
        var size = rect.Size;
        var offset = Vector2.Zero;
        if (rect.StretchMode == TextureRect.StretchModeEnum.KeepAspectCentered) {
            var native = rect.Texture.GetSize();
            size = native * Math.Min(size.X / native.X, size.Y / native.Y);
            offset = (rect.Size - size) / 2;
        }
        WriteMap(row, column, rect, size, offset, flag);
    }

    private void WriteSword(int row, NSovereignBladeVfx sword, Parts parts) {
        if (_bladeMask == null) {
            _bladeMask = CreateBladeMask(parts.Outline.Texture);
            BindTexture("sword_blade_mask", _bladeMask);
            BindTexture("sword_hilt", parts.Hilt.Texture);
            BindTexture("sword_large_hilt", parts.LargeHilt.Texture);
        }
        WriteRect(row, 0, parts.Outline);
        bool large = parts.LargeHilt.Visible;
        WriteRect(row, 2, large ? parts.LargeHilt : parts.Hilt, large ? 1 : 0);

        var eye = SeekingEdgePatch.FindEye(sword);
        if (eye == null || !eye.IsVisibleInTree()) {
            _maps!.SetPixel(4, row, default); // An alpha of zero skips the eye lookup.
            return;
        }
        var surface = eye.GetNode<Sprite2D>("Surface");
        var material = (ShaderMaterial)surface.Material;
        if (!_eyeTexturesBound) {
            BindTexture("sword_eye", (Texture2D)material.GetShaderParameter("eye_static"));
            BindTexture("sword_large_eye", (Texture2D)material.GetShaderParameter("eye_static_advanced"));
            _eyeTexturesBound = true;
        }
        WriteMap(row, 4, surface, surface.Texture.GetSize(), surface.Offset, eye.AppearanceAlpha);
    }

    internal void Update(Node2D front, Sprite2D[] balls, Sprite2D[] glows) {
        int count = 0;
        foreach (var (sword, parts) in _swords) {
            if (sword._isBehindCharacter || !sword.IsVisibleInTree() ||
                Math.Abs(parts.Outline.GetGlobalTransform().Determinant()) < 0.000001f) continue;
            EnsureMapCapacity(_swords.Count);
            WriteSword(count++, sword, parts);
        }
        if (count == 0 && FrontSwordCount == 0) return;
        FrontSwordCount = count;
        if (count > 0) _mapTexture!.Update(_maps!);
        for (int i = 0; i < _materials.Length; i++) {
            bool onFront = i < 3 || (i < 6 ? balls[i - 3] : glows[i - 6]).GetParent() == front;
            _materials[i].SetShaderParameter(CountKey, onFront ? count : 0);
        }
    }

    public void Dispose() {
        if (GodotObject.IsInstanceValid(_actor)) {
            _actor.ChildEnteredTree -= AddSword;
            _actor.ChildExitingTree -= RemoveSword;
        }
        _swords.Clear();
        _maps?.Dispose();
        _mapTexture?.Dispose();
        _bladeMask?.Dispose();
    }
}
