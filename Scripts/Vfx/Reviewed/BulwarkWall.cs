using MegaCrit.Sts2.Core.Helpers;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace RegentFX.Scripts.Vfx.Reviewed;

public partial class BulwarkWall : Node2D {
    // Hold after the arrival flash, then play the full exit.
    public const float StableAt = 1.035f, StableDuration = .6f;
    public const float ExitAt = StableAt + StableDuration, Duration = ExitAt + 1.15f;
    private static readonly string Toggle = Cards.CardFX.GetToggleKey(typeof(Cards.Bulwark));
    private sealed record Batch(VisualMesh Mesh, ShaderMaterial Material, float[][][] Quads, string Name, int Mode);
    private readonly List<Batch> _batches = [];
    private readonly Dictionary<string, Batch> _particles = [];
    private static readonly int[] Triangle = [0, 1, 2, 0, 2, 3];
    private static readonly StringName TimeKey = "uRimTime", GrowthKey = "growth", HiltAlphaKey = "hilt_alpha", OpacityKey = "opacity", BladeMapKey = "blade_map", HiltMapKey = "hilt_map";
    private readonly Vector3[] _bladeMap = new Vector3[8], _hiltMap = new Vector3[8];
    private readonly Vector4[] _hiltTiles = new Vector4[4], _socketTiles = new Vector4[4];
    private readonly Node2D _front = new() {
        Name = "BulwarkFront"
    }, _floor = new() {
        Name = "BulwarkContactShadows"
    };
    private readonly List<CpuParticles2D> _flames = [];
    private SubViewport? _fireView;
    private NCreature _actor = null !;
    private BulwarkAssets.Form _form = null !;
    private BulwarkAssets.AtlasForm _atlas = null !;
    private Vector3 _lanes;
    private float _sizeMix;
    private int _clipStride, _clipBase;
    private float[][] _cuts = [];
    private int _particleBase;
    private readonly Dictionary<float[][], float[]> _fixedClips = [];
    private float _age, _group, _sword, _lift = -1, _opacity;
    private Texture2D _blade = null !;
    private BulwarkBladeSurface? _surface;
    private BulwarkUiMask? _uiMask;
    private int _lastFrame = -1;
    public float Age => _age;
    public float Damage { get; private set; }
    public int Form => Damage >= 60 ? 2 : 1;
    public int ParticleCount { get; private set; }
    public ulong OwnerId => _actor.Entity.Player?.NetId ?? 0;

    public static void Preload() => BulwarkAssets.Preload();
    private static float C(float x) => Mathf.Clamp(x, 0, 1);
    private static float S(float a, float b, float x) => VisualAssets.Smooth((x - a) / (b - a));
    private static float ForgeAge(float t) => t <= .295f ? C((t - .075f) / .22f) * .56f : .56f + (t - .295f) * 1.9f;
    private static Vector4 Tile(float[] r) => new(r[0] / 2236, r[1] / 1269, r[2] / 2236, r[3] / 1269);
    internal void Initialize(NCreature actor, NCombatRoom room, float damage) {
        Preload();
        _actor = actor;
        Damage = damage;
        _group = 1 + .5f * C((damage - 20) / 180);
        _sword = (.9f + 1.1f * C(damage / 200)) / 1.01f;
        _form = BulwarkAssets.Geometry!.Forms[Form - 1];
        _atlas = BulwarkAssets.Geometry.Atlas.Forms[Form - 1];
        var stencil = BulwarkAssets.Stencils![Form - 1];
        int range = Form == 1 && damage > 20 ? 1 : 0;
        _sizeMix = Form == 2 ? C((damage - 60) / 140) : range == 0 ? C(damage / 20) : C((damage - 20) / 40);
        _clipStride = 1 + 8 * stencil.Lanes.Length;
        _clipBase = 1 + 8 * range;
        _cuts = stencil.Clips;
        Vector3 Lane(float[] p) => new(p[0], p[1], p[2]);
        _lanes = Lane(stencil.Lanes[range]).Lerp(Lane(stencil.Lanes[range + 1]), _sizeMix);
        foreach (var m in _form.Meshes)
            foreach (var q in m.Quads) {
                var clip = _cuts[_particleBase++];
                if (clip.Length > 0)
                    _fixedClips[q] = clip;
            }

        ProcessPriority = 101;
        // 返回主菜单会释放原版场景。每次出牌从当前对局取一次，剑身和火焰共用临时实例。
        var scene = VFXUtil.GenVFXNode(BulwarkAssets.NativeScene);
        try {
            BuildWall(actor, room, scene);
        } finally {
            scene.Free();
        }
        Update(0);
    }

