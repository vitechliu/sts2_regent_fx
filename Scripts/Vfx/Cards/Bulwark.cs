namespace RegentFX.Scripts.Vfx.Cards;

[CardFx(typeof(MegaCrit.Sts2.Core.Models.Cards.Bulwark))]
public class Bulwark : CardFX {
    public override HoldingModes HoldingMode => HoldingModes.None;
    public override bool ShouldDisableRegentWeaponAttack => false;
    public override bool ShouldDisableRegentWeaponSFX => false;
}
