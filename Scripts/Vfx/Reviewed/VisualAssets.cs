using System.IO.Compression;
using System.Text.Json;
using Godot;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Immutable resources are shared for the whole mod session. No file IO in _Process.
internal static class VisualAssets {
    internal const string Root = "res://RegentFX/data/reviewed/";
    private static readonly Dictionary<string, Texture2D> Textures = [];
    private static readonly Dictionary<string, Shader> Shaders = [];
    internal static Texture2D Texture(string name) {
        if (!Textures.TryGetValue(name, out var value)) {
            value = ResourceLoader.Load<Texture2D>(name.StartsWith("res://") ? name : Root + name);
            if(value==null)throw new InvalidDataException("Missing Regent texture: "+name);
            Textures.Add(name,value);
        }
        return value;
    }
    internal static Shader Shader(string name) {
        if (!Shaders.TryGetValue(name, out var value)) {
            value = ResourceLoader.Load<Shader>(Root + name + ".gdshader");
            if(value==null)throw new InvalidDataException("Missing Regent shader: "+name);
            Shaders.Add(name,value);
        }
        return value;
    }
    internal static T DecodeAnimation<T>(string name) {
        var resource = $"RegentFX.Animation.{name}.json.br";
        using var input = typeof(VisualAssets).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"Missing embedded animation: {resource}");
        using var unzip = new BrotliStream(input, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<T>(unzip, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException($"Empty animation: {resource}");
    }

    internal static float Smooth(float x) { x = Mathf.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
}

// Same bounded triangle submission as the optimized End of Days renderer.
// Arrays and materials belong to the effect; they are never allocated per frame.
internal sealed class VisualMesh : IDisposable {
    internal readonly Node2D Node;
    internal readonly Vector2[] Points, Uvs;
    internal readonly Color[] Colors;
    private readonly int[] _indices;
    private int _count;
    private readonly Texture2D? _texture;
    internal VisualMesh(Node parent, string name, int capacity, Texture2D? texture = null, ShaderMaterial? material = null) {
        Points = new Vector2[capacity]; Uvs = new Vector2[capacity]; Colors = new Color[capacity];
        _indices = Enumerable.Range(0, capacity).ToArray(); _texture = texture;
        Node = new Node2D { Name = name, Material = material, TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        parent.AddChild(Node); Node.Draw += Draw;
    }
    internal void Clear() => _count = 0;
    internal void Vertex(Vector2 p, Color color, Vector2 uv = default) {
        if (_count == Points.Length) throw new InvalidOperationException("Visual mesh capacity exceeded");
        Points[_count] = p; Colors[_count] = color; Uvs[_count++] = uv;
    }
    internal void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb) {
        Vertex(a, ca, new(0,0)); Vertex(b, ca, new(1,0)); Vertex(c, cb, new(0,1));
        Vertex(c, cb, new(0,1)); Vertex(b, ca, new(1,0)); Vertex(d, cb, new(1,1));
    }
    internal void Commit() { Node.Visible = _count > 0; Node.QueueRedraw(); }
    private void Draw() { if (_count > 0) RenderingServer.CanvasItemAddTriangleArray(Node.GetCanvasItem(), _indices.AsSpan(0, _count), Points.AsSpan(0, _count), Colors.AsSpan(0, _count), Uvs.AsSpan(0, _count), ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, _texture?.GetRid() ?? default, -1); }
    public void Dispose() { if (GodotObject.IsInstanceValid(Node)) { Node.Hide(); var material = Node.Material; Node.Material = null; material?.Dispose(); Node.QueueFree(); } }
}