    private void BuildWall(NCreature actor, NCombatRoom room, Node scene) {
        _surface = BulwarkBladeSurface.Get(room, scene);
        _surface.Acquire();
        _blade = _surface.View.GetTexture();
        room.BackCombatVfxContainer.AddChildSafely(_floor);
        room.BackCombatVfxContainer.MoveChild(_floor, 0);
        // Follow the real card owner, independent of character/skin bones.
        // Existing world front passes range through Convergence's Z=4.
        // Stay within the combat world's layer, below the separate card/HUD UI.
        actor.AddChildSafely(_front);
        _front.ZIndex = 5;
        // Draw the wall above combat effects. A UI alpha
        // mask protects creature UI while preserving all original z-indices.
        if (actor.GetNodeOrNull<Node>("HealthBar")is { } health)
            actor.MoveChild(_front, health.GetIndex());
        _uiMask = new BulwarkUiMask(actor);
        this.AddChildSafely(_uiMask);
        foreach (var v in _atlas.Views.Select((v, i) => (v, i))) {
            _hiltTiles[v.i] = Tile(v.v.Tile);
            _socketTiles[v.i] = Tile(v.v.Mask);
        }

        AddStatic("shadow", 6, BulwarkAssets.Sprites["shadow"], _floor);
        foreach (var sword in _form.Sword) {
            var blade = Add("blade" + sword.Id, 1, [sword.Blade], _blade);
            blade.Material.SetShaderParameter("tile", _hiltTiles[sword.Id]);
            var hilt = Add("hilt" + sword.Id, 0, [sword.Hilt]);
            hilt.Material.SetShaderParameter("tile", _hiltTiles[sword.Id]);
            var slot = Add("slot" + sword.Id, 1, [sword.Blade], _blade);
            slot.Material.SetShaderParameter("use_socket", true);
            slot.Material.SetShaderParameter("socket", _socketTiles[sword.Id]);
        }

        AddFire(scene);
        AddParticle("spark", 10);
        AddStatic("wall", 2);
        AddStatic("wall", 3);
        AddStatic("glow0", 4, add: true);
        AddStatic("glow1", 4, add: true);
        AddStatic("core0", 5);
        AddStatic("core1", 5);
        AddParticle("dot", 7, true);
        AddParticle("flash", 7, true);
        AddParticle("smoke", 8);
        AddParticle("star", 11, true);
        AddParticle("speck", 9, true);
    }

    private Batch Add(string name, int mode, float[][][] quads, Texture2D? texture = null, Node? parent = null, bool add = false, int capacity = 0) {
        var material = new ShaderMaterial {
            Shader = VisualAssets.Shader(add ? "bulwark-add" : "bulwark")
        };
        material.SetShaderParameter("lane_edges", _lanes);
        material.SetShaderParameter("mode", mode);
        material.SetShaderParameter("hilt_atlas", VisualAssets.Texture("bulwark-hilts.png"));
        material.SetShaderParameter("blade_surface", _blade);
        material.SetShaderParameter("blade_hull", BulwarkAssets.Hull!);
        material.SetShaderParameter("blade_crop", Form == 1 ? 228f / 246 : 1f);
        material.SetShaderParameter("hilt_tiles", _hiltTiles);
        material.SetShaderParameter("socket_tiles", _socketTiles);
        if (parent != _floor && _uiMask != null)
            material.SetShaderParameter("ui_mask", _uiMask.View.GetTexture());
        foreach (var r in BulwarkAssets.Geometry!.Resources)
            if (r.Key.StartsWith('u'))
                material.SetShaderParameter(r.Key, VisualAssets.Texture(r.Value));
        var mesh = new VisualMesh(parent ?? _front, "Bulwark_" + name, Math.Max(6, capacity > 0 ? capacity : quads.Length * 6), texture, material);
        var batch = new Batch(mesh, material, quads, name, mode);
        _batches.Add(batch);
        return batch;
    }

