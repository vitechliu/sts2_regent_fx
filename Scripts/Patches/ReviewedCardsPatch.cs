using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RegentFX.Scripts.Vfx.Reviewed;
using Fx=RegentFX.Scripts.Vfx.Cards;
using Native= MegaCrit.Sts2.Core.Models.Cards;

namespace RegentFX.Scripts.Patches;

[HarmonyPatch]
public static class ReviewedCardsPatch {
    public static void Preload(){
        foreach(var preload in new Action[]{NeutronOrbit.Preload,ConvergenceFlight.Preload})try{preload();}catch(Exception e){Entry.Logger.Warn("Reviewed Regent effect preload: "+e);}
    }
    [HarmonyPrefix,HarmonyPatch(typeof(Native.NeutronAegis),"OnPlay")]
    private static void NeutronPlayed(Native.NeutronAegis __instance)=>EnsureNeutron(__instance);
    private static void EnsureNeutron(CardModel card){
        if(!LocalContext.IsMe(card.Owner)||card.Owner.Creature.IsDead||NCombatRoom.Instance is not{} room)return;
        if(room.GetNodeOrNull<NeutronOrbit>("NeutronOrbit")!=null)return;
        var actor=room.GetCreatureNode(card.Owner.Creature);if(actor==null)return;
        var effect=new NeutronOrbit{Name="NeutronOrbit"};
        try{room.AddChildSafely(effect);effect.Initialize(actor,room);}catch(Exception e){effect.QueueFree();Entry.Logger.Warn("Neutron Aegis visual: "+e);}
    }
    [HarmonyPostfix,HarmonyPatch(typeof(NCombatRoom),nameof(NCombatRoom._Ready))]
    private static void RestoreRoom(){
        // This is a combat latch, not a PlatingPower or Block check. Losing
        // either must never remove the accepted persistent orbital effect.
        var played=CombatManager.Instance.History.Entries.OfType<CardPlayFinishedEntry>().LastOrDefault(e=>e.CardPlay.Card is Native.NeutronAegis&&LocalContext.IsMe(e.CardPlay.Card.Owner));
        if(played!=null)EnsureNeutron(played.CardPlay.Card);
    }
    [HarmonyPrefix,HarmonyPatch(typeof(Native.Convergence),"OnPlay")]
    private static void ConvergencePlayed(Native.Convergence __instance){
        if(!Fx.CardFX.IsTypeEnabled<Fx.Convergence>()||!LocalContext.IsMe(__instance.Owner)||__instance.Owner.Creature.IsDead||NCombatRoom.Instance is not{} room)return;
        var actor=room.GetCreatureNode(__instance.Owner.Creature);if(actor==null)return;
        var effect=new ConvergenceFlight{Name="ConvergenceFlight"};
        try{room.AddChildSafely(effect);effect.Initialize(actor,room);}catch(Exception e){effect.QueueFree();Entry.Logger.Warn("Convergence visual: "+e);}
    }
}
