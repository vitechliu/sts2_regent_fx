using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RegentFX.Scripts.Vfx;
using RegentFX.Scripts.Vfx.Cards;

namespace RegentFX.Scripts.Patches;

/// <summary>
/// 超质量体黑洞的战斗事件桥接。
/// </summary>
[HarmonyPatch]
public static class SupermassivePatch {
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.CreateAllyNodes))]
    [HarmonyPostfix]
    public static void CreateAllyNodesPostfix() {
        var players = CombatManager.Instance.DebugOnlyGetState()?.Players;
        if (players == null) return;
        foreach (var player in players) EnsureController(player);
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardGeneratedForCombat))]
    [HarmonyPostfix]
    public static void CardGeneratedPostfix(
        ICombatState combatState,
        CardModel card,
        Player? creator,
        ref Task __result) {
        if (creator == null || !Setting.CanShowEffects(creator)) return;
        __result = NotifyAfterGenerated(__result, combatState, creator);
    }

    private static async Task NotifyAfterGenerated(Task original, ICombatState combatState, Player creator) {
        await original;
        if (creator.Creature.CombatState != combatState || creator.Creature.IsDead) return;
        EnsureController(creator)?.OnCardGenerated(creator);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.OnProceedButtonPressed))]
    public static void CombatEndPrefix() {
        ClearController();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NCombatRoom), "_ExitTree")]
    public static void CombatRoomExitPrefix() {
        ClearController();
    }

    private static readonly Dictionary<Player, SupermassiveController> Controllers = new();

    internal static SupermassiveController? GetController(Player? owner) =>
        owner == null ? null : Controllers.GetValueOrDefault(owner);

    internal static SupermassiveController? EnsureController(Player player) {
        var room = NCombatRoom.Instance;
        if (!CardFX.IsTypeEnabled<Supermassive>() || !Setting.CanShowEffects(player) ||
            room == null || player.PlayerCombatState == null || player.Creature.IsDead) return null;
        if (Controllers.TryGetValue(player, out var existing)) return existing;
        var node = room.GetCreatureNode(player.Creature);
        if (node == null) return null;
        var controller = new SupermassiveController();
        room.CombatVfxContainer.AddChildSafely(controller);
        controller.Initialize(node, player);
        Controllers.Add(player, controller);
        return controller;
    }

    internal static void RemoveController(Player player) {
        if (!Controllers.Remove(player, out var controller) || !GodotObject.IsInstanceValid(controller)) return;
        controller.ClearImmediate();
        controller.QueueFreeSafely();
    }

    private static void ClearController() {
        foreach (var owner in Controllers.Keys.ToArray()) RemoveController(owner);
    }
}
