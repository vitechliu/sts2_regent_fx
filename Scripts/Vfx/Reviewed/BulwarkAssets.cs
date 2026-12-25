using MegaCrit.Sts2.Core.Helpers;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

internal static class BulwarkAssets {
    internal const string NativeScene = "res://scenes/vfx/sovereign_blade.tscn";
    internal const string Container = "SpineSword/SwordBone/ScaleContainer/";
    internal sealed class View {
        public float[] Rect { get; set; } = [];
        public float[] Tile { get; set; } = [];
        public float[] Mask { get; set; } = [];
    }

    internal sealed class AtlasForm {
        public int Form { get; set; }
        public View[] Views { get; set; } = [];
        public float[] BladeRect { get; set; } = [];
        public float BladeBase { get; set; }
        public float BladeTip { get; set; }
    }

    internal sealed class Atlas {
        public float[] AtlasSize { get; set; } = [];
        public AtlasForm[] Forms { get; set; } = [];
    }

    internal sealed class Sword {
        public int Id { get; set; }
        public float[][] Blade { get; set; } = [];
        public float[][] Hilt { get; set; } = [];
    }

    internal sealed class Mesh {
        public string Name { get; set; } = "";
        public float[][][] Quads { get; set; } = [];
    }

    internal sealed class Particle {
        public float[][] V { get; set; } = [];
        public float A { get; set; }
        public float[] C { get; set; } = [];
        public string Kind { get; set; } = "";
    }

    internal sealed class Form {
        public Sword[] Sword { get; set; } = [];
        public Mesh[] Meshes { get; set; } = [];
        public Particle[][] Particles { get; set; } = [];
    }

    internal sealed class Data {
        public Atlas Atlas { get; set; } = new();
        public Dictionary<string, string> Resources { get; set; } = [];
        public Form[] Forms { get; set; } = [];
    }

    // Endpoint UV clips are baked alongside the mesh.
    internal sealed class Stencil {
        public float[][] Lanes { get; set; } = [];
        public float[][] Clips { get; set; } = [];
    }

    private sealed class CutFile {
        public Stencil[] Forms { get; set; } = [];
    }

    internal static Stencil[]? Stencils;
    internal static Data? Geometry;
    internal static ImageTexture? Hull;
    internal static readonly Dictionary<string, string> Sprites = new() {
        ["dot"] = "res://images/vfx/dot.png",
        ["flash"] = "res://images/vfx/dot.png",
        ["shadow"] = "res://images/vfx/common/common_glow.png",
        ["smoke"] = "res://images/vfx/starry_impact/starry_impact_smoke_flipbook.png",
        ["star"] = "res://images/vfx/starry_impact/starry_impact_small_star.png",
        ["speck"] = "res://images/vfx/common/common_glow_speck.png",
        ["spark"] = "res://images/packed/vfx/generic/sparkle.png"
    };
    private static void DecodeAnimation() {
        Stencils ??= VisualAssets.DecodeAnimation<CutFile>("wall-cuts").Forms;
        Geometry ??= VisualAssets.DecodeAnimation<Data>("bulwark");
    }

    internal static async Task PreloadAsync() {
        // Only decompress managed data off-thread. Scenes, textures and shaders use the main thread.
        if (Stencils == null || Geometry == null)
            await Task.Run(DecodeAnimation);
        Preload();
    }

    internal static void Preload() {
        DecodeAnimation();
        VisualAssets.Texture("bulwark-hilts.png");
        VisualAssets.Shader("bulwark");
        VisualAssets.Shader("bulwark-add");
        foreach (var r in Geometry.Resources.Values)
            VisualAssets.Texture(r);
        foreach (var r in Sprites.Values)
            VisualAssets.Texture(r);
        if (Hull != null)
            return;
        using var im = VisualAssets.Texture(Geometry.Resources["uRimOutline"]).GetImage();
        if (im.IsCompressed())
            im.Decompress();
        im.Convert(Image.Format.Rgba8);
        var bytes = im.GetData();
        int w = im.GetWidth(), h = im.GetHeight();
        var data = new byte[96 * 246 * 4];
        var left = new int[h];
        var right = new int[h];
        for (int y = 0; y < h; y++) {
            left[y] = w;
            right[y] = -1;
            for (int x = 0; x < w; x++) {
                int i = (y * w + x) * 4;
                if (Math.Min(bytes[i], Math.Min(bytes[i + 1], bytes[i + 2])) * bytes[i + 3] >= 230 * 255) {
                    left[y] = Math.Min(left[y], x);
                    right[y] = x;
                }
            }
        }

        for (int y = 0; y < 246; y++)
            for (int x = 0; x < 96; x++) {
                float nativeX = -192 + (x + .5f) * 4, nativeY = -1050 + (y + .5f) * 4;
                int sy = Mathf.Clamp((int)((nativeY + 1025) / 959.0015f * h), 0, h - 1);
                float sx = (nativeX + 160.004f) / 326 * w;
                float edge = Math.Min(sx - left[sy], right[sy] - sx);
                float a = right[sy] < 0 ? 0 : Mathf.Clamp((edge + 4) / 3, 0, 1);
                int j = (y * 96 + x) * 4;
                data[j] = data[j + 1] = data[j + 2] = 255;
                data[j + 3] = (byte)(a * 255);
            }

        using var mask = Image.CreateFromData(96, 246, false, Image.Format.Rgba8, data);
        Hull = ImageTexture.CreateFromImage(mask);
    }
}

// One small native blade surface per combat, shared by every cast/owner. The
// native textures/materials remain ResourceLoader-cached, never copied to PCK.
internal partial class BulwarkBladeSurface : Node {
    private static WeakReference<BulwarkBladeSurface>? _current;
    internal SubViewport View = null !;
    private int _users;
    internal void Acquire() {
        _users++;
        View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    internal void Release() {
        _users = Math.Max(0, _users - 1);
        if (_users == 0)
            View.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    internal static BulwarkBladeSurface Get(Node room, Node scene) {
        if (_current?.TryGetTarget(out var value) == true && GodotObject.IsInstanceValid(value) &&
            !value.IsQueuedForDeletion() && value.GetParent() == room)
            return value;
        value = new() {
            Name = "BulwarkSharedNativeBlade"
        };
        // 在加入场景树前完成初始化，让失败能直接返回出牌补丁，避免缓存空白剑身。
        try {
            value.Initialize(scene);
            room.AddChildSafely(value);
        } catch {
            value.Free();
            throw;
        }
        _current = new(value);
        return value;
    }

    public override void _Process(double delta) {
        if (!MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress)
            QueueFree();
    }

    private void Initialize(Node scene) {
        View = new SubViewport {
            Size = new(96, 246),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        this.AddChildSafely(View);
        var host = new Node2D {
            Scale = new(.25f, .25f),
            Position = new(48, 262.5f)
        };
        View.AddChildSafely(host);
        foreach (var name in new[] {
            "Blade",
            "SteppedFireMix",
            "Blade2",
            "YellowDots",
            "BladeOutline2"
        }) {
            var node = scene.GetNodeOrNull<Node>(BulwarkAssets.Container + name)
                ?? throw new InvalidDataException($"君王之剑缺少剑身节点 {name}");
            node.GetParent().RemoveChild(node);
            host.AddChildSafely(node);
        }
    }
}
