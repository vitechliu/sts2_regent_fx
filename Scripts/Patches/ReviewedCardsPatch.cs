using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RegentFX.Scripts.Vfx.Reviewed;
using RegentFX.ThirdParty.Audio;
using Fx = RegentFX.Scripts.Vfx.Cards;
using Native = MegaCrit.Sts2.Core.Models.Cards;

namespace RegentFX.Scripts.Patches;

[HarmonyPatch]
public static class ReviewedCardsPatch {
    private const string NeutronAegisSfx = "event:/RegentFx/sfx/cards/neutron_aegis";
    private const string ConvergenceSfx = "event:/RegentFx/sfx/cards/convergence";

    [HarmonyPrefix, HarmonyPatch(typeof(Native.NeutronAegis), "OnPlay")]
    private static void NeutronPlayed(Native.NeutronAegis __instance) {
        var owner = __instance.Owner;
        EnsureOrbit(owner);
        if (Fx.CardFX.IsTypeEnabled<Fx.NeutronAegis>() && Setting.CanShowEffects(owner) &&
            !owner.Creature.IsDead && NCombatRoom.Instance != null) {
            FmodLite.Play(NeutronAegisSfx);
        }
    }

    private static void EnsureOrbit(Player owner) {
        if (!Setting.CanShowEffects(owner) || owner.Creature.IsDead || NCombatRoom.Instance is not { } room) return;
        var actor = room.GetCreatureNode(owner.Creature);
        if (actor == null || actor.GetNodeOrNull<NeutronOrbit>("NeutronOrbit") != null) return;

        var orbit = new NeutronOrbit { Name = "NeutronOrbit" };
        try {
            actor.AddChildSafely(orbit);
            orbit.Initialize(actor, room);
        } catch (Exception ex) {
            orbit.QueueFree();
            Entry.Logger.Warn($"Neutron Aegis visual: {ex}");
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom._Ready))]
    internal static void RestoreOrbits() {
        var owners = CombatManager.Instance.History.Entries.OfType<CardPlayFinishedEntry>()
            .Select(entry => entry.CardPlay.Card).OfType<Native.NeutronAegis>()
            .Select(card => card.Owner).Distinct();
        foreach (var owner in owners) EnsureOrbit(owner);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Native.Convergence), "OnPlay")]
    private static void ConvergencePlayed(Native.Convergence __instance) {
        var owner = __instance.Owner;
        if (!Fx.CardFX.IsTypeEnabled<Fx.Convergence>() || !Setting.CanShowEffects(owner) ||
            owner.Creature.IsDead || NCombatRoom.Instance is not { } room) return;
        var actor = room.GetCreatureNode(owner.Creature);
        if (actor == null) return;
        var effect = new ConvergenceFlight { Name = "ConvergenceFlight" };
        try {
            room.AddChildSafely(effect);
            effect.Initialize(actor, room);
            FmodLite.Play(ConvergenceSfx);
        } catch (Exception ex) {
            effect.QueueFree();
            Entry.Logger.Warn($"Convergence visual: {ex}");
        }
    }
}
