using MegaCrit.Sts2.Core.Helpers;
using System.Threading;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RegentFX.Scripts.Vfx.Reviewed;
using Native = MegaCrit.Sts2.Core.Models.Cards.DecisionsDecisions;

namespace RegentFX.Scripts.Patches;

// Observation only. All original tasks, filters, card choices and AutoPlay
// calls run unchanged. AsyncLocal scopes follow nested plays across awaits;
// a process-global "current card" cannot distinguish simultaneous players.
[HarmonyPatch]
public static class DecisionsPatch {
    internal sealed class Session(Native source, Session? parent, DecisionsGalaxy view) {
        internal readonly Native Source = source;
        internal readonly Session? Parent = parent;
        internal readonly DecisionsGalaxy View = view;
        internal CardModel[] Options = [];
        internal CardModel? Selected;
        internal int Attempts, Activations;
        internal bool Selecting, Finished, IsFinalPlay;
    }

    internal sealed class AutoScope(Session session, CardModel? card) {
        internal readonly Session Session = session;
        internal readonly CardModel? Card = card;
        internal int LastPlayIndex = -1;
    }

    private static readonly AsyncLocal<Session?> Current = new();
    private static readonly AsyncLocal<AutoScope?> Auto = new();
    internal static void Safe(Action action) {
        try {
            action();
        } catch (Exception e) {
            Entry.Logger.Warn("Decisions visual: " + e);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Native), "OnPlay")]
    private static void Begin(Native __instance, out Session? __state) {
        __state = Current.Value;
        Safe(() => {
            if (!Vfx.Cards.CardFX.IsTypeEnabled<Vfx.Cards.DecisionsDecisions>() || !Setting.CanShowEffects(__instance.Owner) || NCombatRoom.Instance is not { } room || __instance.Owner.Creature.IsDead)
                return;
            var parent = Current.Value;
            if (parent?.Finished == true || parent?.Source.Owner != __instance.Owner)
                parent = null;
            var view = parent?.View;
            if (view == null || !GodotObject.IsInstanceValid(view) || view.IsQueuedForDeletion()) {
                parent = null;
                var actor = room.GetCreatureNode(__instance.Owner.Creature);
                if (actor == null)
                    return;
                view = new DecisionsGalaxy {
                    Name = "DecisionsGalaxy"
                };
                try {
                    room.AddChildSafely(view);
                    view.Initialize(actor, room, __instance.Owner);
                } catch {
                    view.QueueFree();
                    throw;
                }
            }

            var session = new Session(__instance, parent, view);
            Current.Value = session;
            view.Begin(session);
        });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Native), "OnPlay")]
    private static void ObserveEnd(Native __instance, ref Task __result) {
        if (Current.Value is { } session && ReferenceEquals(session.Source, __instance))
            __result = Finish(__result, session);
    }

    private static async Task Finish(Task original, Session session) {
        try {
            await original;
        } finally {
            Safe(() => {
                session.Finished = true;
                session.Selecting = false;
                if (GodotObject.IsInstanceValid(session.View))
                    session.View.Complete(session);
            });
        }
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(Native), "OnPlay")]
    private static void Restore(Session? __state) => Current.Value = __state;
    [HarmonyPrefix, HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHand))]
    private static void Selecting(Player player, Func<CardModel, bool>? filter, AbstractModel source, out Session? __state) {
        __state = null;
        var session = Current.Value;
        if (session == null || !ReferenceEquals(session.Source, source) || session.Source.Owner != player)
            return;
        __state = session;
        Safe(() => {
            // This command is reached only AFTER native Draw completes. Never
            // count the pre-draw hand. Preserve exact mutable card identities.
            session.Options = player.PlayerCombatState!.Hand.Cards.Where(filter ?? (_ => true)).ToArray();
            session.Selecting = true;
            session.View.ShowOptions(session);
        });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHand))]
    private static void SelectionResult(Session? __state, ref Task<IEnumerable<CardModel>> __result) {
        if (__state != null)
            __result = Chosen(__result, __state);
    }

    private static async Task<IEnumerable<CardModel>> Chosen(Task<IEnumerable<CardModel>> original, Session session) {
        try {
            var result = await original;
            Safe(() => {
                session.Selected = result.FirstOrDefault();
                session.Selecting = false;
                session.View.Confirm(session);
            });
            return result;
        } finally {
            session.Selecting = false;
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static void BeginAuto(CardModel card, out AutoScope? __state) {
        __state = Auto.Value;
        var session = Current.Value;
        if (session == null || session.Finished)
            return;
        // A nested AutoPlay has its own replay indices, even for the same card.
        // Mask the outer scope until the finalizer restores it.
        if (__state?.Session == session) {
            Auto.Value = new AutoScope(session, null);
            return;
        }
        if (!ReferenceEquals(session.Selected, card))
            return;
        session.Attempts++;
        session.IsFinalPlay = false;
        Auto.Value = new AutoScope(session, card);
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static void RestoreAuto(AutoScope? __state) => Auto.Value = __state;
    [HarmonyPostfix, HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayStarted))]
    private static void ActualPlay(CardPlay cardPlay) {
        var scope = Auto.Value;
        if (scope == null || !cardPlay.IsAutoPlay || !ReferenceEquals(scope.Card, cardPlay.Card)
            || cardPlay.PlayIndex <= scope.LastPlayIndex)
            return;
        scope.LastPlayIndex = cardPlay.PlayIndex;
        Safe(() => {
            var session = scope.Session;
            session.Activations++;
            // Each AutoPlay can produce multiple CardPlayStarted events via Replay.
            session.IsFinalPlay = cardPlay.IsLastInSeries && session.Attempts >= session.Source.DynamicVars["Repeat"].IntValue;
            bool last = cardPlay.Card is not Native && session.IsFinalPlay;
            for (var parent = session.Parent; parent != null; parent = parent.Parent)
                last &= parent.IsFinalPlay;
            session.View.Activate(session, last);
        });
    }
}
