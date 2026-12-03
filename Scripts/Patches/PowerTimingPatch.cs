using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RegentFX.Scripts.Vfx;
using RegentFX.Scripts.Vfx.Powers;

namespace RegentFX.Scripts.Patches;

/// <summary>
/// 能力监听补丁
/// </summary>
[HarmonyPatch]
public static class PowerTimingPatch {

    internal static void RefreshTeammateEffects() {
        var state = MegaCrit.Sts2.Core.Combat.CombatManager.Instance.DebugOnlyGetState();
        if (state == null) return;
        ReviewedCardsPatch.RestoreOrbits();
        foreach (var player in state.Players) {
            if (LocalContext.IsMe(player)) continue;
            var owner = player.Creature;
            if (!Setting.CanShowEffects(player) || owner.IsDead) {
                SupermassivePatch.RemoveController(player);
                new Vfx.Powers.BlackHole().AfterAfterRemoved(owner);
                new PillarOfCreation().AfterAfterRemoved(owner);
                continue;
            }

            SupermassivePatch.EnsureController(player);
            foreach (var power in owner.Powers) {
                if (power is BlackHolePower && !Blackhole.Blackholes.ContainsKey(owner) ||
                    power is PillarOfCreationPower && !Pillar.Pillars.ContainsKey(owner)) {
                    PowerFX.FromPower(power)?.BeforeBeforeApplied(owner, power.Amount);
                }
            }
        }
    }

    static PowerFX? checkPower(PowerModel powerModel, Creature? target = null) {
        var p = PowerFX.FromPower(powerModel);
        if (p == null) return null;
        var owner = target ?? powerModel.Owner;
        if (owner == null) return null;
        return !Setting.CanShowEffects(owner.Player) ? null : p;
    }
    
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.BeforeApplied))]
    public static void BeforeBeforeAppliedPatch(PowerModel __instance, Creature target, Decimal amount) {
        if (amount == 0 || target.IsDead) return;
        PowerFX? p = checkPower(__instance, target);
        if (p == null) return;
        p.BeforeBeforeApplied(target, amount);
    }
    
    [HarmonyPostfix]
    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.AfterRemoved))]
    public static void AfterAfterRemovedPatch(PowerModel __instance, Creature oldOwner) {
        PowerFX? p = checkPower(__instance, oldOwner);
        if (p == null) return;
        p.AfterAfterRemoved(oldOwner);
    }
    
    [HarmonyPostfix]
    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.SetAmount))]
    public static void AfterSetAmountPatch(PowerModel __instance, int amount) {
        PowerFX? p = checkPower(__instance);
        if (p == null) return;
        p.AfterSetAmount(amount);
    }
}
