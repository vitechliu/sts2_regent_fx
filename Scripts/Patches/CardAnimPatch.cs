using HarmonyLib;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Vfx;
using RegentFX.Scripts.Vfx.Cards;

namespace RegentFX.Scripts.Patches;

[HarmonyPatch]
public static class CardAnimPatch {
    private static readonly ConditionalWeakTable<NCreature, CardModel> HiddenWeapons = new();

    [ThreadStatic]
    private static AttackCommand? _resumingAttack;
    
    
    [HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.Execute))]
    [HarmonyPrefix]
    public static bool ExecutePatch(AttackCommand __instance, PlayerChoiceContext? choiceContext,
        ref Task<AttackCommand> __result, out AttackCommand? __state) {
        // 记录当前攻击来源，供动画链路末端（如NRegentVfx.Attack）读取
        __state = AttackVfxContext.CurrentAttackCommand.Value;
        AttackVfxContext.CurrentAttackCommand.Value = __instance;
        if (ReferenceEquals(_resumingAttack, __instance)) return true;

        if (__instance.ModelSource is not CardModel card) return true;
        try {
            var cardFX = CardFX.FromCard(card);
            if (cardFX == null || !cardFX.UseV2Patch) return true;
            var attacker = NCombatRoom.Instance?.GetCreatureNode(card.Owner.Creature);
            if (attacker != null) HiddenWeapons.Remove(attacker);
            if (!Setting.CanShowEffects(card.Owner)) return true;
            if (attacker != null && cardFX.ShouldDisableRegentWeaponAttack) HiddenWeapons.Add(attacker, card);
            // if (cardFX.DisableAttackAnim) {
            //     __instance.WithNoAttackerAnim();
            // }
            // 旧版无参 BeforeDamage 通过 DamageTargetPatch 统一处理；这里不再重复注册
            if (cardFX.ChangeHitFx != null) {
                __instance.WithHitFx(cardFX.ChangeHitFx);
            }
            if (cardFX.RemoveHitFx) {
                __instance.WithHitFx();
            }
            if (cardFX.HasOnBeforeExecute) {
                __result = RunCustomFlow(cardFX, __instance, choiceContext);
                return false;
            }
        }
        catch (InvalidCastException) {
        }
        return true;
    }

    [HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.Execute))]
    [HarmonyFinalizer]
    static void RestoreAttackContext(AttackCommand? __state) {
        AttackVfxContext.CurrentAttackCommand.Value = __state;
    }

    static async Task<AttackCommand> RunCustomFlow(CardFX cardFX, AttackCommand instance, PlayerChoiceContext? choiceContext) {
        try {
            await cardFX.OnBeforeExecute();
        }
        catch (Exception ex) {
            Entry.Logger.Warn($"[{cardFX.GetType().Name}] 攻击前特效失败: {ex}");
        }

        return await ResumeAttack(instance, choiceContext);
    }

    static Task<AttackCommand> ResumeAttack(AttackCommand instance, PlayerChoiceContext? choiceContext) {
        var previous = _resumingAttack;
        _resumingAttack = instance;
        try {
            return instance.Execute(choiceContext);
        } finally {
            _resumingAttack = previous;
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
    [HarmonyPostfix]
    public static void PostOnPlayPatch(CardModel __instance, ref Task __result) {
        __result = AsyncPostOnPlayPatch(__result, __instance);
    }

    static async Task AsyncPostOnPlayPatch(Task originalTask, CardModel card) {
        try {
            await originalTask;
        }
        finally {
            var attacker = NCombatRoom.Instance?.GetCreatureNode(card.Owner.Creature);
            if (attacker != null && HiddenWeapons.TryGetValue(attacker, out var hidden) && ReferenceEquals(hidden, card))
                HiddenWeapons.Remove(attacker);
            try {
                Entry.StarEffectController?.OnCardPlayed(card);
            }
            catch (Exception ex) {
                Entry.Logger.Warn($"[{card.Id}] 出牌后特效清理失败: {ex}");
            }
        }
    }
    
    //阻止群星动画
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NRegentVfx), nameof(NRegentVfx.Attack))]
    static bool PreventRegentAnimPatch(NRegentVfx __instance) {
        for (var node = __instance.GetParent(); node != null; node = node.GetParent()) {
            if (node is NCreature creature) return !HiddenWeapons.TryGetValue(creature, out _);
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SfxCmd), nameof(SfxCmd.Play), [typeof(string), typeof(float)])]
    static bool PlayOriginalAttackSound(string sfx) {
        if (sfx != CardFX.DEFAULT_REGENT_ATTACK_SFX || Setting.DisableModSounds) return true;
        var source = AttackVfxContext.CurrentAttackCommand.Value?.ModelSource as CardModel;
        return source == null || !Setting.CanShowEffects(source.Owner) ||
               CardFX.FromCard(source) is not { UseV2Patch: true, ShouldDisableRegentWeaponSFX: true };
    }
}
