using MegaCrit.Sts2.Core.Helpers;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Reuse the game's visible starry-impact layers, flipbooks and scale curves.
// Our core and purple underlay use local palettes. Native resources are never edited
// or copied into the mod pack; instances are reused and freed with the planet.
internal sealed class DecisionsNativeFlash {
    internal const float Duration = .25f;
    internal const float TailDuration = 1.5f;
    internal const float ScalePerRadius = .024f;
    internal const string Source = "res://scenes/vfx/vfx_starry_impact.tscn";
    private static PackedScene? _scene;
    private static ShaderMaterial? _gold;
    private static ShaderMaterial? _purple;
    private static ParticleProcessMaterial? _smokeProcess, _glowProcess;
    private readonly Node2D _parent;
    private readonly List<Node2D> _effects = [];
    private readonly List<Node2D> _underlays = [];
    private readonly List<GpuParticles2D[]> _particles = [];
    private int _slot = -1;
    private float _previousAge = -1;
    internal static void Preload() {
        if (_scene != null)
            return;
        _scene = ResourceLoader.Load<PackedScene>(Source) ?? throw new InvalidDataException("Missing native Decisions flash: " + Source);
        var template = _scene.Instantiate<Node2D>();
        var core = template.GetNode<GpuParticles2D>("vfx_starry_impact_core");
        _gold = (ShaderMaterial)core.Material.Duplicate();
        var smoke = template.GetNode<GpuParticles2D>("vfx_starry_impact_smoke_flipbook");
        _purple = (ShaderMaterial)smoke.Material.Duplicate();
        // Exact existing shade/body colours from layers 2 and 1, respectively.
        // Keep native texture contrast, alpha, flipbook and particle movement.
        _purple.SetShaderParameter("lut", new GradientTexture1D { Width = 256, Gradient = new Gradient { Offsets = [0, .55f, 1], Colors = [new("281046"), new("37185f"), new("492084")] } });
        _smokeProcess = (ParticleProcessMaterial)smoke.ProcessMaterial.Duplicate();
        _smokeProcess.ColorInitialRamp = null; // Remove the original lilac tint; the LUT owns our palette.
        var glow = template.GetNode<GpuParticles2D>("vfx_common_glow");
        _glowProcess = (ParticleProcessMaterial)glow.ProcessMaterial.Duplicate();
        _glowProcess.Color = new("37185f");
        template.Free();
        // Native shader reads the red channel into a LUT: the opaque bright
        // core remains white; the original soft flame becomes golden yellow.
        var gradient = new Gradient {
            Offsets = [0, .35f, .72f, 1],
            Colors = [new("ffc600"), new("ffe33b"), new("fff4b8"), Colors.White]
        };
        _gold.SetShaderParameter("lut", new GradientTexture1D { Gradient = gradient, Width = 256 });
        // Skip the opening solid diamond frames, using the native cross
        // frames immediately. Keep the original curve after that threshold.
        var curve = _gold.GetShaderParameter("flipbook_curve").As<CurveTexture>();
        var values = new byte[256 * sizeof(float)];
        for (int i = 0; i < 256; i++)
            BitConverter.GetBytes(MathF.Max(2.01f / 3.96f, curve.Curve.Sample(i / 255f))).CopyTo(values, i * sizeof(float));
        using var image = Image.CreateFromData(256, 1, false, Image.Format.Rf, values);
        _gold.SetShaderParameter("flipbook_curve", ImageTexture.CreateFromImage(image));
    }

    // Keep the native flash colors consistent across activations.
    internal static bool IsUnderlay(GpuParticles2D particle) => particle.Name == "vfx_starry_impact_smoke_flipbook" || particle.Name == "vfx_common_glow";
    internal static void ApplyPalette(GpuParticles2D particle) {
        Preload();
        if (particle.Name == "vfx_starry_impact_core")
            particle.Material = _gold;
        else if (particle.Name == "vfx_starry_impact_smoke_flipbook") {
            particle.Material = _purple;
            particle.ProcessMaterial = _smokeProcess;
        } else if (particle.Name == "vfx_common_glow")
            particle.ProcessMaterial = _glowProcess;
    }

    internal DecisionsNativeFlash(Node2D parent) => _parent = parent;
    internal void Update(float age, float breathing) {
        bool active = age >= 0 && age < TailDuration;
        if (!active) {
            foreach (var effect in _effects)
                effect.Hide();
            foreach (var effect in _underlays)
                effect.Hide();
            _previousAge = -1;
            return;
        }

        bool trigger = _previousAge < 0 || age < _previousAge;
        if (trigger)
            _slot = (_slot + 1) % 3;
        if (_slot >= _effects.Count) {
            Preload();
            var template = _scene!.Instantiate<Node2D>();
            var effect = new Node2D {
                Name = _slot == 0 ? "Activation" : "Activation" + (_slot + 1)
            };
            var underlay = new Node2D {
                Name = _slot == 0 ? "ActivationUnderlay" : "ActivationUnderlay" + (_slot + 1)
            };
            // Transfer the seven visible native layers without the root's
            // auto-free script. No screen-wide BackBufferCopy/distortion in
            // an actor-masked planet group. Purple smoke/glow go below the
            // complete planet; white ring, stars and gold core stay above.
            var particles = template.GetChildren().OfType<GpuParticles2D>().OrderBy(p => p.ZIndex).ToArray();
            foreach (var p in particles) {
                template.RemoveChild(p);
                (IsUnderlay(p) ? underlay : effect).AddChildSafely(p);
                ApplyPalette(p);
                p.LocalCoords = true;
                p.ZIndex = 0;
                p.VisibilityRect = new(-320, -320, 640, 640);
                p.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
            }

            template.Free();
            _parent.AddChildSafely(underlay);
            _parent.MoveChild(underlay, 0);
            _underlays.Add(underlay);
            _parent.AddChildSafely(effect);
            _effects.Add(effect);
            _particles.Add(particles);
        }

        foreach (var effect in _effects)
            effect.Scale = Vector2.One * ScalePerRadius / breathing;
        foreach (var effect in _underlays)
            effect.Scale = Vector2.One * ScalePerRadius / breathing;
        if (trigger) {
            // Three bounded bursts let the previous purple/star tail finish
            // naturally instead of resetting it when the next card activates.
            _effects[_slot].Show();
            _parent.MoveChild(_effects[_slot], -1);
            _underlays[_slot].Show();
            _parent.MoveChild(_underlays[_slot], _underlays.Count - 1);
            foreach (var p in _particles[_slot])
                p.Restart();
        }

        _previousAge = age;
    }
}
