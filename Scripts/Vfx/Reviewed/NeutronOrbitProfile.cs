using Godot;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace RegentFX.Scripts.Vfx.Reviewed;

// Geometry only. Texture overrides share the native scene path, so an installed
// assembly/mod ID alone cannot identify which appearance actually won loading.
internal sealed record NeutronOrbitProfile(string Name,float Radius,float[] Angles,float[] Ratios,float YawDegrees) {
    internal static readonly NeutronOrbitProfile Default=new("default",152,[-52,44,-24],[.28f,.25f,.18f],10);
    // Wider bespoke envelope for the leaning throne, hair and extended legs.
    // Separate plane angles rather than stacking near-parallel loops. Orb size,
    // ribbon thickness, period, color and native stars retain their shared behavior.
    private static readonly NeutronOrbitProfile Mesugaki=new("mesugaki-0.2",188,[-16,44,6],[.32f,.26f,.20f],4);
    private static readonly Lazy<NeutronOrbitProfile> Active=new(Detect);
    internal static NeutronOrbitProfile Resolve(NCreature actor) =>
        actor.Entity.Player?.Character is Regent ? Active.Value : Default;
    private static NeutronOrbitProfile Detect(){
        const string skeleton="res://.godot/imported/regent.skel-39be6864c337b6849cf3354d50c85591.spskel";
        const string mesugakiHash="705e657bbeaca409dfe1c70625e58200";
        // A single small resource hash when the first orbit is initialized.
        // No per-frame file IO, extra texture, viewport or particle simulation.
        return Godot.FileAccess.FileExists(skeleton)&&Godot.FileAccess.GetMd5(skeleton)==mesugakiHash?Mesugaki:Default;
    }
}
