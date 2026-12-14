using MegaCrit.Sts2.Core.Helpers;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Rotate a pair of preprojected 2D axes and switch arcs at their authored seams.
// Shared shaders replace duplicate sphere/halo atlases; buffers are reused.
internal sealed class DecisionsPlanet : IDisposable {
    private readonly CanvasGroup _root = new() {
        Name = "DecisionsPlanet",
        FitMargin = 1,
        ClearMargin = 1
    };
    private readonly Node2D[] _parents;
    private readonly VisualMesh _rear, _front, _halo, _body;
    private readonly DecisionsNativeFlash _flash;
    private readonly ShaderMaterial _haloMat, _bodyMat;
    private readonly ShaderMaterial _layer = new() {
        Shader = VisualAssets.Shader("decisions-planet-layer")
    };
    private static readonly float[] Rates = [.1f, -.08f, .09f], Spin = [.26f, .21f, -.23f], Start = [3.23f, .05f, 1.14f], End = [6.13f, .99f, 3.05f], Widths = [.035f, .065f, .048f], Alphas = [.67f, .96f, .9f];
    private static readonly Color[] ColorsByPart = [new("dac30b"), new("fff02a"), new("e1ba0b")];
    internal DecisionsPlanet(Node2D[] parents) {
        _parents = parents;
        parents[1].AddChildSafely(_root);
        _root.Material = _layer;
        ShaderMaterial Material(int part) {
            var m = new ShaderMaterial {
                Shader = VisualAssets.Shader("decisions-orb")
            };
            m.SetShaderParameter("part", part);
            return m;
        }

        _haloMat = Material(0);
        _bodyMat = Material(1);
        _halo = new(_root, "Halo", 6, material: _haloMat);
        _rear = new(_root, "RearRings", 6000);
        _body = new(_root, "Sphere", 6, material: _bodyMat);
        _front = new(_root, "FrontRings", 6000);
        _flash = new DecisionsNativeFlash(_root);
        Square(_body, 1);
    }

    internal void Hide() {
        _root.Hide();
        _flash.Update(-1, 1);
    }

    internal void SetActorMask(DecisionsActorMask mask) {
        var m = mask.WorldToUv;
        _layer.SetShaderParameter("actor_mask", mask.Texture);
        _layer.SetShaderParameter("mask_x", new Vector3(m.X.X, m.Y.X, m.Origin.X));
        _layer.SetShaderParameter("mask_y", new Vector3(m.X.Y, m.Y.Y, m.Origin.Y));
    }

    private static void Square(VisualMesh mesh, float radius) {
        mesh.Clear();
        mesh.Quad(new(-radius, -radius), new(radius, -radius), new(-radius, radius), new(radius, radius), Colors.White, Colors.White);
        mesh.Commit();
    }

