using MegaCrit.Sts2.Core.Helpers;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// All planar layers share a 320px material. Visual noise is independent of gameplay RNG.
internal sealed class DecisionsMaterial : IDisposable {
    private readonly VisualMesh _cloud, _inner, _folds, _gold, _stars, _transition;
    private readonly ShaderMaterial _cloudShader;
    private readonly CanvasGroup _stable = new() {
        Name = "StableGalaxy"
    };
    private readonly VisualMesh _transitionStars;
    private readonly VisualMesh _goldGlow, _flow, _innerBase, _starHalos, _goldShadow;
    private readonly SubViewport _outerView, _maskView, _colorView, _goldView;
    private readonly ShaderMaterial _outerSurface, _innerSurface, _goldSurface;
    private readonly CanvasGroup _foldGroup, _flowGroup, _goldShadowGroup;
    private static ImageTexture? _noiseTable;
    internal static void Preload() => NoiseTable();
    private static ImageTexture NoiseTable() {
        if (_noiseTable != null)
            return _noiseTable;
        var values = new float[128 * 128];
        for (int i = 0; i < values.Length; i++)
            values[i] = Seed(i + 131);
        var bytes = new byte[values.Length * 4];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        using var image = Image.CreateFromData(128, 128, false, Image.Format.Rf, bytes);
        return _noiseTable = ImageTexture.CreateFromImage(image);
    }

    private readonly Node2D _goldRoot = new() {
        Name = "PostDrawGold"
    };
    private readonly Vector2[] _points = new Vector2[225], _normals = new Vector2[225];
    private readonly float[] _width = new float[225], _other = new float[225];
    private readonly Vector2[] _temp = new Vector2[73], _tempNormals = new Vector2[73];
    private readonly float[] _tempWidth = new float[73];
    private static readonly int[] HighlightCounts = [0, 1, 2, 3, 2, 5, 3, 7, 2, 3, 5];
    private static float S(float x) => VisualAssets.Smooth(x);
    private static float Seed(float n) {
        double v = Math.Sin(n * 127.1 + 41.7) * 43758.5453;
        return (float)(v - Math.Floor(v));
    }

    private static float StarSeed(float n) {
        double v = Math.Sin(n * 127.1 + 311.7) * 43758.5453;
        return (float)(v - Math.Floor(v));
    }

    private static readonly Dictionary<string, Color> Palette = new(StringComparer.Ordinal);
    private static Color C(string hex, float alpha = 1) {
        if (!Palette.TryGetValue(hex, out var c))
            Palette[hex] = c = new Color(hex);
        c.A = alpha;
        return c;
    }

