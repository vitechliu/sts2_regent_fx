using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

#pragma warning disable CS4014

namespace RegentFX.Scripts.Vfx.Cards;

[CardFx(typeof(MegaCrit.Sts2.Core.Models.Cards.StrikeRegent))]
public class StrikeRegent : CardFX {
    public override HoldingModes HoldingMode => HoldingModes.None;
    
    public override bool UseV2Patch => true;
    public override bool HasOnBeforeDamageTargeted => true;
    public override string? ChangeHitFx => "vfx/vfx_starry_impact";
    public override bool ShouldDisableRegentWeaponSFX => false;


    public override async Task OnBeforeDamage(AttackCommand command, IReadOnlyList<Creature> targets) {
        Creature? target = targets.Count == 1 ? targets[0] : null;
        if (target is null or { IsDead: true }) return;
        await PlayVfx(target);
    }
    private static async Task PlayVfx(Creature target) {
        if (TestMode.IsOn) return;
        NCreature? targetNode = NCombatRoom.Instance?.GetCreatureNode(target);
        if (targetNode == null) {
            return;
        }
        Blade.PlayBlade(targetNode.VfxSpawnPosition);
        await VFXUtil.Wait(0.05f);
    }
}