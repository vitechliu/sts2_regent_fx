using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using RegentFX.Scripts.Vfx;
using RegentFX.Scripts.Vfx.Cards;

namespace RegentFX.Scripts.Patches;

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Damage), [
    typeof(PlayerChoiceContext), typeof(IEnumerable<DamageTargetData>), typeof(decimal),
    typeof(ValueProp), typeof(Creature), typeof(CardModel), typeof(CardPlay), typeof(ModifyDamageHookType)
])]
public static class DamageTargetPatch {
    [ThreadStatic]
    private static bool _resumingDamage;

    [HarmonyPrefix]
    public static bool DamagePrefix(
        PlayerChoiceContext choiceContext, IEnumerable<DamageTargetData>? targetData, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay,
        ModifyDamageHookType modifyDamageHookType, ref Task<IEnumerable<DamageResult>> __result) {
        if (_resumingDamage) {
            _resumingDamage = false;
            return true;
        }

        AttackCommand? command = AttackVfxContext.CurrentAttackCommand.Value;
        if (cardSource == null || targetData == null || dealer is { IsDead: true } ||
            command == null || !ReferenceEquals(command.ModelSource, cardSource) || !LocalContext.IsMe(cardSource.Owner)) {
            return true;
        }

        var cardFX = CardFX.FromCard(cardSource);
        if (cardFX == null || (!cardFX.HasOnBeforeDamage && !cardFX.HasOnBeforeDamageTargeted)) return true;

        __result = RunBeforeAndDamage(cardFX, command, choiceContext, targetData, amount, props,
            dealer, cardSource, cardPlay, modifyDamageHookType);
        return false;
    }

    private static async Task<IEnumerable<DamageResult>> RunBeforeAndDamage(
        CardFX cardFX, AttackCommand command, PlayerChoiceContext choiceContext, IEnumerable<DamageTargetData> targetData,
        decimal amount, ValueProp props, Creature? dealer, CardModel cardSource, CardPlay? cardPlay,
        ModifyDamageHookType modifyDamageHookType) {
        // 随机和群体攻击共用本击已选定的目标，保留每个目标的原版命中特效。
        var hits = targetData.ToArray();
        try {
            if (cardFX.HasOnBeforeDamageTargeted) {
                await cardFX.OnBeforeDamage(command, hits.Select(hit => hit.target).ToArray());
            } else {
                await cardFX.OnBeforeDamage(command);
            }
        }
        catch (Exception ex) {
            Entry.Logger.Warn($"[{cardFX.GetType().Name}] 伤害前特效失败: {ex}");
        }

        // 仅在同步重入补丁时跳过一次特效，原版伤害任务可以继续派生攻击。
        Task<IEnumerable<DamageResult>> damage;
        _resumingDamage = true;
        try {
            damage = CreatureCmd.Damage(choiceContext, hits, amount, props, dealer, cardSource, cardPlay, modifyDamageHookType);
        }
        finally {
            _resumingDamage = false;
        }
        return await damage;
    }
}