    internal DecisionsMaterial(Node parent) {
        parent.AddChildSafely(_stable);
        ShaderMaterial Shader(int style) {
            var m = new ShaderMaterial {
                Shader = VisualAssets.Shader("decisions-band")
            };
            m.SetShaderParameter("style", style);
            return m;
        }

        SubViewport Surface(string name) {
            var v = new SubViewport {
                Name = name,
                Size = new(320, 320),
                TransparentBg = true,
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once
            };
            parent.AddChildSafely(v);
            return v;
        }

        ShaderMaterial SurfaceMaterial(int layer) {
            var m = new ShaderMaterial {
                Shader = VisualAssets.Shader("decisions-surface")
            };
            m.SetShaderParameter("layer", layer);
            return m;
        }

        CanvasGroup Blur(Node p, string name, float sigma) {
            var m = new ShaderMaterial {
                Shader = VisualAssets.Shader("decisions-blur")
            };
            m.SetShaderParameter("sigma", sigma);
            var g = new CanvasGroup {
                Name = name,
                Material = m,
                FitMargin = 12,
                ClearMargin = 12
            };
            p.AddChildSafely(g);
            return g;
        }

        _outerView = Surface("OuterCloudSurface");
        _maskView = Surface("InnerMaskSurface");
        _colorView = Surface("InnerColorSurface");
        _cloudShader = Shader(0);
        _cloud = new(_outerView, "OuterCloud", 43000, material: _cloudShader);
        _outerSurface = SurfaceMaterial(0);
        _outerSurface.SetShaderParameter("noise_table", NoiseTable());
        _stable.AddChildSafely(new Sprite2D { Name = "OuterCloudComposite", Texture = _outerView.GetTexture(), Position = new(160, 160), Material = _outerSurface });
        _inner = new(_maskView, "InnerSpiral", 2400, material: Shader(1));
        _innerBase = new(_colorView, "InnerBase", 6, material: Shader(5));
        _innerBase.Quad(new(0, 0), new(320, 0), new(0, 320), new(320, 320), Colors.White, Colors.White);
        _innerBase.Commit();
        _foldGroup = Blur(_colorView, "FoldBlur", 2.4f);
        _folds = new(_foldGroup, "PurpleFolds", 1400, material: Shader(3));
        _flowGroup = Blur(_colorView, "FlowBlur", 3.5f);
        _flow = new(_flowGroup, "InnerFlow", 1400, material: Shader(3));
        _innerSurface = SurfaceMaterial(1);
        _innerSurface.SetShaderParameter("inner_mask", _maskView.GetTexture());
        _stable.AddChildSafely(new Sprite2D { Name = "InnerComposite", Texture = _colorView.GetTexture(), Position = new(160, 160), Material = _innerSurface });
        var starHaloMaterial = new ShaderMaterial {
            Shader = VisualAssets.Shader("decisions-orb")
        };
        starHaloMaterial.SetShaderParameter("part", 2);
        _starHalos = new(_stable, "CardStarHalos", 36, material: starHaloMaterial);
        _stars = new(_stable, "CardStars", 8000);
        _stable.AddChildSafely(_goldRoot);
        _goldView = Surface("GoldSurface");
        _goldShadowGroup = Blur(_goldView, "GoldVeilShadow", 3f);
        _goldShadow = new(_goldShadowGroup, "GoldShadowMesh", 2800, material: Shader(3));
        _gold = new(_goldView, "GoldArcs", 30000, material: Shader(3));
        var goldGlowMaterial = new ShaderMaterial {
            Shader = VisualAssets.Shader("decisions-orb")
        };
        goldGlowMaterial.SetShaderParameter("part", 3);
        _goldGlow = new(_goldView, "GoldHeadGlow", 84, VisualAssets.Texture("decisions-gold-glow.png"), goldGlowMaterial);
        _goldSurface = SurfaceMaterial(2);
        _goldRoot.AddChildSafely(new Sprite2D { Name = "GoldComposite", Texture = _goldView.GetTexture(), Position = new(160, 160), Material = _goldSurface });
        _transition = new(parent, "OutwardLight", 11000, material: Shader(2));
        _transitionStars = new(parent, "OrbitHeadFlashes", 42, VisualAssets.Texture("decisions-birth-flash.png"));
    }

    private static Vector2 Project(Vector2 p) => p + new Vector2(160, 160);
    private static void Strip(VisualMesh mesh, Vector2 a, Vector2 b, Vector2 na, Vector2 nb, float wa, float wb, Color ca, Color cb, float low = -1, float high = 1) {
        var al = Project(a + na * wa * low);
        var ar = Project(a + na * wa * high);
        var bl = Project(b + nb * wb * low);
        var br = Project(b + nb * wb * high);
        mesh.Vertex(al, ca, new(0, 0));
        mesh.Vertex(ar, ca, new(1, 0));
        mesh.Vertex(bl, cb, new(0, 1));
        mesh.Vertex(bl, cb, new(0, 1));
        mesh.Vertex(ar, ca, new(1, 0));
        mesh.Vertex(br, cb, new(1, 1));
    }

    private static void Normals(Vector2[] p, Vector2[] n, int count) {
        for (int j = 0; j <= count; j++) {
            var tangent = (p[Math.Min(count, j + 1)] - p[Math.Max(0, j - 1)]).Normalized();
            n[j] = new(-tangent.Y, tangent.X);
        }
    }

    private static Color CloudColor(float y, int palette, float alpha) {
        float u = Mathf.Clamp((y + 148) / 296, 0, 1);
        Color c;
        if (palette == 1)
            c = u < .56f ? C("25113e").Lerp(C("33165c"), u / .56f) : C("33165c").Lerp(C("292052"), (u - .56f) / .44f);
        else if (palette == 2)
            c = u < .5f ? C("7754e6").Lerp(C("386dd9"), u * 2) : C("386dd9").Lerp(C("49b6e3"), (u - .5f) * 2);
        else
            c = u < .22f ? C("492084").Lerp(C("5034b7"), u / .22f) : u < .38f ? C("5034b7").Lerp(C("394cd1"), (u - .22f) / .16f) : u < .7f ? C("394cd1").Lerp(C("187bc1"), (u - .38f) / .32f) : C("187bc1").Lerp(C("208ec2"), (u - .7f) / .3f);
        c.A = alpha;
        return c;
    }

