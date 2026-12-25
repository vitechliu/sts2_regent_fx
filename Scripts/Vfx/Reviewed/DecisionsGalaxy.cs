using MegaCrit.Sts2.Core.Helpers;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Runs;
using RegentFX.Scripts.Patches;
using RegentFX.ThirdParty.Audio;

namespace RegentFX.Scripts.Vfx.Reviewed;

// One original, bounded 320px planar material per active owner, not an atlas
// per hand size or a fullscreen capture. All nested Decisions share this host.
public partial class DecisionsGalaxy : Node2D {
    internal static Task PreloadAsync() {
        // These resources are all Godot objects. Load them on the main thread.
        Preload();
        return Task.CompletedTask;
    }

    private static void Preload() {
        foreach (var s in new[] {
            "decisions-band",
            "decisions-plane",
            "decisions-orb",
            "decisions-surface",
            "decisions-blur",
            "decisions-actor-alpha",
            "decisions-planet-layer"
        }

        )
            VisualAssets.Shader(s);
        foreach (var t in new[] {
            "decisions-birth-flash.png",
            "decisions-gold-glow.png"
        }

        )
            VisualAssets.Texture(t);
        DecisionsNativeFlash.Preload();
        DecisionsMaterial.Preload();
        DecisionsActorMask.Preload();
    }

    private NCreature _actor = null !;
    private Player _owner = null !;
    private HoveredModelTracker? _hover;
    private DecisionsPatch.Session? _session;
    private readonly Node2D[] _sides = [new() {
        Name = "DecisionsRear"
    }, new() {
        Name = "DecisionsFront",
        ZIndex = 2
    }

    ];
    private readonly Sprite2D[] _planes = new Sprite2D[2];
    private readonly ShaderMaterial[] _planeMaterials = new ShaderMaterial[2];
    private SubViewport _viewport = null !;
    private DecisionsMaterial _material = null !;
    private DecisionsActorMask? _actorMask;
    private readonly List<DecisionsPlanet> _planets = [];
    private const string OpenSfxPath = "event:/RegentFx/sfx/cards/decisions_open";
    private const string LoopSfxPath = "event:/RegentFx/sfx/cards/decisions_loop";
    private const string ActivateSfxPath = "event:/RegentFx/sfx/cards/decisions_activate";
    private const string CloseSfxPath = "event:/RegentFx/sfx/cards/decisions_close";
    private float _age, _optionsAt = float.PositiveInfinity, _lastFlash = -100, _exitAt = float.PositiveInfinity, _hideOptionsAt = float.PositiveInfinity;
    private int _selected = -1, _renderFrame = -1;
    private bool _confirmed, _loopStarted, _closePlayed;
    private FmodEventHandle? _loopSfx;
    public float Age => _age;
    public int OptionCount => _session?.Options.Length ?? 0;
    public int SelectedIndex => _selected;
    public int ActivationCount => _session?.Activations ?? 0;
    public bool ShowingOptions => _age >= _optionsAt && _age < _hideOptionsAt;
    public ulong OwnerId => _owner.NetId;

    public int Depth {
        get {
            int n = 0;
            for (var s = _session; s?.Parent != null; s = s.Parent)
                n++;
            return n;
        }
    }

    internal void Initialize(NCreature actor, NCombatRoom room, Player owner) {
        Preload();
        _actor = actor;
        _owner = owner;
        ProcessPriority = 102;
        _viewport = new SubViewport {
            Size = new(320, 320),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once
        };
        this.AddChildSafely(_viewport);
        var canvas = new Node2D();
        _viewport.AddChildSafely(canvas);
        _material = new DecisionsMaterial(canvas);
        for (int i = 0; i < 2; i++) {
            room.BackCombatVfxContainer.AddChildSafely(_sides[i]);
            _planeMaterials[i] = new() {
                Shader = VisualAssets.Shader("decisions-plane")
            };
            _planeMaterials[i].SetShaderParameter("front_layer", i == 1);
            _planes[i] = new() {
                Name = "DecisionsCloud",
                Texture = _viewport.GetTexture(),
                Material = _planeMaterials[i],
                TextureFilter = TextureFilterEnum.Linear
            };
            _sides[i].AddChildSafely(_planes[i]);
        }

        UpdateRearOrder();
        _hover = RunManager.Instance.HoveredModelTracker;
        _hover.HoverChanged += OnHover;
    }

