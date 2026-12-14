using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;
using RegentFX.ThirdParty.Audio;

#pragma warning disable CS4014

namespace RegentFX.Scripts.Vfx.Cards;

[CardFx(typeof(MegaCrit.Sts2.Core.Models.Cards.WroughtInWar))]
public class WroughtInWar : CardFX {
    public override HoldingModes HoldingMode => HoldingModes.None;

    public override string? VfxScenePath => "res://RegentFX/scenes/vfx/wrought_in_war.tscn";

    public override bool UseV2Patch => true;
    public override bool HasOnBeforeDamageTargeted => true;
    public override async Task OnBeforeDamage(AttackCommand command, IReadOnlyList<Creature> targets) {
        Creature? target = targets.Count == 1 ? targets[0] : null;
        if (target is null or { IsDead: true }) return;
        await PlayVfx(target);
    }
    
    private async Task PlayVfx(Creature target) {
        if (TestMode.IsOn) return;
        NCreature? targetNode = NCombatRoom.Instance?.GetCreatureNode(target);
        if (targetNode == null) {
            return;
        }
        FmodLite.Play("event:/RegentFx/sfx/cards/wrought_in_war");
        VFXUtil.PlaySimple(VfxScenePath, targetNode.VfxSpawnPosition);
        await VFXUtil.Wait(0.1f);
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
        await VFXUtil.Wait(0.15f);
    }
}