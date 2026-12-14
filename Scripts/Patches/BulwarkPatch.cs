using MegaCrit.Sts2.Core.Helpers;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Vfx.Reviewed;
using Native = MegaCrit.Sts2.Core.Models.Cards;

namespace RegentFX.Scripts.Patches;

// Visual observers only: no replacement task, waits, gameplay state or RNG.
[HarmonyPatch]
public static class BulwarkPatch {
    [HarmonyPrefix, HarmonyPatch(typeof(Native.Bulwark), "OnPlay")]
    private static void Played(Native.Bulwark __instance) {
        if (!Vfx.Cards.CardFX.IsTypeEnabled<Vfx.Cards.Bulwark>() || !Setting.CanShowEffects(__instance.Owner) || __instance.Owner.Creature.IsDead || NCombatRoom.Instance is not { } room)
            return;
        var actor = room.GetCreatureNode(__instance.Owner.Creature);
        if (actor == null)
            return;
        BulwarkWall? wall = null;
        try {
            // Snapshot the largest existing sword before the current forge.
            // Never forecast this cast's forge gain or subscribe to Forge to
            // resize it later. Use the 20-damage size if no sword exists.
            float damage = actor.GetChildren().OfType<NSovereignBladeVfx>().Where(s => !s.IsQueuedForDeletion()).Select(s => s.Card.DynamicVars.Damage.IntValue).DefaultIfEmpty(20).Max();
            wall = new BulwarkWall {
                Name = "BulwarkWall"
            };
            room.AddChildSafely(wall);
            wall.Initialize(actor, room, damage);
            // Keep every native sword, its eye and its own forge/attack animation in the original layer.
        } catch (Exception e) {
            if (wall != null && GodotObject.IsInstanceValid(wall))
                wall.QueueFree();
            Entry.Logger.Warn("Bulwark visual: " + e);
        }
    }
}
