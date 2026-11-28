using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using RegentFX.Scripts.Vfx;
using RegentFX.ThirdParty;
using RegentFX.ThirdParty.Audio;

namespace RegentFX.Scripts;

// 必须要加的属性，用于注册Mod。字符串和初始化函数命名一致。
[ModInitializer("Init")]
public class Entry {
    public const string ModId = "RegentFX";

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, LogType.Generic);

    /// <summary>
    /// 星星环绕控制器单例（仅本地玩家）
    /// </summary>
    public static StarRingController? StarRingController { get; set; }

    /// <summary>
    /// 星星特效控制器单例（仅本地玩家）
    /// </summary>
    public static StarEffectController? StarEffectController { get; set; }

    /// <summary>
    /// 超质量体黑洞控制器单例（仅本地玩家、仅当前战斗）
    /// </summary>
    public static SupermassiveController? SupermassiveController { get; set; }

    /// <summary>
    /// Mod 独立的场景缓存，避免被游戏 PreloadManager 的 UnloadAssets 清理
    /// </summary>
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, PackedScene> ModSceneCache = new();

    public const string VERSION = "0.5.3";

    public static bool FmodLoaded = false;
    // 初始化函数
    public static void Init() {
        try {
            // FMOD 资源注册
            // 注册 Bank 和 GUIDs
            FmodLoaded = FmodLite.TryLoadBankAndGuidMappings("res://RegentFX/banks/RegentFx.bank",
                "res://RegentFX/banks/GUIDs.txt");
            if (!FmodLoaded) {
                Logger.Warn("Fmod加载失败，可能是移动端，回退到默认音效");
            }
            var harmony = new Harmony("sts2.vitech.regentFx");
            harmony.PatchAll();
            // 使得tscn可以加载自定义脚本
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(Entry).Assembly);
            RitsuLibModConfig.SetDefaults();
            
            EffectPreloader.Enabled = Setting.PreloadEffects;
            if (!EffectPreloader.Enabled) Log.Warn("[RegentFX]Skipping effect scene preloading, may cause lagging.");
            Log.Info($"RegentFX Omnistar {VERSION} Load Complete![万象辉星]加载成功!");
        }
        catch (System.Exception ex) {
            Logger.Error($"RegentFX initialized failed! 错误详情: {ex.Message}");
        }
    }
}
