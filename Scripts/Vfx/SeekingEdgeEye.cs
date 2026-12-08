using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Vfx.Powers;
using RegentFX.ThirdParty.Audio;

namespace RegentFX.Scripts.Vfx;

/// <summary>Original-card eye attached to the native hilt; gameplay and sword motion stay native.</summary>
public partial class SeekingEdgeEye : Node2D {
    public const string ScenePath = "res://RegentFX/scenes/vfx/seeking_edge_eye.tscn";
    private const string RevealSfxPath = "event:/RegentFx/sfx/powers/seeking_edge";
    internal sealed class RevealSound {
        private bool _played;

        internal void PlayOnce() {
            if (!_played) _played = FmodLite.Play(RevealSfxPath);
        }
    }
    private static readonly string ToggleKey=PowerFX.GetToggleKey(typeof(SeekingEdge));
    private static readonly StringName CurvedKey="curved_rays",OpenKey="open_amount",AttackKey="attacking",GazeKey="gaze_offset",HasLightKey="has_shared_light";
    private NSovereignBladeVfx _blade = null!;
    private TextureRect _hilt = null!;
    private CanvasItem _largeHilt = null!;
    private Node2D _forgeGlow = null!;
    private Sprite2D _surface = null!;
    private ShaderMaterial _material = null!;
    private SeekingEdgeLight? _light;
    private readonly RandomNumberGenerator _random = new();
    private Creature? _target;
    private Vector2 _attackPoint;
    private Vector2 _gaze;
    private float _nextGaze = 0.56f;
    private float _nextBlink = 0.72f;
    private float _blinkTime = -1;
    private float _blinkDuration;
    private float _relaxTime = 1;
    private RevealSound? _pendingReveal;
    private bool _revealStarted;
    private float _revealAge;
    public const float RevealDuration = 0.12f;

    public bool IsAttacking { get; private set; }
    public float Openness { get; private set; } = 0.55f;
    public Vector2 Gaze => _gaze;
    public Creature? Target => _target;
    public bool HasSharedLight => _light != null;
    public bool HasCurvedRays { get; private set; }
    public float AppearanceAlpha { get; private set; }

    public void Bind(NSovereignBladeVfx blade) => _blade = blade;

    public override void _Ready() {
        _hilt = GetParent().GetNode<TextureRect>("Hilt");
        _largeHilt = GetParent().GetNode<CanvasItem>("Hilt2");
        _forgeGlow = GetParent().GetNode<Node2D>("BladeGlow");
        _surface = GetNode<Sprite2D>("Surface");
        _material = (ShaderMaterial)_surface.Material.Duplicate();
        _surface.Material = _material;
        _random.Seed = GetInstanceId(); // cosmetic RNG, never the combat RNG
        ProcessPriority = 100;
        Visible = false;
    }

    public void BeginForge() => BeginForge(null);

    internal void BeginForge(RevealSound? forgeSound) {
        SyncSwordForm();
        // Power application precedes native forging. Wait for this sword's
        // actual orange glow, for both an existing sword and a newly made one.
        // Further forging must not hide or restart an already revealed eye.
        if (!_revealStarted && _blade.Card.Owner.Creature.HasPower<SeekingEdgePower>())
            _pendingReveal ??= forgeSound ?? new RevealSound();
    }

    public void BeginAttack(Vector2 point) {
        IsAttacking = true;
        _attackPoint = point;
        _blinkTime = -1;
        _nextBlink = _random.RandfRange(1.8f, 3.5f);
        _relaxTime = 0;
        // Native Attack can run after this node's _Process, before rendering.
        // Update the visible state now, so the first attack frame cannot blink.
        Openness = 1;
        if (_material != null) {
            if (Mathf.Abs(GlobalTransform.Determinant()) > 0.000001f)
                _gaze = ToLocal(point).Normalized() * new Vector2(48, 20);
            ApplyState();
        }
    }

    public void EndAttack() {
        IsAttacking = false;
        _relaxTime = 0;
    }

