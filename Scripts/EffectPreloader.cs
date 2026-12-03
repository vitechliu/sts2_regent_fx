using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using RegentFX.Scripts.Vfx;
using RegentFX.Scripts.Vfx.Cards;
using RegentFX.Scripts.Vfx.Powers;
using RegentFX.Scripts.Vfx.Reviewed;

namespace RegentFX.Scripts;

internal static class EffectPreloader {
    // Both hooks and their continuations run on the Godot main thread.
    internal static bool Enabled { get; set; }
    private static Task? _preload;

    [HarmonyPatch(typeof(NMainMenu), nameof(NMainMenu._Ready))]
    private static class MainMenuReadyPatch {
        private static void Postfix(NMainMenu __instance) {
            if (Enabled && _preload == null) {
                var timer = __instance.GetTree().CreateTimer(1.5, ignoreTimeScale: true);
                timer.Timeout += StartFromMenu;
            }
        }
    }

    private static async void StartFromMenu() {
        if (_preload != null) return;
        try {
            await GetOrStart();
        } catch (Exception ex) {
            Entry.Logger.Error($"Effect preload failed: {ex.Message}. Will retry on run entry.");
        }
    }

    [HarmonyPatch(typeof(PreloadManager), nameof(PreloadManager.LoadRunAssets))]
    private static class LoadRunAssetsPatch {
        private static bool Prefix(IEnumerable<CharacterModel> __0, ref Task __result) {
            if (!Enabled || _preload?.IsCompletedSuccessfully == true) return true;
            __result = LoadAfterEffects(__0);
            return false;
        }

        private static async Task LoadAfterEffects(IEnumerable<CharacterModel> characters) {
            await GetOrStart();
            // The completed preload lets this call through the prefix to the game's loader.
            await PreloadManager.LoadRunAssets(characters);
        }
    }

    private static Task GetOrStart() {
        if (_preload == null || _preload.IsFaulted) {
            _preload = LoadScenes();
        }
        return _preload;
    }

    private static async Task LoadScenes() {
        var tree = (SceneTree)Engine.GetMainLoop();
        var paths = new HashSet<string> {
            FX.DISTORTION, Blade.Blade1Path, Blade.Blade2Path, Blackhole.VfxScenePath,
            Pillar.VfxScenePath, Pillar.BurstPath, Star.VfxScenePath, StardustVfx.ScenePath
        };
        foreach (var type in CardFX.GetTypes.Concat(PowerFX.GetTypes)) {
            var effect = (FX)Activator.CreateInstance(type)!;
            paths.UnionWith(effect.AssetPaths);
        }

        Entry.Logger.Info($"Preloading {paths.Count} RegentFX scenes");
        foreach (var path in paths) {
            if (Entry.ModSceneCache.ContainsKey(path)) continue;
            var error = ResourceLoader.LoadThreadedRequest(path, nameof(PackedScene));
            if (error != Error.Ok) {
                throw new InvalidOperationException($"Could not request {path}: {error}");
            }
            var status = ResourceLoader.LoadThreadedGetStatus(path);
            while (status == ResourceLoader.ThreadLoadStatus.InProgress) {
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                status = ResourceLoader.LoadThreadedGetStatus(path);
            }
            // Release the request on terminal failure as well, so the path can be retried.
            if (ResourceLoader.LoadThreadedGet(path) is not PackedScene scene) {
                throw new InvalidOperationException($"Could not preload {path}: {status}");
            }
            Entry.ModSceneCache[path] = scene;
        }
        // A missing optional effect must not prevent the game from entering a run.
        foreach (var load in new Func<Task>[] { NeutronOrbit.PreloadAsync, ConvergenceFlight.PreloadAsync }) {
            try {
                await load();
            } catch (Exception ex) {
                Entry.Logger.Warn($"Could not preload {load.Method.DeclaringType?.Name}: {ex.Message}");
            }
        }
        Entry.Logger.Info($"Preloaded all {paths.Count} RegentFX scenes");
    }
}
