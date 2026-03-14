using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using NineSolsAPI;
using NineSolsAPI.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpriteLogger;

[BepInDependency(NineSolsAPICore.PluginGUID)]
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class SpriteLogger : BaseUnityPlugin {
    // https://docs.bepinex.dev/articles/dev_guide/plugin_tutorial/4_configuration.html
    private ConfigEntry<string> filePath = null!;
    private ConfigEntry<KeyboardShortcut> somethingKeyboardShortcut = null!;
    private ConfigEntry<KeyboardShortcut> writeAnimations = null!;

    private Harmony harmony = null!;
    private Dictionary<string, List<string>> animationsSprites = new();
    private HashSet<string> loggedSprites = new();

    private Dictionary<string, LogAnimationEntry> loggedAnimations = new();

    internal class LogAnimationEntry {
        public List<string> sprites = new();
        public HashSet<string> loggedSprites = new();
    }

    private void Awake() {
        Log.Init(Logger);
        RCGLifeCycle.DontDestroyForever(gameObject);

        // Load patches from any class annotated with @HarmonyPatch
        harmony = Harmony.CreateAndPatchAll(typeof(SpriteLogger).Assembly);

        //monsterPath = Config.Bind("General.Log",
        //    "ActorPath",
        //    "Actor/Player",
        //    "Path to the actor to log the sprites of");
        somethingKeyboardShortcut = Config.Bind("General.Log",
            "StartLogging",
            new KeyboardShortcut(KeyCode.S, KeyCode.LeftControl),
            "Shortcut to execute");

        writeAnimations = Config.Bind("General.Log",
            "Log states sprites1",
            new KeyboardShortcut(KeyCode.D, KeyCode.LeftControl),
            "Shortcut to execute");
        filePath = Config.Bind("General.Log", "FilePath", string.Empty, "Path to the file where the logged sprites will be written to");

        // Usage of the modding API is entirely optional.
        // It provides utilities like the KeybindManager, utilities for Instantiating objects including the 
        // NineSols lifecycle hooks, displaying toast messages and preloading objects from other scenes.
        // If you do use the API make sure do have it installed when running your mod, and keep the dependency in the
        // thunderstore.toml.

        KeybindManager.Add(this, LogPlayerSprites, () => somethingKeyboardShortcut.Value);
        KeybindManager.Add(this, WriteSprites, () => writeAnimations.Value);

        Logger.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
    }

    private void WriteSprites() {
        var spritesStrings = loggedAnimations.Select(kv => $"Animation: {kv.Key}\n" + string.Join("\n", kv.Value.sprites)).ToArray();
        File.WriteAllLines(filePath.Value, spritesStrings);
    }

    private MethodInfo resolveHashMethod = typeof(Animator).GetMethod("ResolveHash", BindingFlags.NonPublic | BindingFlags.Instance);

    private void LogPlayerSprites() {
        try {
            Log.Warning("Logging sprites...");
            if (GameCore.IsAvailable()) {
                var spriteRenderer = Player.i.PlayerSprite;
                spriteRenderer.RegisterSpriteChangeCallback(r => {
                    try {
                        Animator animator = Player.i.animator;
                        if (r.sprite != null) {
                            var currentState = (string)resolveHashMethod.Invoke(animator, [animator.GetCurrentAnimatorStateInfo(0).shortNameHash]);
                            if (!loggedAnimations.TryGetValue(currentState, out var logEntry)) {
                                logEntry = loggedAnimations[currentState] = new LogAnimationEntry();
                            }

                            if (logEntry.loggedSprites.Add(r.sprite.name)) {
                                logEntry.sprites.Add(r.sprite.name);
                            }
                        }
                    } catch(Exception ex) {
                        Log.Error($"Error in sprite change callback: {ex}");
                    }
                });
                Log.Warning("Registered sprite change callback");
            }

        } catch(Exception ex) {
            Log.Error($"Error while logging sprites: {ex}");
        }
    }

    private void OnDestroy() {
        // Make sure to clean up resources here to support hot reloading

        harmony.UnpatchSelf();
    }
}