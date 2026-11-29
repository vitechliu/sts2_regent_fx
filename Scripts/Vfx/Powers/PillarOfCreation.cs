using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

#pragma warning disable CS4014

namespace RegentFX.Scripts.Vfx.Powers;

[PowerFx(typeof(PillarOfCreationPower))]
public class PillarOfCreation : PowerFX {
    public override string? VfxScenePath => Pillar.VfxScenePath;

    public override void BeforeBeforeApplied(Creature target, Decimal amount) {
        NCreature ownerNode = NCombatRoom.Instance?.GetCreatureNode(target);
        if (ownerNode == null) return;
        Pillar? b = Pillar.Spawn(target, Pillar.AnchorPosition(ownerNode));
        if (b == null || power is not PillarOfCreationPower model) return;
        SetSize(b, amount);
        void OnFlashed(PowerModel _) {
            if (!b.IsQueuedForDeletion() && Enabled && Setting.CanShowEffects(target.Player)) b.Activate();
        }
        model.Flashed += OnFlashed;
        b.TreeExiting += () => model.Flashed -= OnFlashed;
    }

    private static void SetSize(Pillar PillarOfCreationNode, Decimal amount) {
        var size = Mathf.Min(1.3f, ((float)amount - 3) * 0.04f + 1);
        // Entry.Logger.Info("[PillarOfCreationSetSize]" + size + " amount:" + amount);
        PillarOfCreationNode.SetStackScale(size);
    }
    
    public override void AfterAfterRemoved(Creature target) {
        if (Pillar.Pillars.TryGetValue(target, out var PillarOfCreation)) {
            PillarOfCreation.QueueFreeSafely();
            Pillar.Pillars.Remove(target);
        }
    }

    public override void AfterSetAmount(Decimal amount) {
        var c = power?.Owner;
        if (c != null && Pillar.Pillars.TryGetValue(c, out var PillarOfCreation)) {
            SetSize(PillarOfCreation, amount);
        }
    }
}
