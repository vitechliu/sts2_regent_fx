using Godot;

namespace RegentFX.Scripts.Vfx;

public partial class FallingStarVisual : Node2D {
    public override void _Ready() {
        if (System.Environment.GetEnvironmentVariable("REGENTFX_FALLING_STAR_FIXED") == "1") return;

        // Only the two sprays of loose impact flecks pivot around their authored origins.
        VaryFlecks(GetNode<Node2D>("Stage/GoldFlecks"), new Vector2(793.8f, 421.7f));
        VaryFlecks(GetNode<Node2D>("Stage/PinkFlecks"), new Vector2(752.8f, 427.15f));
    }

    private static void VaryFlecks(Node2D flecks, Vector2 origin) {
        float radians = Mathf.DegToRad((System.Random.Shared.NextSingle() * 2f - 1f) * 1.5f);
        flecks.Rotation = radians;
        flecks.Position = origin - origin.Rotated(radians);
    }
}