    internal void Begin(DecisionsPatch.Session session) {
        if (session.Parent == null) {
            _session = session;
            FmodLite.Play(OpenSfxPath);
            return;
        }

        // Keep the just-fired planet until its flash finishes, but reveal no
        // replacement planets/gold arcs while the nested card is still drawing.
        _hideOptionsAt = MathF.Max(_age, _lastFlash + DecisionsNativeFlash.Duration);
    }

    internal void ShowOptions(DecisionsPatch.Session session) {
        _session = session;
        _optionsAt = MathF.Max(_age, _lastFlash + DecisionsNativeFlash.Duration);
        _hideOptionsAt = float.PositiveInfinity;
        _confirmed = false;
        _selected = -1;
        while (_planets.Count < session.Options.Length)
            _planets.Add(new DecisionsPlanet(_sides));
        OnHover(_owner.NetId);
    }

    internal void Confirm(DecisionsPatch.Session session) {
        if (_session != session)
            return;
        _confirmed = true;
        _selected = Array.FindIndex(session.Options, c => ReferenceEquals(c, session.Selected));
    }

    internal void Activate(DecisionsPatch.Session session, bool last) {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        FmodLite.Play(ActivateSfxPath);
        if (_session != session) {
            _session = session;
            _optionsAt = _age - 1f;
            while (_planets.Count < session.Options.Length)
                _planets.Add(new DecisionsPlanet(_sides));
        }

        _hideOptionsAt = float.PositiveInfinity;
        _confirmed = true;
        _selected = Array.FindIndex(session.Options, c => ReferenceEquals(c, session.Selected));
        _lastFlash = _age;
        if (last)
            _exitAt = _age + DecisionsNativeFlash.Duration;
    }

    internal void Complete(DecisionsPatch.Session session) {
        // Inner completion only returns control to the parent's remaining
        // AutoPlay calls. No entrance/exit restart in a recursive chain.
        if (session.Parent == null)
            _exitAt = MathF.Min(_exitAt, MathF.Max(_age, _lastFlash + DecisionsNativeFlash.Duration));
    }

    private void OnHover(ulong player) => DecisionsPatch.Safe(() => UpdateHover(player));
    private void UpdateRearOrder() {
        // Draw order: ambient rear, galaxy rear, actor, ambient
        // front, galaxy front. Move only our own sibling, including when the
        // original star controller is recreated during an active selection.
        var stars = Entry.StarRingController;
        var rear = _sides[0];
        if (GodotObject.IsInstanceValid(stars) && !stars.IsQueuedForDeletion() && stars.GetParent() == rear.GetParent() && rear.GetIndex() < stars.GetIndex())
            rear.GetParent().MoveChild(rear, stars.GetIndex());
    }

    private void UpdateHover(ulong player) {
        if (player != _owner.NetId || _confirmed || _session?.Selecting != true || _hover == null)
            return;
        var card = _hover.GetHoveredModel(player) as CardModel;
        // Never resolve a canonical/model ID to the first same-name card:
        // peer hover includes combat-instance identity; missing identity = none.
        _selected = Array.FindIndex(_session.Options, c => ReferenceEquals(c, card));
    }

    public override void _Process(double delta) {
        if (IsQueuedForDeletion())
            return;
        try {
            ProcessVisual(delta);
        } catch (Exception e) {
            Entry.Logger.Warn("Decisions visual: " + e);
            QueueFree();
        }
    }