    private void AddStatic(string name, int mode, string? texture = null, Node? parent = null, bool add = false) {
        var q = _form.Meshes.First(m => m.Name == name).Quads;
        var b = Add(name, mode, q, texture == null ? null : VisualAssets.Texture(texture), parent, add);
        if (name.EndsWith('1'))
            b.Material.SetShaderParameter("rim_side", 1f);
    }

    private void AddParticle(string kind, int mode, bool add = false) {
        var b = Add(kind, mode, [], VisualAssets.Texture(BulwarkAssets.Sprites[kind]), add: add, capacity: 256 * 6);
        _particles.Add(kind, b);
        if (kind == "smoke")
            b.Material.SetShaderParameter("tint", new Color(.85f, .95f, 1));
        if (kind == "star")
            b.Material.SetShaderParameter("tint", new Color(.72f, .9f, 1));
        if (kind == "speck")
            b.Material.SetShaderParameter("tint", new Color(.32f, .68f, 1));
    }

    private void AddFire(Node scene) {
        _fireView = new SubViewport {
            Size = new(147, 306),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        this.AddChildSafely(_fireView);
        // Align the native ScaleContainer with the captured frames, including the
        // original rest-pose rotation and crop origin (forge localRect -25,-32).
        var host = new Node2D {
            Transform = new(new(.199929491f, .005308178f), new(-.005308178f, .199929491f), new(76.492039f, 234.929615f))
        };
        _fireView.AddChildSafely(host);
        foreach (var name in new[] {
            "SpawnFlamesBack",
            "SpawnFlames"
        }) {
            var original = scene.GetNodeOrNull<GpuParticles2D>(BulwarkAssets.Container + name)
                ?? throw new InvalidDataException($"君王之剑缺少火焰节点 {name}");
            // Native particle parameters/material/texture, with the simulation on
            // the same process clock as the moving blade (not the render clock).
            var node = new CpuParticles2D();
            node.ConvertFromParticles(original);
            node.Transform = original.Transform;
            node.Material = original.Material;
            // CPU conversion has no separate alpha_curve property. Fold the
            // native lifetime-alpha curve into its color gradient, or the fire
            // becomes a solid overbright patch instead of fading native tongues.
            if (original.ProcessMaterial is ParticleProcessMaterial process && process.AlphaCurve is CurveTexture alpha) {
                var colors = new Color[65];
                var offsets = new float[65];
                var ramp = (process.ColorRamp as GradientTexture1D)?.Gradient;
                for (int i = 0; i < 65; i++) {
                    float u = i / 64f;
                    offsets[i] = u;
                    colors[i] = ramp?.Sample(u) ?? Colors.White;
                    colors[i].A *= alpha.Curve.SampleBaked(u);
                }

                node.ColorRamp = new Gradient {
                    Offsets = offsets,
                    Colors = colors
                };
            }

            node.OneShot = true;
            node.Emitting = false;
            node.SpeedScale = 0;
            node.UseFixedSeed = true;
            node.Seed = name == "SpawnFlames" ? 41u : 73u;
            node.ProcessPriority = 102;
            host.AddChildSafely(node);
            node.Restart();
            _flames.Add(node);
        }

        foreach (var sword in _form.Sword) {
            var rect = _atlas.BladeRect;
            float ratio = (_atlas.BladeTip - _atlas.BladeBase) / 182;
            float x = (-25 - rect[0]) / rect[2], y = (256 - _atlas.BladeTip - 32 * ratio - rect[1]) / rect[3], w = 147 / rect[2], h = 306 * ratio / rect[3];
            float[] Corner(float u, float v) {
                var a = sword.Blade[0];
                var b = sword.Blade[1];
                var d = sword.Blade[3];
                var p = new float[8];
                for (int j = 0; j < 6; j++)
                    p[j] = a[j] + (b[j] - a[j]) * u + (d[j] - a[j]) * v;
                return p;
            }

            var q = new[] {
                Corner(x, y),
                Corner(x + w, y),
                Corner(x + w, y + h),
                Corner(x, y + h)
            };
            q[0][6] = 0;
            q[0][7] = 0;
            q[1][6] = 1;
            q[1][7] = 0;
            q[2][6] = 1;
            q[2][7] = 1;
            q[3][6] = 0;
            q[3][7] = 1;
            Add("fire" + sword.Id, 12, [q], _fireView.GetTexture());
        }
    }

    private Vector2 Point(float[] p, float lift = 0) => new(p[0] * _group + p[3] * _sword, p[1] * _group + p[4] * _sword - lift * .781410918f);
    private void Quad(VisualMesh mesh, float[][] q, float alpha, float lift = 0, float[]? clips = null) {
        if (clips == null || clips.Length == 0) {
            foreach (int i in Triangle)
                mesh.Vertex(Point(q[i], lift), new Color(0, 0, 0, alpha), new(q[i][6], q[i][7]));
            return;
        }

        // Two independent stencil coordinates for steel and guard. Only the
        // occasional wide puff has multiple disjoint horizontal sprite lanes.
        for (int block = 0; block < clips.Length; block += _clipStride) {
            float id = (clips[block] + 1) * .1f;
            foreach (int i in Triangle) {
                int k = block + _clipBase + i * 2;
                float blade = Mathf.Lerp(clips[k], clips[k + 8], _sizeMix);
                float hilt = Mathf.Lerp(clips[k + 1], clips[k + 9], _sizeMix);
                mesh.Vertex(Point(q[i], lift), new Color(.5f + blade / 8192, .5f + hilt / 8192, id, alpha), new(q[i][6], q[i][7]));
            }
        }
    }

    private void Shadow(VisualMesh mesh, float[][] q, float spread) {
        var center = (Point(q[0]) + Point(q[2])) * .5f;
        foreach (int i in Triangle)
            mesh.Vertex(center + (Point(q[i]) - center) * spread, new Color(0, 0, 0, 1), new(q[i][6], q[i][7]));
    }

    private void Map(Vector3[] maps, int id, float[][] q) {
        var a = Point(q[0], _lift);
        var b = Point(q[1], _lift);
        var d = Point(q[3], _lift);
        var inv = new Transform2D(b - a, d - a, a).AffineInverse();
        int j = id * 2;
        maps[j] = new(inv.X.X, inv.Y.X, inv.Origin.X);
        maps[j + 1] = new(inv.X.Y, inv.Y.Y, inv.Origin.Y);
    }

    private void Update(float dt) {
        float t = _age, exit = t - ExitAt, arrival = t - .295f;
        float nativeAge = ForgeAge(t);
        float lift = 1.35f;
        if (t >= .075f && t < .295f) {
            float u = (t - .075f) / .22f;
            lift *= 1 - (.7f * u + .3f * u * u * u);
        } else if (t >= .295f) {
            lift = 0;
            float r = t - .345f;
            if (r >= 0 && r < .025f) {
                float u = r / .025f;
                lift = .012f * (1 - (1 - u) * (1 - u));
            } else if (r >= .025f && r < .065f) {
                float u = (r - .025f) / .04f;
                lift = .012f * (1 - u * u);
            }
        }

        lift *= 344 * _sword;
        _opacity = C(t / .065f);
        float hilt = 1 - S(.36f, .49f, exit), blade = Math.Min(C((nativeAge - .05f) / .47f), 1 - C((exit - .21f) / .15f));
        float line = C(arrival / .08f) * S(0, .065f, arrival) * (1 - S(.12f, .21f, exit));
        float body = line * S(.18f, .28f, arrival) * (1 - S(0, .12f, exit));
        float scale = Math.Max(.0001f, Math.Abs(_actor.Visuals.Scale.X));
        float face = VFXUtil.IsCharacterFacingRight(_actor.Entity) ? 1 : -1;
        _front.Transform = new Transform2D(0, new Vector2(face * scale, scale), 0, new(0, -20 * scale));
        _floor.GlobalTransform = _actor.GetGlobalTransform() * _front.Transform;
        _uiMask?.Sync(_front);
        if (Math.Abs(_lift - lift) > .00001f || _lastFrame < 0) {
            _lift = lift;
            foreach (var sword in _form.Sword) {
                Map(_bladeMap, sword.Id, sword.Blade);
                Map(_hiltMap, sword.Id, sword.Hilt);
            }

            foreach (var b in _batches) {
                b.Material.SetShaderParameter(BladeMapKey, _bladeMap);
                b.Material.SetShaderParameter(HiltMapKey, _hiltMap);
                if (b.Quads.Length == 0)
                    continue;
                b.Mesh.Clear();
                foreach (var q in b.Quads) {
                    if (b.Name == "shadow")
                        Shadow(b.Mesh, q, 1 + Math.Min(1.5f, _lift / (344 * _sword)) * .3f);
                    else
                        Quad(b.Mesh, q, 1, _lift, _fixedClips.GetValueOrDefault(q));
                }

                b.Mesh.Commit();
            }
        }

        foreach (var b in _batches) {
            if (b.Mode != 6 && _uiMask != null) {
                b.Material.SetShaderParameter("ui_map_x", _uiMask.MapX);
                b.Material.SetShaderParameter("ui_map_y", _uiMask.MapY);
            }

            float visibleBlade = 1 - (256 - (_atlas.BladeBase + (_atlas.BladeTip - _atlas.BladeBase) * blade) - _atlas.BladeRect[1]) / _atlas.BladeRect[3];
            b.Material.SetShaderParameter(TimeKey, t * .5f);
            b.Material.SetShaderParameter(GrowthKey, blade <= 0 ? 0 : visibleBlade);
            b.Material.SetShaderParameter(HiltAlphaKey, hilt * _opacity);
            float alpha = b.Mode switch {
                0 => hilt * _opacity,
                1 => _opacity,
                2 or 3 => body,
                4 or 5 => line,
                6 => .62f * hilt * _opacity / (1 + _lift / (344 * _sword) * 2.5f),
                _ => 1
            };
            if (b.Name.StartsWith("fire"))
                alpha = _opacity * (1 - S(.75f, .92f, nativeAge));
            if (b.Name == "dot")
                alpha = line * S(.30f, .65f, arrival) * (1 - S(0, .12f, exit));
            if (b.Name == "flash")
                alpha = line;
            b.Material.SetShaderParameter(OpacityKey, alpha);
            if (b.Quads.Length > 0)
                b.Mesh.Node.Visible = alpha > .003f;
        }

        float flameStep = dt > 0 ? 1.4f * (nativeAge - ForgeAge(t - dt)) / dt : 0;
        foreach (var f in _flames)
            f.SpeedScale = flameStep;
        if (_fireView != null && nativeAge >= .92f)
            _fireView.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        int frame = Math.Clamp((int)(t * 60), 0, _form.Particles.Length - 1);
        if (frame != _lastFrame) {
            foreach (var b in _particles.Values)
                b.Mesh.Clear();
            ParticleCount = 0;
            int start = _particleBase;
            for (int i = 0; i < frame; i++)
                start += _form.Particles[i].Length;
            foreach (var p in _form.Particles[frame]) {
                var clip = _cuts[start++];
                if (p.A <= .003f)
                    continue;
                Quad(_particles[p.Kind].Mesh, p.V, p.A, clips: clip);
                ParticleCount++;
            }

            foreach (var b in _particles.Values)
                b.Mesh.Commit();
            _lastFrame = frame;
        }
    }

    public override void _Process(double delta) {
        // 初始化失败时 QueueFree 要到帧末才生效，不能再访问未创建的粒子。
        if (IsQueuedForDeletion())
            return;
        if (!GodotObject.IsInstanceValid(_actor) || !_actor.IsInsideTree() || _actor.Entity.IsDead || !Setting.CanShowEffects(_actor.Entity.Player) || !MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress || !Setting.ToggleEnabled(Toggle)) {
            QueueFree();
            return;
        }

        float old = _age;
        _age += (float)delta;
        // Trigger the short vertical impact once when the wall rises.
        // This is a visual callback on our clock; native card tasks never wait on it.
        if (old < .295f && _age >= .295f)
            NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short, 90f);
        if (_age >= Duration) {
            QueueFree();
            return;
        }

        Update((float)delta);
    }

    public override void _ExitTree() {
        if (_surface != null && GodotObject.IsInstanceValid(_surface))
            _surface.Release();
        _surface = null;
        foreach (var b in _batches)
            b.Mesh.Dispose();
        _batches.Clear();
        if (GodotObject.IsInstanceValid(_front))
            _front.QueueFree();
        if (GodotObject.IsInstanceValid(_floor))
            _floor.QueueFree();
    }
}