    internal void Update(int index, float time, Vector2 position, float radius, bool front, float opacity, float weak, float pulse, float flashAge, bool selected) {
        // Every planet is above BOTH cloud halves/gold arcs. Only actor alpha
        // masks the rear pixels.
        _layer.SetShaderParameter("rear", !front);
        // Sort only our siblings; no extra global Z range above game UI/VFX.
        var parent = _parents[1];
        _root.Position = position;
        int order = 1;
        foreach (var child in parent.GetChildren())
            if (child != _root && child is CanvasGroup other && other.Position.Y <= position.Y)
                order++;
        if (_root.GetIndex() != order)
            parent.MoveChild(_root, order);
        _root.Show();
        _root.Position = position;
        _root.Scale = Vector2.One * radius * (1 + .018f * MathF.Sin((time + index * 2.1f) * 1.32f));
        _root.SelfModulate = new(1, 1, 1, opacity);
        _haloMat.SetShaderParameter("weak", weak);
        _haloMat.SetShaderParameter("pulse", pulse);
        _bodyMat.SetShaderParameter("weak", weak);
        _bodyMat.SetShaderParameter("pulse", pulse);
        _haloMat.SetShaderParameter("selected", selected);
        _bodyMat.SetShaderParameter("selected", selected);
        _haloMat.SetShaderParameter("extent", 2.15f + .28f * weak + .16f * pulse);
        Square(_halo, 2.15f + .28f * weak + .16f * pulse);
        _flash.Update(flashAge, 1 + .018f * MathF.Sin((time + index * 2.1f) * 1.32f));
        _rear.Clear();
        _front.Clear();
        float orientation = .37f + index * 2.3999632297f, clock = (time + index * 2.1f) * (.12f + (index * 7 % 9) * .018f) / .18f * (index % 2 == 1 ? -1 : 1);
        int style = index % 3;
        float mirror = style == 1 ? -1 : 1;
        Vector2 Orient(Vector2 p) {
            var v = p.Rotated(orientation);
            return new(mirror * v.X, v.Y);
        }

        for (int level = 0; level < 3; level++) {
            var pose = FlatMotion.Sample(FlatMotion.Data.Rings[style * 3 + level], clock * Rates[level] / MathF.Tau, 5);
            float spin = clock * Spin[level], c = MathF.Cos(spin), s = MathF.Sin(spin);
            Vector2 u = Orient(pose.U * c + pose.V * s), v = Orient(pose.V * c - pose.U * s);
            float seam = Mathf.PosMod(pose.Seam - spin, MathF.Tau);
            float r = level == 1 ? 1.43f : 1.22f;
            for (int part = 0; part < 3; part++) {
                int steps = (int)MathF.Ceiling((End[part] - Start[part]) * 14);
                (Vector2 Center, Vector2 Edge, Vector2 Feather) Section(float angle) {
                    float t = (angle - Start[part]) / (End[part] - Start[part]);
                    float w = Widths[part] * (level == 1 ? 1 : .76f) * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * t)), .38f);
                    var d = u * MathF.Cos(angle) + v * MathF.Sin(angle);
                    return (d * r, d * w, d * (w + .028f));
                }

                var prev = Section(Start[part]);
                int half = (int)MathF.Floor((Start[part] - seam) / MathF.PI);
                float nextSeam = seam + (half + 1) * MathF.PI;
                var color = ColorsByPart[part];
                color.A = Alphas[part] * (level == 0 ? .86f : level == 1 ? 1 : .95f);
                for (int j = 0; j < steps; j++) {
                    float a = Mathf.Lerp(Start[part], End[part], j / (float)steps), b = Mathf.Lerp(Start[part], End[part], (j + 1f) / steps);
                    void Segment(float end) {
                        var cur = Section(end);
                        var mesh = (half & 1) == 0 ? _front : _rear;
                        mesh.Quad(prev.Center - prev.Edge, prev.Center + prev.Edge, cur.Center - cur.Edge, cur.Center + cur.Edge, color, color);
                        var clear = color;
                        clear.A = 0;
                        for (int side = -1; side <= 1; side += 2) {
                            var a0 = prev.Center + prev.Edge * side;
                            var a1 = prev.Center + prev.Feather * side;
                            var b0 = cur.Center + cur.Edge * side;
                            var b1 = cur.Center + cur.Feather * side;
                            mesh.Vertex(a0, color);
                            mesh.Vertex(a1, clear);
                            mesh.Vertex(b0, color);
                            mesh.Vertex(b0, color);
                            mesh.Vertex(a1, clear);
                            mesh.Vertex(b1, clear);
                        }

                        prev = cur;
                    }

                    if (nextSeam <= b) {
                        if (nextSeam > a)
                            Segment(nextSeam);
                        half++;
                        nextSeam += MathF.PI;
                    }

                    if (b > a)
                        Segment(b);
                }
            }
        }

        _rear.Commit();
        _front.Commit();
    }

    public void Dispose() {
        foreach (var mesh in new[] {
            _halo,
            _rear,
            _body,
            _front
        }

        )
            mesh.Dispose();
        if (GodotObject.IsInstanceValid(_root)) {
            _root.Material = null;
            _root.QueueFree();
        }

        _layer.Dispose();
    }
}
