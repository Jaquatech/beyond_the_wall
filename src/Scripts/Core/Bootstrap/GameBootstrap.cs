using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.Save;

namespace BeyondTheWall.Core.Bootstrap
{
    /// <summary>
    /// Root scene bootstrapper attached to <c>Scenes/Main.tscn</c>. Logs runtime diagnostics on startup
    /// and executes the automated <c>--self-test</c> verification suite when requested via CLI arguments.
    /// </summary>
    public partial class GameBootstrap : Node3D
    {
        private const string SelfTestFlag = "--self-test";

        /// <inheritdoc />
        public override void _Ready()
        {
            LogStartupDiagnostics();

            if (HasCommandLineFlag(SelfTestFlag))
            {
                RunSelfTest();
            }
        }

        private static void LogStartupDiagnostics()
        {
            Godot.Collections.Dictionary versionInfo = Engine.GetVersionInfo();
            string engineVersion = versionInfo.TryGetValue("string", out Variant versionVariant)
                ? versionVariant.AsString()
                : "unknown";

            string renderer = ProjectSettings.GetSetting("rendering/renderer/rendering_method", "unknown").AsString();
            string physicsEngine = ProjectSettings.GetSetting("physics/3d/physics_engine", "unknown").AsString();
            string gpuAdapter = RenderingServer.GetVideoAdapterName();
            string savePath = SaveManager.Instance?.GetSaveDirectoryPath() ?? "<unavailable>";
            string inputDevice = InputDeviceManager.Instance?.CurrentDevice.ToString() ?? "<unavailable>";

            GD.Print($"[Bootstrap] Beyond the Wall starting | Godot {engineVersion}");
            GD.Print($"[Bootstrap] Renderer: {renderer} | GPU: {gpuAdapter} | Physics: {physicsEngine}");
            GD.Print($"[Bootstrap] Save Directory: {savePath}");
            GD.Print($"[Bootstrap] Active Input Device: {inputDevice}");
        }

        private static bool HasCommandLineFlag(string flag)
        {
            return ContainsFlag(OS.GetCmdlineArgs(), flag)
                || ContainsFlag(OS.GetCmdlineUserArgs(), flag);
        }

        private static bool ContainsFlag(string[] args, string flag)
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, flag, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private void RunSelfTest()
        {
            string tempSaveDir = Path.Combine(
                Path.GetTempPath(),
                "BeyondTheWall_SelfTest_" + Guid.NewGuid().ToString("N"));

            try
            {
                SaveManager saveManager = SaveManager.Instance
                    ?? throw new InvalidOperationException("SaveManager.Instance is null.");
                InputDeviceManager inputManager = InputDeviceManager.Instance
                    ?? throw new InvalidOperationException("InputDeviceManager.Instance is null.");

                saveManager.SetCustomSaveDirectoryForTesting(tempSaveDir);

                VerifyCharacterRoundTrip(saveManager, "AinoTestWarrior", CharacterClassType.Warrior);
                VerifyCharacterRoundTrip(saveManager, "LouhiTestSorcerer", CharacterClassType.Sorcerer);

                if (!InputMap.HasAction("skill_core"))
                {
                    throw new InvalidOperationException("InputMap is missing required action 'skill_core'.");
                }

                string skillCoreGlyph = inputManager.GetPromptGlyph("skill_core");
                if (string.IsNullOrWhiteSpace(skillCoreGlyph))
                {
                    throw new InvalidOperationException("InputDeviceManager returned empty glyph for 'skill_core'.");
                }

                GD.Print($"[SelfTest] Verified skill_core binding glyph: {skillCoreGlyph}");
                GD.Print("[SELF-TEST PASS] All Phase 0 systems verified.");
                GetTree().Quit(0);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[SELF-TEST FAIL] {ex}");
                GetTree().Quit(1);
            }
            finally
            {
                TryDeleteDirectory(tempSaveDir);
            }
        }

        private static void VerifyCharacterRoundTrip(
            SaveManager saveManager,
            string characterName,
            CharacterClassType classType)
        {
            CharacterSaveData created = saveManager.CreateNewCharacter(characterName, classType);
            saveManager.SaveCharacter(created);

            CharacterSaveData? loaded = saveManager.LoadCharacter(created.CharacterId);
            if (loaded is null)
            {
                throw new InvalidOperationException(
                    $"Failed to reload saved {classType} character '{characterName}' ({created.CharacterId}).");
            }

            if (loaded.CharacterId != created.CharacterId ||
                loaded.CharacterName != created.CharacterName ||
                loaded.ClassType != classType)
            {
                throw new InvalidOperationException(
                    $"Round-trip mismatch for {classType} character '{characterName}'.");
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[SelfTest] Failed to clean up temp directory '{path}': {ex.Message}");
            }
        }
    }
}
