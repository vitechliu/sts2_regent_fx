using MegaCrit.Sts2.Core.Models.Powers;

namespace RegentFX.Scripts.Vfx.Powers;

// The registry supplies preloading and the ordinary per-power settings toggle.
[PowerFx(typeof(SeekingEdgePower))]
public class SeekingEdge : PowerFX {
    public override string VfxScenePath => SeekingEdgeEye.ScenePath;
}
