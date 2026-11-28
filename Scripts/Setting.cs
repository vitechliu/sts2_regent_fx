using RegentFX.ThirdParty;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;

namespace RegentFX.Scripts;

public static class Setting {
    public const string TeammateEffectsKey = "ShowTeammateEffects";

    public static bool CanShowEffects(Player? owner) =>
        owner != null && (LocalContext.IsMe(owner) || ToggleEnabled(TeammateEffectsKey));


	public static float ExposureThreshold => (float)RitsuLibModConfig.GetRitsuLibSettingDouble("ExposureThreshold");
	public static bool DevTestStartMode => RitsuLibModConfig.GetRitsuLibSettingBool("DevTestStartMode");
	
	public static bool PreloadEffects => RitsuLibModConfig.GetRitsuLibSettingBool("PreloadEffects");
	
	public static bool DisableModSounds => RitsuLibModConfig.GetRitsuLibSettingBool("DisableModSounds") || !Entry.FmodLoaded;

	public static bool ToggleEnabled(string key) {
		var raw = RitsuLibModConfig.GetRitsuLibSettingBool(key);
		return (bool)raw;
	}
}