    private void Clouds(float time) {
        _cloud.Clear();
        _outerSurface.SetShaderParameter("effect_time", time);
        for (int type = 0; type < 6; type++) {
            int count = type == 2 ? 7 : type == 4 ? 6 : type == 5 ? 18 : 4;
            for (int k = 0; k < count; k++) {
                float v = Seed(k + type * 19 + 7), phase = k * MathF.Tau / count + (Seed(k + type * 13) - .5f) * .65f, drift = -time * .2f + phase, fade = 1;
                for (int j = 0; j <= 72; j++) {
                    float u = j / 72f, wave = MathF.Sin(u * 13 + phase * 2 - time * .36f), wave2 = MathF.Sin(u * 29 - phase * 3 + time * .22f), r, a, w;
                    if (type <= 2) {
                        r = 18 + v * 13 + (112 + v * 8) * u + 1.8f * wave * MathF.Sin(MathF.PI * u);
                        a = drift + u * (3.6f + v * .55f) + .022f * wave2;
                        w = (type == 0 ? 9 : type == 1 ? 7.8f : 2.6f) * (.55f + .65f * u) * (1 + .22f * wave + .09f * wave2);
                        if (type == 2) {
                            r += 5 * MathF.Sin(phase);
                            a += .25f;
                        }
                    } else if (type == 3) {
                        r = 35 + v * 18 + (88 - v * 10) * u + 2 * wave * MathF.Sin(MathF.PI * u);
                        a = drift + u * (2.4f + v * .5f) + .2f * u * u;
                        w = (4 + 2 * v) * (1 + .22f * wave);
                    } else if (type == 4) {
                        r = 70 + v * 10 + u * (63 - v * 3) + 1.2f * wave * MathF.Sin(MathF.PI * u);
                        a = drift + u * (1.55f + v * .6f);
                        w = (.55f + .6f * v) * (1 + .16f * wave);
                    } else {
                        float travel = (time * .075f + v) % 1;
                        r = 28 + travel * 108 + u * (5 + 7 * v);
                        a = drift + travel * 3.8f + u * (.08f + .13f * v);
                        w = .35f + .6f * Seed(phase + 3);
                        fade = S(travel / .15f) * (1 - S((travel - .78f) / .22f));
                    }

                    _temp[j] = Vector2.FromAngle(a) * r;
                    _tempWidth[j] = w * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * u)), type <= 1 ? .8f : 1.15f);
                }