    public override void _Process(double delta) {
        SyncSwordForm();
        var owner = _blade.Card.Owner.Creature;
        bool hasPower = owner.HasPower<SeekingEdgePower>();
        if (!hasPower) {
            _pendingReveal = null;
            _revealStarted = false;
            _revealAge = 0;
            AppearanceAlpha = 0;
        } else if (_pendingReveal is { } sound && _forgeGlow.Visible && _forgeGlow.Modulate.A > 0) {
            _pendingReveal = null;
            _revealStarted = true;
            _revealAge = 0;
            if (NCombatRoom.Instance != null && !owner.IsDead
                && Setting.CanShowEffects(_blade.Card.Owner) && Setting.ToggleEnabled(ToggleKey)) {
                sound.PlayOnce();
            }
        } else if (_revealStarted) {
            _revealAge += (float)delta;
        }
        AppearanceAlpha = _revealStarted ? Smooth(_revealAge / RevealDuration) : 0;
        _surface.Modulate = new Color(1, 1, 1, AppearanceAlpha);
        bool active = NCombatRoom.Instance != null && !owner.IsDead && Setting.CanShowEffects(_blade.Card.Owner)
            && hasPower && AppearanceAlpha > 0 && Setting.ToggleEnabled(ToggleKey);
        Visible = active;
        if (!active) {
            ReleaseLight();
            _target = null;
            _blinkTime = -1;
            return;
        }

        // Use the original hilt transform, including pivot, scale and bone motion.
        // Parent to the common container so switching to Hilt2 cannot hide the eye.
        Transform = _hilt.GetTransform() * new Transform2D(Mathf.Pi, Vector2.One * 0.72f, 0, new Vector2(225, -28));
        _light ??= SeekingEdgeLight.Create(this, _blade, _material);
        _light?.UpdateCamera();

        float dt = (float)delta;
        var enemies = owner.CombatState?.HittableEnemies;
        if (!IsAttacking) {
            _nextGaze -= dt;
            if (enemies == null || enemies.Count == 0) _target = null;
            else if (_target == null || _target.IsDead || !enemies.Contains(_target) || _nextGaze <= 0) {
                var candidates = enemies.Where(c => !c.IsDead && c != _target).ToArray();
                if (candidates.Length > 0) _target = candidates[_random.RandiRange(0, candidates.Length - 1)];
                _nextGaze = _random.RandfRange(0.75f, 1.65f);
            }
        }

        Vector2? worldTarget = IsAttacking ? _attackPoint : _target == null ? null
            : NCombatRoom.Instance?.GetCreatureNode(_target)?.VfxSpawnPosition;
        Vector2 desired = Vector2.Zero;
        if (worldTarget.HasValue && Mathf.Abs(GlobalTransform.Determinant()) > 0.000001f) {
            var direction = ToLocal(worldTarget.Value).Normalized();
            desired = direction * new Vector2(48, 20);
        }
        _gaze = IsAttacking ? desired : _gaze.Lerp(desired, 1 - Mathf.Exp(-dt / 0.032f));

        float blink = 0;
        if (!IsAttacking) {
            _relaxTime += dt;
            _nextBlink -= dt;
            if (_nextBlink <= 0 && _blinkTime < 0) {
                _blinkTime = 0;
                _blinkDuration = _random.RandfRange(0.22f, 0.29f);
                _nextBlink = _random.RandfRange(1.8f, 3.5f);
            }
            if (_blinkTime >= 0) {
                _blinkTime += dt;
                float t = _blinkTime / _blinkDuration;
                blink = t < 0.38f ? Smooth(t / 0.38f) : t < 0.49f ? 1 : 1 - Smooth((t - 0.49f) / 0.51f);
                if (t >= 1) _blinkTime = -1;
            }
        }
        Openness = IsAttacking ? 1 : (0.55f + 0.45f * (1 - Smooth(_relaxTime / 0.16f))) * (1 - blink);
        ApplyState();
    }

    private void SyncSwordForm() {
        // Native Forge switches Hilt2 at 60 damage, before tweening its scale.
        // Follow that actual visibility; repeated forging must not restart gaze,
        // blinking or the appearance fade. The extra seam shell is Hilt2-only.
        if (_largeHilt == null || _material == null) return;
        bool curved = _largeHilt.Visible;
        if (HasCurvedRays == curved) return;
        HasCurvedRays = curved;
        _material.SetShaderParameter(CurvedKey, HasCurvedRays);
    }

    private void ApplyState() {
        _material.SetShaderParameter(OpenKey, Openness);
        _material.SetShaderParameter(AttackKey, IsAttacking);
        _material.SetShaderParameter(GazeKey, _gaze * new Vector2(1f / 256, (202f / 162) / 256));
    }

    private static float Smooth(float x) {
        x = Mathf.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private void ReleaseLight() {
        _light?.Dispose();
        _light = null;
        if (_material != null) _material.SetShaderParameter(HasLightKey, false);
    }

    public override void _ExitTree() {
        ReleaseLight();
        if (GodotObject.IsInstanceValid(_surface)) _surface.Material = null;
        _material?.Dispose();
        _random.Dispose();
    }
}
