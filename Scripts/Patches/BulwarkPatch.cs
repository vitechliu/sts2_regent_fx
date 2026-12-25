using MegaCrit.Sts2.Core.Helpers;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RegentFX.Scripts.Vfx.Reviewed;
using RegentFX.ThirdParty.Audio;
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
            // Match ForgeCmd's pre-forge check. A later forge can recreate the
            // visual of an exhausted blade, so scene nodes are not authoritative.
            int damage = __instance.Owner.PlayerCombatState!.AllCards
                .OfType<Native.SovereignBlade>()
                .Where(s => !s.IsDupe && s.Pile?.Type != PileType.Exhaust)
                .Select(s => s.DynamicVars.Damage.IntValue)
                .DefaultIfEmpty(20)
                .Max();
            wall = new BulwarkWall {
                Name = "BulwarkWall"
            };
            room.AddChildSafely(wall);
            wall.Initialize(actor, room, damage);
            FmodLite.Play("event:/RegentFx/sfx/cards/bulwark");
            // Keep every native sword, its eye and its own forge/attack animation in the original layer.
        } catch (Exception e) {
            if (wall != null && GodotObject.IsInstanceValid(wall))
                wall.QueueFree();
            Entry.Logger.Warn("Bulwark visual: " + e);
        }
    }
}