                Normals(_temp, _tempNormals, 72);
                float breath = (.9f + .1f * MathF.Sin(time * .5f + phase * 1.7f)) * fade, alpha = (type == 0 ? .36f : type == 1 ? .86f : type == 2 ? .38f : type == 3 ? .52f : type == 4 ? .42f : .32f) * breath;
                int palette = type == 0 ? 1 : type == 1 || type == 3 ? 0 : 2;
                for (int j = 0; j < 72; j++)
                    Strip(_cloud, _temp[j], _temp[j + 1], _tempNormals[j], _tempNormals[j + 1], _tempWidth[j] * 2.15f, _tempWidth[j + 1] * 2.15f, CloudColor(_temp[j].Y, palette, alpha), CloudColor(_temp[j + 1].Y, palette, alpha));
                if (type != 1 && type != 3)
                    continue;
                float shift = .3f + .12f * MathF.Sin(time * .36f + phase), width = (type == 1 ? .36f : .24f) + v * .12f;
                for (int j = 0; j < 72; j++)
                    Strip(_cloud, _temp[j] + _tempNormals[j] * _tempWidth[j] * shift, _temp[j + 1] + _tempNormals[j + 1] * _tempWidth[j + 1] * shift, _tempNormals[j], _tempNormals[j + 1], _tempWidth[j] * width * 2.15f, _tempWidth[j + 1] * width * 2.15f, CloudColor(_temp[j].Y, 1, (type == 1 ? .52f : .28f) * breath), CloudColor(_temp[j + 1].Y, 1, (type == 1 ? .52f : .28f) * breath));
                if ((type == 1 && k != 1) || (type == 3 && k % 2 == 1))
                    WarmCloud(type, v, phase, time, breath);
            }
        }

        _cloud.Commit();
    }

    private void WarmCloud(int type, float variation, float phase, float time, float breath) {
        // Same five embedded veins as outer-cloud.js. Reuse the cloud batch,
        // flowing alpha mask and scratch arrays; no extra surface or texture.
        float start = .34f + variation * .18f, end = .94f - variation * .06f;
        for (int j = 0; j <= 72; j++) {
            float u = j / 72f, s = (u - start) / (end - start);
            float envelope = s > 0 && s < 1 ? MathF.Pow(MathF.Sin(MathF.PI * s), .9f) : 0;
            float shift = -.31f + .12f * MathF.Sin(u * 11 - time * .29f + phase);
            _points[j] = _temp[j] + _tempNormals[j] * _tempWidth[j] * shift;
            _width[j] = _tempWidth[j] * (type == 1 ? .43f : .32f) * envelope * (.86f + .14f * MathF.Sin(u * 17 - time * .46f + phase));
        }

        var chord = _temp[68] - _temp[26];
        float chordLength = MathF.Max(.0001f, chord.LengthSquared());
        Color Gold(Vector2 p, float alpha) {
            float u = Mathf.Clamp((p - _temp[26]).Dot(chord) / chordLength, 0, 1);
            var c = u < .42f ? C("50323e").Lerp(C("987032"), u / .42f) : u < .75f ? C("987032").Lerp(C("b58a43"), (u - .42f) / .33f) : C("b58a43").Lerp(C("69503d"), (u - .75f) / .25f);
            c.A = alpha;
            return c;
        }

        for (int pass = 0; pass < 2; pass++) {
            float width = pass == 0 ? 1 : .24f, shift = pass == 0 ? 0 : -.36f;
            float alpha = (pass == 0 ? type == 1 ? .72f : .52f : .27f) * breath;
            for (int j = 0; j < 72; j++) {
                if (_width[j] == 0 && _width[j + 1] == 0)
                    continue;
                var a = _points[j] + _tempNormals[j] * _width[j] * shift;
                var b = _points[j + 1] + _tempNormals[j + 1] * _width[j + 1] * shift;
                Strip(_cloud, a, b, _tempNormals[j], _tempNormals[j + 1], _width[j] * width * 2.15f, _width[j + 1] * width * 2.15f, pass == 0 ? Gold(a, alpha) : C("c39951", alpha), pass == 0 ? Gold(b, alpha) : C("c39951", alpha));
            }
        }
    }

    private void Inner(float time) {
        _inner.Clear();
        _folds.Clear();
        _flow.Clear();
        float phase = .35f - time * .58f, turns = 1.82f + .035f * MathF.Sin(time * .73f);
        for (int i = 0; i <= 224; i++) {
            float u = i / 224f, a = phase + u * MathF.Tau * turns + .045f * MathF.Sin(u * 15 - time * .9f), r = 8 + 112 * u + 1.4f * MathF.Sin(u * 18 - time * 1.1f) * MathF.Sin(MathF.PI * u);
            float w = (3.5f + 10.8f * u) * S(u / .055f) * (1 - S((u - .86f) / .14f)) * 1.25f;
            _points[i] = Vector2.FromAngle(a) * r;
            _width[i] = w * (1 + .16f * MathF.Sin(u * 19 - time * 1.35f));
            _other[i] = w * (.86f + .14f * MathF.Cos(u * 23 - time * 1.1f));
        }

        Normals(_points, _normals, 224);
        for (int i = 0; i < 224; i++) {
            var a = _points[i] + _normals[i] * (_width[i] - _other[i]) * .81f;
            var b = _points[i + 1] + _normals[i + 1] * (_width[i + 1] - _other[i + 1]) * .81f;
            Strip(_inner, a, b, _normals[i], _normals[i + 1], (_width[i] + _other[i]) * .81f, (_width[i + 1] + _other[i + 1]) * .81f, Colors.White, Colors.White);
        }

        for (int hook = 0; hook < 3; hook++) {
            float u = hook == 0 ? .28f : hook == 1 ? .57f : .82f, scale = hook == 0 ? .55f : hook == 1 ? .8f : 1, span = .075f + .02f * scale;
            for (int j = 0; j <= 48; j++) {
                float s = j / 48f, q = (u - span * s) * 224;
                int k = (int)q;
                float f = q - k;
                var p = _points[k].Lerp(_points[k + 1], f);
                var n = _normals[k].Lerp(_normals[k + 1], f);
                float w = Mathf.Lerp(_width[k], _width[k + 1], f), bend = S(s);
                _temp[j] = p + n * (w * (.45f + .55f * bend) + 15 * scale * bend);
                _tempNormals[j] = n;
                _tempWidth[j] = 8 * scale * MathF.Pow(1 - s, .85f) * 1.62f;
            }

            for (int j = 0; j < 48; j++)
                Strip(_inner, _temp[j], _temp[j + 1], _tempNormals[j], _tempNormals[j + 1], _tempWidth[j], _tempWidth[j + 1], Colors.White, Colors.White);
        }

        for (int fold = 0; fold < 3; fold++) {
            float start = fold == 0 ? .12f : fold == 1 ? .35f : .62f, end = fold == 0 ? .34f : fold == 1 ? .65f : .95f, ph = fold == 0 ? .8f : fold == 1 ? 2.2f : 4.7f;
            for (int j = 0; j <= 64; j++) {
                float s = j / 64f, u = Mathf.Lerp(start, end, s), q = u * 224;
                int k = (int)q;
                float f = q - k;
                var n = _normals[k].Lerp(_normals[k + 1], f);
                float w = Mathf.Lerp(_width[k], _width[k + 1], f);
                _temp[j] = _points[k].Lerp(_points[k + 1], f) + n * w * (.44f + .16f * MathF.Sin(u * 18 - time * .43f + ph));
                _tempNormals[j] = n;
                _tempWidth[j] = w * (.34f + .09f * MathF.Sin(u * 29 + time * .37f + ph)) * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * s)), .8f);
            }

            Color Shade(float y) {
                float u = Mathf.Clamp((y + 125) / 250, 0, 1);
                var c = u < .55f ? C("281046").Lerp(C("37185f"), u / .55f) : C("37185f").Lerp(C("30275e"), (u - .55f) / .45f);
                c.A = .64f + .06f * MathF.Sin(time * .31f + ph);
                return c;
            }

            for (int j = 0; j < 64; j++)
                Strip(_folds, _temp[j], _temp[j + 1], _tempNormals[j], _tempNormals[j + 1], _tempWidth[j], _tempWidth[j + 1], Shade(_temp[j].Y), Shade(_temp[j + 1].Y));
        }

        Color Flow(Vector2 p) {
            float u = Mathf.Clamp((p - new Vector2(-110, -75)).Dot(new Vector2(200, 190)) / 76100, 0, 1);
            return u < .58f ? C("743ef9", .35f).Lerp(C("3991ff", .55f), u / .58f) : C("3991ff", .55f).Lerp(C("5be2fa", .66f), (u - .58f) / .42f);
        }

        Vector2 Edge(int i, float lane) {
            float edge = lane + .13f * MathF.Sin(i / 224f * 21 - time * 1.4f);
            return _points[i] + _normals[i] * edge * (edge >= 0 ? _width[i] : _other[i]);
        }

        for (int i = 0; i < 224; i++)
            _flow.Quad(Project(Edge(i, -.35f)), Project(Edge(i, .48f)), Project(Edge(i + 1, -.35f)), Project(Edge(i + 1, .48f)), Flow(_points[i]), Flow(_points[i + 1]));
        _inner.Commit();
        _folds.Commit();
        _flow.Commit();
    }

    private void Stars(float time) {
        _stars.Clear();
        _starHalos.Clear();
        for (int i = 0; i < 34; i++) {
            float q = (i + .16f + .68f * StarSeed(i + 2)) / 34, u = MathF.Sqrt(.13f * .13f + q * (.91f * .91f - .13f * .13f)), lane = (StarSeed(i + 43) - .5f) * 1.22f;
            int kind = i % 6 == 0 ? 2 : i % 2 == 0 ? 1 : 0;
            float period = 2.9f + StarSeed(i + 89) * 3.1f, cycle = (time + StarSeed(i + 101) * 8) % period, p = cycle / (.8f + StarSeed(i + 113) * .7f), pulse = p >= 1 ? 0 : S(p / .3f) * (1 - S((p - .42f) / .58f));
            float alpha = (kind == 0 ? .13f : .045f) + pulse * (kind == 0 ? .42f : .9f), r = (kind == 2 ? 2.7f : kind == 1 ? 1.15f : .52f) * (1 + StarSeed(i + 67) * .35f) * (.64f + .36f * pulse);
            int k = (int)(u * 224);
            float f = u * 224 - k;
            var pos = _points[k].Lerp(_points[k + 1], f) + _normals[k].Lerp(_normals[k + 1], f) * Mathf.Lerp(lane >= 0 ? _width[k] : _other[k], lane >= 0 ? _width[k + 1] : _other[k + 1], f) * lane;
            float angle = (StarSeed(i + 131) - .5f) * .48f;
            if (kind == 2 && pulse > .16f)
                TexturedQuad(_starHalos, pos, new(r * 2.1f, 0), new(0, r * 2.1f / .4f), pulse);
            Star(_stars, pos, r, C(kind == 0 ? "63ceff" : "8ce6ff", alpha), angle);
            if (kind > 0)
                Star(_stars, pos, r * .53f, C("e5fcff", alpha * (.46f + .48f * pulse)), angle);
        }

        _stars.Commit();
        _starHalos.Commit();
    }

    private static void Star(VisualMesh mesh, Vector2 p, float radius, Color color, float angle) {
        Vector2 Orient(Vector2 q) {
            q = q.Rotated(angle) * radius;
            q.Y /= .4f;
            return Project(p + q);
        }

        for (int quadrant = 0; quadrant < 4; quadrant++) {
            var a = quadrant == 0 ? new Vector2(0, -1) : quadrant == 1 ? new Vector2(.76f, 0) : quadrant == 2 ? new Vector2(0, 1) : new Vector2(-.76f, 0);
            var b = quadrant == 0 ? new Vector2(.76f, 0) : quadrant == 1 ? new Vector2(0, 1) : quadrant == 2 ? new Vector2(-.76f, 0) : new Vector2(0, -1);
            var c = new Vector2(quadrant < 2 ? .15f : -.15f, quadrant == 0 || quadrant == 3 ? -.15f : .15f);
            Vector2 Point(float t) => a * ((1 - t) * (1 - t)) + c * (2 * t * (1 - t)) + b * (t * t);
            for (int j = 0; j < 8; j++) {
                mesh.Vertex(Project(p), color);
                mesh.Vertex(Orient(Point(j / 8f)), color);
                mesh.Vertex(Orient(Point((j + 1) / 8f)), color);
            }
        }
    }

    private static void TexturedQuad(VisualMesh mesh, Vector2 center, Vector2 x, Vector2 y, float alpha) {
        var tint = new Color(1, 1, 1, alpha);
        mesh.Quad(Project(center - x - y), Project(center + x - y), Project(center - x + y), Project(center + x + y), tint, tint);
    }

    private void Gold(float time, int count, float opacity, float growth) {
        _gold.Clear();
        _goldGlow.Clear();
        _goldShadow.Clear();
        _goldRoot.Scale = Vector2.One * growth;
        _goldRoot.Position = Vector2.One * (160 * (1 - growth));
        int heads = HighlightCounts[Math.Clamp(count, 0, 10)];
        if (heads == 0 || opacity <= 0) {
            _gold.Commit();
            _goldGlow.Commit();
            _goldShadow.Commit();
            return;
        }

        _goldRoot.Modulate = new(1, 1, 1, opacity);
        opacity = 1;
        float rotation = .45f - time * MathF.Tau / 12, spanScale = MathF.Min(1, 3f / heads), detail = heads == 5 ? .85f : heads == 7 ? .7f : 1;
        ((ShaderMaterial)_goldShadowGroup.Material).SetShaderParameter("sigma", 3f * detail);
        // Canvas paints every underlay first, then each head's body, three
        // moving filaments, two highlights and local glow. Keep that order.
        for (int stage = 0; stage < 2; stage++)
            for (int arc = 0; arc < heads; arc++) {
                int style = arc % 3;
                float arcAlpha = style == 0 ? 1 : style == 1 ? .88f : .94f;
                float span = (style == 0 ? 1.92f : style == 1 ? 1.48f : 1.72f) * spanScale;
                float width = (style == 0 ? 4.7f : style == 1 ? 3.9f : 4.25f) * detail, phase = arc * MathF.Tau / heads - .13f * span;
                float pulse = .94f + .06f * MathF.Sin(time * .83f + arc * 2.13f);
                for (int pass = stage == 0 ? 0 : 2; pass < (stage == 0 ? 2 : 8); pass++) {
                    float start = 0, end = 1, offset = 0, multiplier = 1, seed = arc, alpha;
                    int palette;
                    if (pass == 0) {
                        offset = -1.5f;
                        multiplier = 1.8f;
                        alpha = .36f;
                        palette = 0;
                    } else if (pass == 1) {
                        start = .02f;
                        end = .96f;
                        offset = 1.7f;
                        multiplier = 1.65f;
                        seed += .4f;
                        alpha = .19f;
                        palette = 1;
                    } else if (pass == 2) {
                        alpha = .86f * pulse;
                        palette = 2;
                    } else if (pass <= 5) {
                        int lane = pass - 3;
                        float q = (time * (.13f + lane * .024f) + arc * .31f + lane * .29f) % 1;
                        start = .03f + q * .4f;
                        end = MathF.Min(.985f, start + .37f + lane * .06f);
                        offset = (lane - 1) * 2.3f;
                        multiplier = .18f + lane * .035f;
                        seed += lane * 1.9f;
                        alpha = MathF.Pow(MathF.Sin(MathF.PI * q), 2) * (lane == 1 ? .57f : .36f);
                        palette = lane == 1 ? 3 : 1;
                    } else if (pass == 6) {
                        start = .59f;
                        end = .985f;
                        offset = -.45f;
                        multiplier = .43f;
                        seed += .8f;
                        alpha = .91f * pulse;
                        palette = 3;
                    } else {
                        start = .43f;
                        end = .88f;
                        offset = 2.1f;
                        multiplier = .17f;
                        seed += 1.8f;
                        alpha = .38f;
                        palette = 3;
                    }

                    for (int j = 0; j <= 64; j++) {
                        float v = j / 64f, u = Mathf.Lerp(start, end, v), a = phase + span * (1 - u);
                        float envelope = MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * v)), .65f) * (.19f + 2.9f * v * v * v);
                        float flow = .78f + .14f * MathF.Sin(u * 15 - time * 1.9f + seed) + .08f * MathF.Sin(u * 29 - time * 2.7f + seed * 2.3f);
                        float r = 67 + 8 * MathF.Sqrt(spanScale) * (.87f - u) + detail * (u - .87f) * MathF.Sin(MathF.PI * u) * (.6f * MathF.Sin(u * 5 + phase) + .22f * MathF.Sin(u * 13 - time * .8f + seed)) + offset * detail * MathF.Sin(MathF.PI * v);
                        _temp[j] = Vector2.FromAngle(a + rotation) * r;
                        _tempWidth[j] = width * multiplier * envelope * flow * (1 + .15f * MathF.Sin(a + rotation));
                    }

                    for (int j = 0; j <= 64; j++) {
                        var tangent = _temp[Math.Min(64, j + 1)] - _temp[Math.Max(0, j - 1)];
                        tangent.Y *= .4f;
                        tangent = tangent.Normalized();
                        _tempNormals[j] = new(-tangent.Y, tangent.X / .4f);
                    }

                    Color At(Vector2 point) {
                        // Canvas gradients run across the whole filled ribbon,
                        // including its two shoulders, not just the centreline.
                        var chord = _temp[64] - _temp[0];
                        float u = Mathf.Clamp((point - _temp[0]).Dot(chord) / MathF.Max(.0001f, chord.LengthSquared()), 0, 1);
                        Color a, b, c, d;
                        if (palette == 0) {
                            a = C("aa740c", 0);
                            b = C("c69214", .25f);
                            c = C("cda221");
                            d = C("e9bd32");
                        } else if (palette == 1) {
                            a = C("ca8f00", 0);
                            b = C("e6b204", .32f);
                            c = C("f5cf13");
                            d = C("ffe23c");
                        } else if (palette == 2) {
                            a = C("cc950e", 0);
                            b = C("dca914", .52f);
                            c = C("e8ba28");
                            d = C("ffea4f");
                        } else {
                            a = C("f8d014", 0);
                            b = C("ffe824", .4f);
                            c = C("fff678");
                            d = C("fffbd3");
                        }

                        var color = u < .35f ? a.Lerp(b, u / .35f) : u < .76f ? b.Lerp(c, (u - .35f) / .41f) : c.Lerp(d, (u - .76f) / .24f);
                        color.A *= opacity * arcAlpha * alpha;
                        return color;
                    }

                    for (int j = 0; j < 64; j++) {
                        var a = _temp[j] - _tempNormals[j] * _tempWidth[j];
                        var b = _temp[j] + _tempNormals[j] * _tempWidth[j];
                        var c = _temp[j + 1] - _tempNormals[j + 1] * _tempWidth[j + 1];
                        var d = _temp[j + 1] + _tempNormals[j + 1] * _tempWidth[j + 1];
                        void Draw(VisualMesh mesh, bool shadow) {
                            Color Tint(Vector2 p) {
                                var color = At(p);
                                return shadow ? C("f4c51a", color.A) : color;
                            }

                            mesh.Vertex(Project(a), Tint(a), new(0, 0));
                            mesh.Vertex(Project(b), Tint(b), new(1, 0));
                            mesh.Vertex(Project(c), Tint(c), new(0, 1));
                            mesh.Vertex(Project(c), Tint(c), new(0, 1));
                            mesh.Vertex(Project(b), Tint(b), new(1, 0));
                            mesh.Vertex(Project(d), Tint(d), new(1, 1));
                        }

                        Draw(_gold, false);
                        if (pass == 1)
                            Draw(_goldShadow, true);
                    }
                }

                if (stage == 1) {
                    float a = arc * MathF.Tau / heads + rotation;
                    var pos = Vector2.FromAngle(a) * 67;
                    TexturedQuad(_goldGlow, pos, new(10.5f * detail, 0), new(0, 10.5f * detail), opacity * arcAlpha * .21f * pulse);
                    var axis = Vector2.FromAngle(a - MathF.PI / 2);
                    TexturedQuad(_goldGlow, pos, axis * (2.8f * detail * 1.9f), new Vector2(-axis.Y, axis.X) * (2.8f * detail * .68f), opacity * arcAlpha * .65f * pulse);
                }
            }

        _gold.Commit();
        _goldGlow.Commit();
        _goldShadow.Commit();
    }

    private void Transition(float time, float exitAge, int count, float options, float optionsAge, float optionGrowth) {
        _transition.Clear();
        _transitionStars.Clear();
        bool leaving = exitAge >= 0;
        int heads = HighlightCounts[Math.Clamp(count, 0, 10)];
        // Never turn the third activation into a fourth flash on exit.
        float flash = leaving ? 0 : S(optionsAge / .035f) * (1 - S((optionsAge - .065f) / .29f));
        if (options > 0)
            for (int i = 0; i < heads && flash > 0; i++) {
                float a = .45f - time * MathF.Tau / 12 + i * MathF.Tau / heads, dense = heads >= 5 ? .76f : 1;
                TexturedQuad(_transitionStars, Vector2.FromAngle(a) * 67 * optionGrowth, new(32 * dense * optionGrowth, 0), new(0, 80 * dense * optionGrowth), flash);
            }

        _transitionStars.Commit();
        // Both cyan and gold outward waves belong to the initial entrance.
        // Only the option heads/planets wait for the completed native draw.
        for (int group = 0; group < 2; group++) {
            float clock = leaving ? exitAge : time;
            float growth = 1;
            if (clock < 0 || clock >= (leaving ? 1.05f : .95f))
                continue;
            for (int wave = 1; wave >= 0; wave--) {
                float t = clock - .055f - wave * .105f, duration = leaving ? .89f : .78f;
                if (t <= 0 || t >= duration)
                    continue;
                float progress = 1 - MathF.Pow(1 - t / duration, 3), radius = (leaving ? 75 : 22) + (leaving ? 65 : 118) * progress;
                float alpha = S(t / .085f) * (1 - S((t / duration - .24f) / .76f)) * (wave == 1 ? .42f : .8f);
                for (int arc = 0; arc < 3; arc++)
                    for (int pass = group == 0 ? 0 : 3; pass < (group == 0 ? 3 : 5); pass++) {
                        float phase = .45f - time * MathF.Tau / 12 + arc * MathF.Tau / 3 + .12f * clock + wave * .32f, span = 1.44f + arc * .16f;
                        float r = radius, w = pass == 0 ? 8 : pass == 1 ? 3.4f : pass == 2 ? .85f : pass == 3 ? 3.8f : .72f;
                        if (pass == 0) {
                            r -= 4;
                            phase -= .07f;
                            span += .16f;
                        } else if (pass == 2) {
                            r += .5f;
                            phase += .04f;
                            span *= .9f;
                        } else if (pass == 3) {
                            r -= 2;
                            phase += .16f;
                            span *= .73f;
                        } else if (pass == 4) {
                            r -= 1;
                            phase += .2f;
                            span *= .64f;
                        }

                        for (int j = 0; j <= 48; j++) {
                            float u = j / 48f, a = phase + u * span;
                            _temp[j] = Vector2.FromAngle(a) * (r + 1.5f * MathF.Sin(u * 7 + phase)) * growth;
                            _tempNormals[j] = Vector2.FromAngle(a);
                            _tempWidth[j] = w * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * u)), .8f) * (1 + .18f * MathF.Sin(u * 11 + phase)) * 2.15f * growth;
                        }

                        var color = C(pass == 0 ? "6051ef" : pass == 1 ? "50caff" : pass == 2 ? "c5f7ff" : pass == 3 ? "ffdb40" : "fff4b5", alpha * (pass == 0 ? .43f : pass == 1 ? .7f : pass == 2 ? .72f : pass == 3 ? .5f : .88f));
                        for (int j = 0; j < 48; j++)
                            Strip(_transition, _temp[j], _temp[j + 1], _tempNormals[j], _tempNormals[j + 1], _tempWidth[j], _tempWidth[j + 1], color, color);
                    }
            }
        }

        _transition.Commit();
    }

    internal void Update(float time, int count, float options, float exitAge, float opacity, float optionsAge) {
        float optionGrowth = .23f + .77f * (1 - MathF.Pow(1 - Mathf.Clamp(optionsAge / .7f, 0, 1), 3));
        _stable.SelfModulate = new(1, 1, 1, opacity);
        Clouds(time);
        Inner(time);
        Stars(time);
        Gold(time, count, options, optionGrowth);
        Transition(time, exitAge, count, options, optionsAge, optionGrowth);
        _outerView.RenderTargetUpdateMode = _maskView.RenderTargetUpdateMode = _colorView.RenderTargetUpdateMode = _goldView.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public void Dispose() {
        foreach (var m in new[] {
            _cloud,
            _inner,
            _innerBase,
            _folds,
            _flow,
            _stars,
            _starHalos,
            _gold,
            _goldShadow,
            _goldGlow,
            _transition,
            _transitionStars
        }

        )
            m.Dispose();
        foreach (var m in new[] {
            _outerSurface,
            _innerSurface,
            _goldSurface,
            _foldGroup.Material,
            _flowGroup.Material,
            _goldShadowGroup.Material
        }

        )
            m?.Dispose();
    }
}
