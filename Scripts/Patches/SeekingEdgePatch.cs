using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Vfx;

namespace RegentFX.Scripts.Patches;

[HarmonyPatch]
public static class SeekingEdgePatch {
    private const string Container = "SpineSword/SwordBone/ScaleContainer";

    public static SeekingEdgeEye? FindEye(NSovereignBladeVfx blade) =>
        blade.GetNodeOrNull<SeekingEdgeEye>(Container + "/SeekingEdgeEye");

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NSovereignBladeVfx), nameof(NSovereignBladeVfx._Ready))]
    private static void AfterReady(NSovereignBladeVfx __instance) {
        if (NCombatRoom.Instance == null || __instance.Card?.Owner?.Creature is not { } owner
            || owner.IsDead || !LocalContext.IsMe(owner) || FindEye(__instance) != null) return;
        try {
            var parent = __instance.GetNodeOrNull<Node2D>(Container);
            if (parent == null) return;
            Vfx.Reviewed.NeutronSwordOcclusion.Register(__instance);
            var scene = Entry.ModSceneCache.TryGetValue(SeekingEdgeEye.ScenePath, out var cached)
                ? cached : ResourceLoader.Load<PackedScene>(SeekingEdgeEye.ScenePath);
            if (scene == null) return;
            var eye = scene.Instantiate<SeekingEdgeEye>();
            eye.Name = "SeekingEdgeEye";
            eye.Bind(__instance);
            parent.AddChildSafely(eye);
        } catch (Exception ex) {
            Entry.Logger.Warn($"[SeekingEdge] Cannot attach sword eye: {ex.Message}");
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NSovereignBladeVfx), nameof(NSovereignBladeVfx.Forge))]
    private static void AfterForge(NSovereignBladeVfx __instance) =>
        FindEye(__instance)?.BeginForge();

    // Watch the native sword, never AttackCommand or arbitrary attack cards.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NSovereignBladeVfx), nameof(NSovereignBladeVfx.Attack))]
    private static void AfterAttack(NSovereignBladeVfx __instance, Vector2 targetPos) =>
        FindEye(__instance)?.BeginAttack(targetPos);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NSovereignBladeVfx), "CleanupAttack")]
    private static void AfterCleanup(NSovereignBladeVfx __instance) =>
        FindEye(__instance)?.EndAttack();
}
