using Godot;
using RegentFX.ThirdParty;

namespace RegentFX.Scripts.Vfx;

public partial class BigBangVisual : Node2D {
    private static readonly StringName Spread = "spread_radians";
    private static readonly StringName Seed = "cast_seed";

    public override void _Ready() {
        // Read once per cast so changing the setting cannot move a burst already on screen.
        bool fixedDirections = System.Environment.GetEnvironmentVariable("REGENTFX_BIG_BANG_FIXED") switch {
            "1" => true,
            "0" => false,
            _ => RitsuLibModConfig.GetRitsuLibSettingBool("BigBangFixedDirections")
        };
        if (fixedDirections) return;

        // Cosmetic variation never consumes the shared combat RNG.
        float seed = System.Random.Shared.NextSingle() * 512f;
        foreach (var group in GetNode<Node2D>("Stage").GetChildren()) {
            if (group is MeshInstance2D { Material: ShaderMaterial } mesh && mesh.IsInGroup("big_bang_particles")) {
                mesh.SetInstanceShaderParameter(Seed, seed);
                mesh.SetInstanceShaderParameter(Spread, Mathf.DegToRad(4f));
            }
        }
    }
}