    private void ProcessVisual(double delta) {
        _age += (float)delta;
        if (!GodotObject.IsInstanceValid(_actor) || !_actor.IsInsideTree() || _owner.Creature.IsDead || !Setting.CanShowEffects(_owner) || CombatManager.Instance.IsOverOrEnding || !Vfx.Cards.CardFX.IsTypeEnabled<Vfx.Cards.DecisionsDecisions>() || _age >= _exitAt + 1.05f) {
            QueueFree();
            return;
        }

        if (!_loopStarted && !_closePlayed && ShowingOptions && OptionCount > 0 && _age - _optionsAt >= .12f) {
            _loopStarted = true;
            if (!Setting.DisableModSounds)
                _loopSfx = FmodLite.CreateEvent(LoopSfxPath);
        }

        if (!_closePlayed && _age >= _exitAt) {
            _closePlayed = true;
            StopLoopSfx(allowFadeOut: true);
            FmodLite.Play(CloseSfxPath);
        }

        UpdateRearOrder();
        float scale = MathF.Abs(_actor.Visuals.Scale.X), growth = .23f + .77f * (1 - MathF.Pow(1 - Mathf.Clamp(_age / .7f, 0, 1), 3));
        float opacity = VisualAssets.Smooth(_age / .16f) * (1 - VisualAssets.Smooth((_age - _exitAt) / .53f));
        var transform = _actor.GetGlobalTransform();
        transform.Origin += transform.BasisXform(new(0, -192 * scale));
        for (int i = 0; i < 2; i++) {
            _sides[i].GlobalTransform = transform;
            _planes[i].Scale = new Vector2(620f / 320, 620f / 320 * .4f) * scale * growth;
            _planeMaterials[i].SetShaderParameter("opacity", 1f);
        }

        if (ShowingOptions && OptionCount > 0) {
            // FormVfx and the rear neutron layer are siblings of the body.
            _actorMask ??= new DecisionsActorMask(this, _actor.Body);
            _actorMask.Update(transform, scale, _age);
            foreach (var planet in _planets)
                planet.SetActorMask(_actorMask);
        }

        int frame = (int)(_age * 30);
        if (frame == _renderFrame)
            return;
        _renderFrame = frame;
        float optionsAge = _age - _optionsAt;
        float t = frame / 30f, options = ShowingOptions ? VisualAssets.Smooth(optionsAge / .16f) : 0;
        float optionGrowth = .23f + .77f * (1 - MathF.Pow(1 - Mathf.Clamp(optionsAge / .7f, 0, 1), 3));
        _material.Update(t, OptionCount, options, _age >= _exitAt ? _age - _exitAt : -1, opacity, _age - _optionsAt);
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        float flashAge = _age - _lastFlash, pulse = VisualAssets.Smooth(flashAge / .025f) * (1 - VisualAssets.Smooth((flashAge - .05f) / .20f));
        for (int i = 0; i < _planets.Count; i++) {
            if (i >= OptionCount || options <= 0 || opacity <= 0) {
                _planets[i].Hide();
                continue;
            }

            float a = .45f - t * MathF.Tau / 12 + i * MathF.Tau / OptionCount, vertical = MathF.Sin(a);
            // Start the entrance after the hand has been drawn.
            float appearance = VisualAssets.Smooth((optionsAge - .12f - i * .022f) / .4f);
            float r = 24 / MathF.Sqrt(1 + Math.Max(0, OptionCount - 1) * .4f) * (1 + .15f * vertical) * scale * growth * optionGrowth * (.6f + .4f * appearance);
            var pos = new Vector2(MathF.Cos(a), vertical * .4f) * (67f / 320 * 620) * scale * growth * optionGrowth;
            float weak = i == _selected ? (1 - MathF.Cos(t * MathF.Tau / 1.55f)) / 2 : 0;
            _planets[i].Update(i, t, pos, r, vertical > 0, opacity * appearance, weak, i == _selected ? pulse : 0, i == _selected ? flashAge : -1, i == _selected);
        }
    }

    private void StopLoopSfx(bool allowFadeOut) {
        if (_loopSfx == null)
            return;
        _loopSfx.Stop(allowFadeOut);
        _loopSfx.Release();
        _loopSfx = null;
    }

    public override void _ExitTree() {
        StopLoopSfx(allowFadeOut: true);
        if (_hover != null) {
            _hover.HoverChanged -= OnHover;
            _hover = null;
        }

        foreach (var planet in _planets)
            planet.Dispose();
        _planets.Clear();
        _actorMask?.Dispose();
        _material?.Dispose();
        foreach (var p in _planes)
            if (GodotObject.IsInstanceValid(p))
                p.Material = null;
        foreach (var m in _planeMaterials)
            m?.Dispose();
        foreach (var side in _sides)
            if (GodotObject.IsInstanceValid(side))
                side.QueueFree();
        _session = null;
    }
}
