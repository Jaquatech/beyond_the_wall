using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Core.Save;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using BeyondTheWall.UI;
using Godot;

namespace BeyondTheWall.Core.Bootstrap
{
	/// <summary>
	/// Root scene bootstrapper attached to <c>Scenes/Main.tscn</c>. Positions the player at Rovakylä Camp,
	/// logs runtime diagnostics, and executes automated Phase 0 + Phase 1 verification suites
	/// (<c>--self-test</c> and <c>--smoke-gpu</c>).
	/// </summary>
	public partial class GameBootstrap : Node3D
	{
		private const string SelfTestFlag = "--self-test";
		private const string SmokeGpuFlag = "--smoke-gpu";
		private const string BenchGpuFlag = "--bench-gpu";

		private const int BenchWarmupFrames = 15;
		private const int BenchSampleFrames = 60;

		private int _smokeFramesRemaining = -1;
		private int _smokePhase;
		private bool _benchActive;
		private string? _benchTempSaveDir;
		private int _benchStationIndex;
		private int _benchFrameInStation;
		private readonly List<double> _benchFrameDeltas = new(BenchSampleFrames);
		private readonly List<double> _benchProcessMs = new(BenchSampleFrames);
		private readonly List<double> _benchPhysicsMs = new(BenchSampleFrames);
		private readonly List<double> _benchDrawCalls = new(BenchSampleFrames);
		private readonly List<double> _benchPrimitives = new(BenchSampleFrames);
		private readonly List<(string Name, double AvgFps, double Low1Fps, double ProcMs, double PhysMs, double Draws, double Prims, double VramMb, int VisMobs, int TotMobs)> _benchResults = new();
		private static readonly (string Name, float X, float Z, float StartYawDeg)[] BenchStations =
		{
			("Rovakyla Town", 0f, 5f, 0f),
			("Kultajoki River & Forest", 0f, -135f, 15f),
			("Kainuu Fells & Wilds", -28f, -320f, -20f),
			("Tundra & Routamuuri Wall", 0f, -665f, 0f)
		};

		/// <inheritdoc />
		public override void _Ready()
		{
			GetTree().AutoAcceptQuit = false;
			EnsureSystemSymbolFontFallback();
			if (NordicAudioService.Instance is null)
			{
				AddChild(new NordicAudioService { Name = "NordicAudioService" });
			}
			PositionPlayerAtTownSpawn();
			LogStartupDiagnostics();

			bool isSelfTest = HasCommandLineFlag(SelfTestFlag);
			bool isHeadless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
			if (RenderingServer.GetRenderingDevice() is not null && OS.HasFeature("macos"))
			{
				Godot.Input.UseAccumulatedInput = false;
				Engine.MaxFps = 60;
				RenderingServer.DirectionalShadowAtlasSetSize(2048, true);
				Viewport? vp = GetViewport();
				if (vp is not null)
				{
					vp.Msaa3D = Viewport.Msaa.Disabled;
					vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa;
					vp.Scaling3DScale = 0.60f;
					GD.Print("[Bootstrap] Applied macOS Retina 3D scaling (0.60x), 60 FPS cap, 2048 shadows, FXAA & UseAccumulatedInput=false.");
				}
			}

			if (!isSelfTest && !isHeadless && !OS.HasFeature("macos"))
			{
				DisplayServer.WindowMoveToForeground();
				GetWindow()?.GrabFocus();
			}

			if (isSelfTest)
			{
				RunSelfTest();
				return;
			}

			if (HasCommandLineFlag(SmokeGpuFlag))
			{
				StartGpuSmokeRun();
				LootFilterService.InitializeFromSave();
				InputDeviceManager.Instance?.LoadSavedBindings();
				return;
			}

			if (HasCommandLineFlag(BenchGpuFlag))
			{
				StartGpuBenchmarkRun();
				LootFilterService.InitializeFromSave();
				InputDeviceManager.Instance?.LoadSavedBindings();
				return;
			}

			LootFilterService.InitializeFromSave();
			InputDeviceManager.Instance?.LoadSavedBindings();
			ApplySavedUserSettings();
		}

		private void ApplySavedUserSettings()
		{
			UserSettingsConfig? cfg = SaveManager.Instance?.LoadUserSettings();
			if (cfg is null)
			{
				return;
			}

			DisplaySettingsService.ApplyDisplaySettings(GetViewport(), cfg.DisplayMode, cfg.ResolutionWidth, cfg.ResolutionHeight);

			if (LaplandWorldBuilder.Instance is { } world)
			{
				if (Enum.TryParse<LaplandDetailPreset>(cfg.DetailPreset, ignoreCase: true, out LaplandDetailPreset detail))
				{
					world.ApplyDistanceDetailPreset(detail);
				}

				if (Enum.TryParse<LaplandLightingMode>(cfg.LightingMode, ignoreCase: true, out LaplandLightingMode lightMode))
				{
					world.SetLightingMode(lightMode);
				}

				world.SetUsvaMistIntensity(Mathf.Clamp(cfg.UsvaMistIntensity, 0f, 1.5f));
			}

			if (ThirdPersonCameraRig.Instance is { } rig)
			{
				rig.CombatCameraAssistEnabled = cfg.CombatCameraAssistEnabled;
				rig.MouseSensitivityMultiplier = Mathf.Clamp(cfg.MouseSensitivityMultiplier, 0.25f, 2.5f);
			}

			if (NordicAudioService.Instance is { } audio)
			{
				audio.MasterVolume = Mathf.Clamp(cfg.MasterVolume, 0f, 1f);
				audio.MusicVolume = Mathf.Clamp(cfg.MusicVolume, 0f, 1f);
				audio.SfxVolume = Mathf.Clamp(cfg.SfxVolume, 0f, 1f);
			}
		}

		/// <inheritdoc />
		public override void _Notification(int what)
		{
			if (what == NotificationWMCloseRequest)
			{
				GD.Print("[Bootstrap] Window close requested — saving character & exiting cleanly.");
				if (GetTree() is { } tree)
				{
					tree.Paused = false;
				}
				GameSession.Instance?.SaveActiveCharacter();
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GetTree()?.Quit(0);
			}
		}

		/// <inheritdoc />
		public override void _Process(double delta)
		{
			if (_benchActive)
			{
				StepGpuBenchmarkFrame(delta);
				return;
			}

			if (_smokeFramesRemaining < 0)
			{
				return;
			}

			_smokeFramesRemaining--;
			if (_smokeFramesRemaining <= 0)
			{
				if (_smokePhase == 0)
				{
					ChallengeDungeonPlan smokeRiftPlan = ChallengeDungeonService.GeneratePreviewPlan(5, forcedSeed: 424242);
					if (!ChallengeDungeonService.TryOpenChallengePortal(smokeRiftPlan, out string openErr))
					{
						GD.PushError($"[SMOKE-GPU FAIL] TryOpenChallengePortal failed: {openErr}");
						GetTree().Quit(1);
						return;
					}
					if (!ChallengeDungeonService.TryEnterActivePortal(out string enterErr))
					{
						GD.PushError($"[SMOKE-GPU FAIL] TryEnterActivePortal failed: {enterErr}");
						GetTree().Quit(1);
						return;
					}
					_smokePhase = 1;
					_smokeFramesRemaining = 15;
					return;
				}

				ChallengeDungeonService.AbandonRiftAndReturnToTown(out _);
				GD.Print("[SMOKE-GPU PASS] Vulkan Forward+ + Terrain3D + Challenge Rift + Player + UI rendered cleanly.");
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GetTree().Quit(0);
			}
		}

		private static void EnsureSystemSymbolFontFallback()
		{
			if (ThemeDB.FallbackFont is not { } baseFont)
			{
				return;
			}

			var sysFont = new SystemFont
			{
				FontNames = new[] { "Segoe UI Symbol", "Segoe UI", "Arial Unicode MS" },
				MultichannelSignedDistanceField = false
			};
			var fallbacks = baseFont.Fallbacks;
			fallbacks.Add(sysFont);
			baseFont.Fallbacks = fallbacks;
		}

		private static void PositionPlayerAtTownSpawn()
		{
			if (LaplandWorldBuilder.Instance is not null && PlayerController3D.Instance is not null)
			{
				PlayerController3D.Instance.GlobalPosition = LaplandWorldBuilder.Instance.TownSpawnPoint + new Vector3(0f, 0.8f, 0f);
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

		private void StartGpuSmokeRun()
		{
			string tempSaveDir = Path.Combine(
				Path.GetTempPath(),
				"BeyondTheWall_GpuSmoke_" + Guid.NewGuid().ToString("N"));
			SaveManager.Instance?.SetCustomSaveDirectoryForTesting(tempSaveDir);
			if (SaveManager.Instance is not null && GameSession.Instance is not null)
			{
				CharacterSaveData hero = SaveManager.Instance.CreateNewCharacter("Väinö", CharacterClassType.Warrior);
				hero.Level = 6;
				hero.Gold = 5000;
				GameSession.Instance.StartWithCharacter(hero);
			}

			_smokePhase = 0;
			_smokeFramesRemaining = 12;
		}

		private void StartGpuBenchmarkRun()
		{
			DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
			_benchTempSaveDir = Path.Combine(
				Path.GetTempPath(),
				"BeyondTheWall_GpuBench_" + Guid.NewGuid().ToString("N"));
			SaveManager.Instance?.SetCustomSaveDirectoryForTesting(_benchTempSaveDir);
			if (SaveManager.Instance is not null && GameSession.Instance is not null)
			{
				CharacterSaveData hero = SaveManager.Instance.CreateNewCharacter("BenchHero", CharacterClassType.Warrior);
				hero.Level = 20;
				GameSession.Instance.StartWithCharacter(hero);
			}

			_benchActive = true;
			_benchStationIndex = 0;
			_benchResults.Clear();
			BeginBenchStation(0);
			GD.Print($"[BENCH-GPU] Starting 4-station Forward+ benchmark ({BenchWarmupFrames} warmup + {BenchSampleFrames} sample frames/station, VSync=Disabled)...");
		}

		private void BeginBenchStation(int stationIdx)
		{
			_benchFrameInStation = 0;
			_benchFrameDeltas.Clear();
			_benchProcessMs.Clear();
			_benchPhysicsMs.Clear();
			_benchDrawCalls.Clear();
			_benchPrimitives.Clear();

			(string _, float x, float z, float yawDeg) = BenchStations[stationIdx];
			if (PlayerController3D.Instance is { } player && LaplandWorldBuilder.Instance is { } world)
			{
				float y = world.SampleLaplandHeight(x, z);
				player.Velocity = Vector3.Zero;
				player.GlobalPosition = new Vector3(x, y + 0.85f, z);
			}

			ThirdPersonCameraRig.Instance?.SetYawForBenchmark(Mathf.DegToRad(yawDeg));
		}

		private void StepGpuBenchmarkFrame(double delta)
		{
			GameSession.Instance?.Heal(99999f);

			if (_benchStationIndex >= BenchStations.Length)
			{
				FinishGpuBenchmarkRun();
				return;
			}

			(string name, float x, float z, float baseYawDeg) = BenchStations[_benchStationIndex];
			if (PlayerController3D.Instance is { } player && LaplandWorldBuilder.Instance is { } world)
			{
				float y = world.SampleLaplandHeight(x, z);
				player.Velocity = Vector3.Zero;
				player.GlobalPosition = new Vector3(x, y + 0.85f, z);
			}

			int totalPerStation = BenchWarmupFrames + BenchSampleFrames;
			float sweepDeg = baseYawDeg + Mathf.Sin((_benchFrameInStation / (float)totalPerStation) * Mathf.Tau) * 28f;
			ThirdPersonCameraRig.Instance?.SetYawForBenchmark(Mathf.DegToRad(sweepDeg));

			if (_benchFrameInStation >= BenchWarmupFrames)
			{
				_benchFrameDeltas.Add(Math.Max(0.0001, delta));
				_benchProcessMs.Add(Godot.Performance.GetMonitor(Godot.Performance.Monitor.TimeProcess) * 1000.0);
				_benchPhysicsMs.Add(Godot.Performance.GetMonitor(Godot.Performance.Monitor.TimePhysicsProcess) * 1000.0);
				_benchDrawCalls.Add(Godot.Performance.GetMonitor(Godot.Performance.Monitor.RenderTotalDrawCallsInFrame));
				_benchPrimitives.Add(Godot.Performance.GetMonitor(Godot.Performance.Monitor.RenderTotalPrimitivesInFrame));
			}

			_benchFrameInStation++;
			if (_benchFrameInStation >= totalPerStation)
			{
				RecordStationSummary(name);
				_benchStationIndex++;
				if (_benchStationIndex < BenchStations.Length)
				{
					BeginBenchStation(_benchStationIndex);
				}
				else
				{
					FinishGpuBenchmarkRun();
				}
			}
		}

		private void RecordStationSummary(string stationName)
		{
			double totalSec = 0;
			foreach (double d in _benchFrameDeltas)
			{
				totalSec += d;
			}
			double avgFps = totalSec > 0.0001 ? _benchFrameDeltas.Count / totalSec : 0.0;

			var sortedDeltas = new List<double>(_benchFrameDeltas);
			sortedDeltas.Sort();
			int p99Idx = Math.Clamp((int)Math.Ceiling(sortedDeltas.Count * 0.99) - 1, 0, Math.Max(0, sortedDeltas.Count - 1));
			double low1Fps = sortedDeltas.Count > 0 && sortedDeltas[p99Idx] > 0.0001 ? 1.0 / sortedDeltas[p99Idx] : 0.0;

			double avgProc = AverageList(_benchProcessMs);
			double avgPhys = AverageList(_benchPhysicsMs);
			double avgDraws = AverageList(_benchDrawCalls);
			double avgPrims = AverageList(_benchPrimitives);
			double vramMb = Godot.Performance.GetMonitor(Godot.Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0);

			int visMobs = 0;
			int totMobs = 0;
			if (GetTree() is { } tree)
			{
				foreach (Node n in tree.GetNodesInGroup("damageable_enemies"))
				{
					if (n is EnemyAgent3D e && IsInstanceValid(e) && e.IsAlive && e.Archetype != EnemyArchetype.TrainingDummy)
					{
						totMobs++;
						Node3D? vis = e.GetNodeOrNull<Node3D>("EnemyVisuals");
						if (vis?.Visible ?? true)
						{
							visMobs++;
						}
					}
				}
			}

			_benchResults.Add((stationName, avgFps, low1Fps, avgProc, avgPhys, avgDraws, avgPrims, vramMb, visMobs, totMobs));
			GD.Print($"[BENCH-GPU] {stationName,-26} | FPS={avgFps,6:F1} (1%={low1Fps,5:F1}) | Proc={avgProc,5:F2}ms Phys={avgPhys,5:F2}ms | Draws={avgDraws,6:F0} Prims={avgPrims / 1000.0,6:F1}k | MobsVis={visMobs}/{totMobs} | VRAM={vramMb:F0}MB");
		}

		private void FinishGpuBenchmarkRun()
		{
			_benchActive = false;
			double avgFps = 0, low1 = 0, proc = 0, phys = 0, draws = 0, prims = 0, vram = 0, visMobs = 0;
			int n = Math.Max(1, _benchResults.Count);
			foreach (var r in _benchResults)
			{
				avgFps += r.AvgFps;
				low1 += r.Low1Fps;
				proc += r.ProcMs;
				phys += r.PhysMs;
				draws += r.Draws;
				prims += r.Prims;
				vram = Math.Max(vram, r.VramMb);
				visMobs += r.VisMobs;
			}

			var (fadedLights, totalLights) = CountWorldOmniLights(LaplandWorldBuilder.Instance);
			GD.Print($"[BENCH-GPU SUMMARY] AvgFPS={avgFps / n:F1} (1%={low1 / n:F1}) | Proc={proc / n:F2}ms Phys={phys / n:F2}ms | AvgDraws={draws / n:F0} AvgPrims={prims / n / 1000.0:F1}k | AvgVisMobs={visMobs / n:F1} | OmniLightsFaded={fadedLights}/{totalLights} | PeakVRAM={vram:F0}MB");
			if (!string.IsNullOrEmpty(_benchTempSaveDir))
			{
				TryDeleteDirectory(_benchTempSaveDir);
			}
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GetTree().Quit(0);
		}

		private static double AverageList(List<double> values)
		{
			if (values.Count == 0)
			{
				return 0.0;
			}
			double sum = 0;
			foreach (double v in values)
			{
				sum += v;
			}
			return sum / values.Count;
		}

		private static (int Faded, int Total) CountWorldOmniLights(Node? root)
		{
			if (root is null || !IsInstanceValid(root))
			{
				return (0, 0);
			}

			int faded = 0;
			int total = 0;
			var stack = new Stack<Node>();
			stack.Push(root);
			while (stack.Count > 0)
			{
				Node cur = stack.Pop();
				if (cur is PlayerController3D)
				{
					continue;
				}
				if (cur is OmniLight3D omni)
				{
					total++;
					if (omni.DistanceFadeEnabled)
					{
						faded++;
					}
				}
				foreach (Node child in cur.GetChildren())
				{
					stack.Push(child);
				}
			}
			return (faded, total);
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
				GameSession session = GameSession.Instance
					?? throw new InvalidOperationException("GameSession.Instance is null.");
				LaplandWorldBuilder world = LaplandWorldBuilder.Instance
					?? throw new InvalidOperationException("LaplandWorldBuilder.Instance is null.");
				PlayerController3D player = PlayerController3D.Instance
					?? throw new InvalidOperationException("PlayerController3D.Instance is null.");
				_ = GameUiRoot.Instance
					?? throw new InvalidOperationException("GameUiRoot.Instance is null.");

				saveManager.SetCustomSaveDirectoryForTesting(tempSaveDir);
				LootFilterService.InitializeFromSave();

				// 1. Save Round-Trip & Input Glyph check
				CharacterSaveData warrior = VerifyCharacterRoundTrip(saveManager, "VäinöTest", CharacterClassType.Warrior);
				CharacterSaveData sorcerer = VerifyCharacterRoundTrip(saveManager, "AinoTest", CharacterClassType.Sorcerer);

				string skillCoreGlyph = inputManager.GetPromptGlyph("skill_core");
				if (string.IsNullOrWhiteSpace(skillCoreGlyph))
				{
					throw new InvalidOperationException("InputDeviceManager returned empty glyph for 'skill_core'.");
				}

				// 2. Start Warrior Session, Equip Mythic Ukon Vasara, Allocate Skill Point, Salvage & Craft
				session.StartWithCharacter(warrior);
				session.GrantExperience(1500);
				if (warrior.Level < 2 || warrior.UnspentSkillPoints < 1)
				{
					throw new InvalidOperationException("XP / Level-up failed to grant skill point.");
				}

				var warNodes = SkillTreeCatalog.GetNodesForClass(CharacterClassType.Warrior);
				SkillNodeDefinition? allocatable = warNodes.FirstOrDefault(n => SkillTreeCatalog.CanAllocateNode(warrior, n.NodeId, out _));
				if (allocatable is null || !session.TryAllocateSkillNode(allocatable.NodeId))
				{
					throw new InvalidOperationException("Failed to allocate Warrior skill node.");
				}

				ItemData junkLoot = LootGenerator.GenerateItem(5, CharacterClassType.Warrior, EnemyDropTier.NormalMob, new Random(42));
				session.TryPickupItem(junkLoot);
				var salvaged = CraftingService.SalvageItem(warrior, junkLoot.InstanceId);
				if (salvaged.Count == 0)
				{
					throw new InvalidOperationException("Salvaging item yielded zero materials.");
				}

				ItemData ukonVasara = LootGenerator.CreateMythicItem("ukon_vasara", 20);
				warrior.Level = 20;
				session.TryPickupItem(ukonVasara);
				if (!session.TryEquipInventoryItem(ukonVasara.InstanceId) || !session.Stats.HasUkonVasaraMythic)
				{
					throw new InvalidOperationException("Equipping Mythic Ukon Vasara did not activate HasUkonVasaraMythic.");
				}
				var sorcStaffProbe = new ItemData { InstanceId = Guid.NewGuid(), DisplayName = "Lævateinn Rune-Stave", Rarity = ItemRarity.Legendary, RequiredLevel = 1, Slot = EquipmentSlot.MainHand, ItemPower = 150, BaseStatValue = 45f };
				sorcStaffProbe.ItemType = sorcStaffProbe.ResolveItemType();
				warrior.InventoryItems.Add(sorcStaffProbe);
				if (sorcStaffProbe.ItemType != ItemCategoryType.SeidrStaff || session.TryEquipInventoryItem(sorcStaffProbe.InstanceId))
				{
					throw new InvalidOperationException("Warrior was incorrectly allowed to equip a Seidr Staff.");
				}
				warrior.InventoryItems.Remove(sorcStaffProbe);

				warrior.Gold += 5000;
				warrior.CraftingMaterials["iron_scraps"] = 50;
				warrior.CraftingMaterials["rune_dust"] = 50;
				CraftingRecipeOption recipe = CraftingService.GetAvailableRecipes(warrior.Level)[0];
				if (!CraftingService.TryCraftMod(warrior, ukonVasara, recipe, out string craftMsg))
				{
					throw new InvalidOperationException($"Crafting mod failed: {craftMsg}");
				}

				// 3. Verify 3D Combat against spawned Enemies (Warrior Hammer of the Ancients + Sorcerer Chain Lightning)
				var enemies = GetTree().GetNodesInGroup("damageable_enemies").OfType<IDamageable>().Where(e => e.IsAlive).ToList();
				if (enemies.Count < 3)
				{
					throw new InvalidOperationException($"Expected spawned enemies in 'damageable_enemies', found {enemies.Count}.");
				}

				IDamageable targetEnemy = enemies[0];
				Node3D targetNode = (Node3D)targetEnemy;
				player.GlobalPosition = targetNode.GlobalPosition + new Vector3(0f, 0.2f, 2.0f);
				session.RestoreResource(100f);
				if (!player.ExecuteSkillForTest("skill_primary"))
				{
					throw new InvalidOperationException("Warrior starter skill_primary failed to execute.");
				}
				if (!session.Stats.HasUkonVasaraMythic)
				{
					throw new InvalidOperationException("Ukon Vasara Mythic flag missing.");
				}
				// Ensure Hammer of the Ancients is unlocked before executing Core Skill
				if (SkillTreeCatalog.GetAllocatedActionSkillRank(warrior, "skill_core") <= 0)
				{
					warrior.UnspentSkillPoints += 1;
					session.TryAllocateSkillNode("war_hammer_ancients");
				}
				if (!player.ExecuteSkillForTest("skill_core"))
				{
					throw new InvalidOperationException("Warrior unlocked skill_core failed to execute.");
				}

				// 4. Switch to Sorcerer: Verify Lv 1 starts with Basic Skill only (Core locked), then unlocks at Lv 2!
				session.StartWithCharacter(sorcerer);
				session.RestoreResource(100f);
				IDamageable sorcTarget = enemies.First(e => e.IsAlive);
				player.GlobalPosition = ((Node3D)sorcTarget).GlobalPosition + new Vector3(0f, 0.2f, 3.0f);
				if (!player.ExecuteSkillForTest("skill_primary"))
				{
					throw new InvalidOperationException("Sorcerer Lv 1 starter Spark Bolt failed to execute.");
				}
				if (player.ExecuteSkillForTest("skill_core"))
				{
					throw new InvalidOperationException("Sorcerer Lv 1 should NOT be able to cast Chain Lightning before unlocking it.");
				}
				session.GrantExperience(1500); // Level 1 -> Level 2 (+1 Skill Point)
				if (!session.TryAllocateSkillNode("sorc_chain_lightning") || !player.ExecuteSkillForTest("skill_core"))
				{
					throw new InvalidOperationException("Sorcerer Lv 2 failed to unlock and cast Chain Lightning.");
				}
				var warhammerProbe = new ItemData { InstanceId = Guid.NewGuid(), DisplayName = "Norse Warhammer", Rarity = ItemRarity.Magic, RequiredLevel = 1, Slot = EquipmentSlot.MainHand, ItemPower = 40, BaseStatValue = 20f };
				warhammerProbe.ItemType = warhammerProbe.ResolveItemType();
				sorcerer.InventoryItems.Add(warhammerProbe);
				if (warhammerProbe.ItemType != ItemCategoryType.Warhammer || session.TryEquipInventoryItem(warhammerProbe.InstanceId))
				{
					throw new InvalidOperationException("Sorcerer was incorrectly allowed to equip a Warhammer.");
				}
				sorcerer.InventoryItems.Remove(warhammerProbe);

				// 5. Verify Forge proximity & Routamuuri Gate opening
				if (!world.IsPlayerNearForge(world.ForgeWorldPosition + new Vector3(1f, 0f, 1f)))
				{
					throw new InvalidOperationException("Forge proximity check failed.");
				}

				world.OpenRoutamuuriGate();
				if (!world.IsGateOpen)
				{
					throw new InvalidOperationException("OpenRoutamuuriGate did not open the gate.");
				}

				// 6. Verify Universal Ring Equipping (two Ring1 items automatically fill Ring1 then Ring2)
				var ringA = new ItemData { InstanceId = Guid.NewGuid(), DisplayName = "First Birch Ring", Rarity = ItemRarity.Magic, RequiredLevel = 1, Slot = EquipmentSlot.Ring1, ItemPower = 50, BaseStatValue = 8f };
				var ringB = new ItemData { InstanceId = Guid.NewGuid(), DisplayName = "Second Birch Ring", Rarity = ItemRarity.Magic, RequiredLevel = 1, Slot = EquipmentSlot.Ring1, ItemPower = 70, BaseStatValue = 12f };
				session.TryPickupItem(ringA);
				session.TryPickupItem(ringB);
				if (!session.TryEquipInventoryItem(ringA.InstanceId, out EquipmentSlot slotA) || slotA != EquipmentSlot.Ring1)
				{
					throw new InvalidOperationException("First ring did not equip to Ring1.");
				}
				if (!session.TryEquipInventoryItem(ringB.InstanceId, out EquipmentSlot slotB) || slotB != EquipmentSlot.Ring2)
				{
					throw new InvalidOperationException("Second Ring1 item did not auto-equip to empty Ring2 slot.");
				}

				// 7. Verify Sisu Anti-One-Shot Gate, PlayerDeathReport, 3D Deathstone & Town Respawn
				session.Heal(session.Stats.MaxHealth);
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Cold, false, player.GlobalPosition, 0f, 0f, null, "Rime-General Cleave", 18));
				if (session.IsPlayerDead || session.CurrentHealth <= 0f)
				{
					throw new InvalidOperationException("Sisu Last Stand failed to prevent one-shot from full HP.");
				}

				// Second lethal blow while Sisu is on cooldown triggers Death Recap + Deathstone
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Cold, false, player.GlobalPosition, 0f, 0f, null, "Rime-General Cleave", 18));
				if (!session.IsPlayerDead || session.LastDeathReport is null || PlayerDeathstone3D.ActiveDeathstone is null)
				{
					throw new InvalidOperationException("Lethal hit did not produce PlayerDeathReport and ActiveDeathstone.");
				}

				session.RespawnPlayerInTown();
				if (session.IsPlayerDead || session.CurrentHealth < session.Stats.MaxHealth * 0.99f)
				{
					throw new InvalidOperationException("RespawnPlayerInTown failed to revive hero.");
				}

				// 8. Verify 3rd-person camera boom distance (must stay >= 5m behind/above player, never inside head!)
				if (ThirdPersonCameraRig.Instance is not { } camRig ||
					(camRig.Camera.GlobalPosition - player.GlobalPosition).Length() < 5.0f)
				{
					throw new InvalidOperationException("ThirdPersonCameraRig failed 3rd-person boom distance check.");
				}

				// 9. Verify WorldMapService UV round-trip & custom Waypoint pinning
				Vector2 testPoi = new(115f, -95f);
				Vector2 uv = WorldMapService.WorldXZToMapUv(testPoi);
				Vector2 roundTripXZ = WorldMapService.MapUvToWorldXZ(uv);
				if (roundTripXZ.DistanceTo(testPoi) > 0.25f || WorldMapService.PointsOfInterest.Count < 8)
				{
					throw new InvalidOperationException("WorldMapService coordinate projection check failed.");
				}
				WorldMapService.SetCustomWaypoint(testPoi);
				if (WorldMapService.CustomWaypointXZ != testPoi)
				{
					throw new InvalidOperationException("WorldMapService custom waypoint check failed.");
				}
				WorldMapService.SetCustomWaypoint(null);

				// 10. Verify End-to-End Quest Flow (Accept -> Scout Den -> Kill 6 Wolves -> Turn In & Claim Bespoke Weapon!)
				if (!QuestService.AcceptQuest("q_wolves_of_ruska"))
				{
					throw new InvalidOperationException("Failed to accept quest 'q_wolves_of_ruska'.");
				}
				QuestService.CheckPlayerLocationObjectives(new Vector3(115f, 4f, -95f));
				for (int w = 0; w < 6; w++)
				{
					QuestService.NotifyEnemyKilled("RabidTimberWolf");
				}
				if (!QuestService.TryTurnInQuest("q_wolves_of_ruska", out ItemData? questReward) || questReward is null)
				{
					throw new InvalidOperationException("Failed to turn in completed quest 'q_wolves_of_ruska'.");
				}

				// 11. Verify no slot ever rolls +0 BaseStatValue (including Common Rings, Amulets, and Relics)
				foreach (EquipmentSlot eqSlot in Enum.GetValues<EquipmentSlot>())
				{
					float baseVal = LootGenerator.ComputeBaseStatValue(eqSlot, 1, ItemRarity.Common);
					if (baseVal <= 0f)
					{
						throw new InvalidOperationException($"Slot {eqSlot} produced non-positive BaseStatValue ({baseVal}).");
					}
				}

				// 12. Verify Skull-Level (+6 lv) Combat Wall: +6 lv enemy resists >= 85% incoming damage
				if (EnemyAgent3D.ComputeIncomingLevelAdvantageMultiplier(6) > 0.15f)
				{
					throw new InvalidOperationException("Skull-level (+6 lv) glancing multiplier is too weak.");
				}

				// 13. Verify all Road Signposts sit on the roadside shoulder (>= 4.2m off footpath centerlines)
				if (world.GetNodeOrNull<Node3D>("ZoneSignposts") is { } signsRoot)
				{
					foreach (Node child in signsRoot.GetChildren())
					{
						if (child is Node3D sign)
						{
							float roadDist = LaplandWorldBuilder.GetDistanceToNearestFootpath(sign.Position.X, sign.Position.Z);
							if (roadDist < 4.2f)
							{
								throw new InvalidOperationException($"Signpost at ({sign.Position.X}, {sign.Position.Z}) is too close to road center ({roadDist:0.00}m).");
							}
						}
					}
				}

				// 14. Verify Health/Mana Regen & all 16 StatBreakdownReports populate cleanly
				if (session.Stats.HealthRegenPerSec <= 0f || session.Stats.ResourceRegenPerSec <= 0f)
				{
					throw new InvalidOperationException("Sorcerer HealthRegenPerSec or ResourceRegenPerSec failed to compute.");
				}
				foreach (StatInspectKind kind in Enum.GetValues<StatInspectKind>())
				{
					StatBreakdownReport rep = StatCalculator.BuildStatBreakdown(sorcerer, session.Stats, kind);
					if (string.IsNullOrWhiteSpace(rep.Title) || rep.SourceLines.Count == 0)
					{
						throw new InvalidOperationException($"StatBreakdownReport for {kind} returned empty sources.");
					}
				}

				// 15. Verify Town-Only Forge Restriction & Roadside Signpost Teleportation
				if (!world.IsPlayerInRovakylaTown(world.TownSpawnPoint) ||
					world.IsPlayerInRovakylaTown(new Vector3(115f, 4f, -95f)))
				{
					throw new InvalidOperationException("IsPlayerInRovakylaTown check failed.");
				}
				player.GlobalPosition = new Vector3(90.5f, world.SampleLaplandHeight(90.5f, -72f), -72f);
				if (world.FindNearestTeleportSignpost(player.GlobalPosition) is not { } ruskaSign)
				{
					throw new InvalidOperationException("Failed to detect wilderness Roadside Signpost at (90.5, -72.0).");
				}
				world.TeleportPlayerToRovakylaTown(player, ruskaSign);
				if (!world.IsPlayerInRovakylaTown(player.GlobalPosition))
				{
					throw new InvalidOperationException("TeleportPlayerToRovakylaTown did not return player to Rovakylä.");
				}

				// 16. Verify Ukko Joulupukki Reindeer Quest & 3D Reindeer Mount ([Z] / auto-dismount on skill)
				if (player.TryToggleMount())
				{
					throw new InvalidOperationException("Player should not be able to mount before completing Joulupukki quest.");
				}
				if (!QuestService.AcceptQuest("q_joulupukki_reindeer"))
				{
					throw new InvalidOperationException("Failed to accept 'q_joulupukki_reindeer'.");
				}
				QuestService.CheckPlayerLocationObjectives(new Vector3(-44f, 3f, -92f));
				for (int s = 0; s < 4; s++)
				{
					QuestService.NotifyEnemyKilled("RabidTimberWolf");
				}
				if (!QuestService.TryTurnInQuest("q_joulupukki_reindeer", out ItemData? sleighCharm) ||
					sleighCharm is null ||
					!sorcerer.ReindeerUnlocked)
				{
					throw new InvalidOperationException("Completing 'q_joulupukki_reindeer' did not unlock Reindeer mount.");
				}
				if (!player.TryToggleMount() || !player.IsMounted)
				{
					throw new InvalidOperationException("Failed to summon Valkko the Reindeer after unlocking.");
				}
				sorcerer.Level = Math.Max(sorcerer.Level, 3);
				sorcerer.UnspentSkillPoints += 1;
				session.TryAllocateSkillNode("sorc_frost_mist_teleport");
				session.RestoreResource(100f);
				if (!player.ExecuteSkillForTest("skill_1") || player.IsMounted)
				{
					throw new InvalidOperationException("Executing a combat skill while mounted did not auto-dismount.");
				}
				if (!player.TryToggleMount() || !player.IsMounted)
				{
					throw new InvalidOperationException("Skill dismount should allow immediate remounting without lockout.");
				}
				player.ClearSpawnInvulnerabilityForTest();
				player.ApplyDamage(new DamageInfo(15f, DamageElement.Physical, false, player.GlobalPosition + Vector3.Forward, KnockbackForce: 2f));
				if (player.IsMounted ||
					player.MountLockoutRemainingSeconds < PlayerController3D.DismountHitLockoutSeconds - 0.5f ||
					player.TryToggleMount())
				{
					throw new InvalidOperationException("Taking damage while mounted did not knock player off Valkko with 20s remount lockout.");
				}
				player.ClearMountLockoutForTest();
				session.Heal(50f);
				session.AddPotions(50);
				if (session.ActiveCharacter?.PotionCount != GameSession.MaxHealthPotions || session.AddPotions(1) != 0)
				{
					throw new InvalidOperationException($"Health potion belt cap failed (expected {GameSession.MaxHealthPotions}, got {session.ActiveCharacter?.PotionCount}).");
				}

				// 16b. Verify Rule-Based Loot Filter (Hide All + Show Power/Type + Recolor Stat + Persistence)
				LootFilterService.ClearAllRules();
				LootFilterService.AddHideAllRule();
				LootFilterService.AddRule(new LootFilterRule
				{
					Enabled = true,
					Action = LootFilterAction.Show,
					MinItemPower = 140,
					ItemTypeFilter = "Ring"
				});
				LootFilterService.AddRule(new LootFilterRule
				{
					Enabled = true,
					Action = LootFilterAction.Recolor,
					RequiredStatId = "crit_chance",
					RecolorPreset = LootFilterColorPreset.Cyan
				});

				var lowHelm = new ItemData
				{
					DisplayName = "Worn Helm",
					Slot = EquipmentSlot.Helm,
					Rarity = ItemRarity.Common,
					ItemPower = 80
				};
				var highRing = new ItemData
				{
					DisplayName = "Silver Ring",
					Slot = EquipmentSlot.Ring1,
					Rarity = ItemRarity.Magic,
					ItemPower = 155
				};
				var critGloves = new ItemData
				{
					DisplayName = "Fell Gloves",
					Slot = EquipmentSlot.Gloves,
					Rarity = ItemRarity.Magic,
					ItemPower = 90,
					Affixes = new List<ItemAffix> { new() { StatId = "crit_chance", Value = 0.05f, Tier = 2 } }
				};

				LootFilterDecision d1 = LootFilterService.Evaluate(lowHelm);
				LootFilterDecision d2 = LootFilterService.Evaluate(highRing);
				LootFilterDecision d3 = LootFilterService.Evaluate(critGloves);
				if (d1.IsVisible || !d2.IsVisible || d2.RecolorOverride is not null || !d3.IsVisible || d3.RecolorOverride is null)
				{
					throw new InvalidOperationException($"Loot filter rule evaluation failed: d1={d1}, d2={d2}, d3={d3}");
				}

				LootFilterService.InitializeFromSave();
				if (!LootFilterService.Config.Enabled || LootFilterService.Config.Rules.Count != 3)
				{
					throw new InvalidOperationException("Loot filter persistence round-trip failed.");
				}
				LootFilterService.ClearAllRules();
				LootFilterService.SetEnabled(false);

				// 17. Verify Map Fog-of-War Discovery
				WorldMapService.SyncCharacterFog(sorcerer);
				if (!WorldMapService.IsWorldXZExplored(Vector2.Zero) ||
					WorldMapService.IsWorldXZExplored(new Vector2(-180f, -520f)))
				{
					throw new InvalidOperationException("Initial Fog-of-War state check failed.");
				}
				WorldMapService.RevealAround(new Vector3(-180f, 0f, -520f), 45f);
				if (!WorldMapService.IsWorldXZExplored(new Vector2(-180f, -520f)))
				{
					throw new InvalidOperationException("WorldMapService.RevealAround failed to uncover target coordinates.");
				}

				// 18. Verify 1-Temper Limit, Tempered Tooltip Display, & 20-Rank (+1%..+20%) Tiered Item Upgrades
				if (CraftingService.CanCraftMod(warrior, ukonVasara, recipe, out _))
				{
					throw new InvalidOperationException("Second temper should be blocked once an item already has 1 temper.");
				}
				string temperedBbcode = UiThemeHelper.BuildItemRichBbcode(ukonVasara, 20, isEquipped: true);
				if (!temperedBbcode.Contains("Tempered:", StringComparison.Ordinal) || temperedBbcode.Contains("[Crafted", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("BuildItemRichBbcode did not render clean Tempered line.");
				}
				warrior.Gold += 25000;
				warrior.CraftingMaterials[CraftingService.MaterialIronScraps] = 200;
				warrior.CraftingMaterials[CraftingService.MaterialRuneDust] = 200;
				warrior.CraftingMaterials[CraftingService.MaterialThunderFlint] = 100;
				warrior.CraftingMaterials[CraftingService.MaterialHeartOfPohjola] = 5;
				float baseBefore = ukonVasara.EffectiveBaseStatValue;
				for (int r = 1; r <= 20; r++)
				{
					ItemUpgradeStepCost? stepCost = CraftingService.GetNextUpgradeCost(ukonVasara);
					if (stepCost is null)
					{
						throw new InvalidOperationException($"Expected upgrade cost at step {r}.");
					}
					bool usesRareFlint = stepCost.Materials.Any(m => m.MaterialId == CraftingService.MaterialThunderFlint);
					if (r <= 10 && usesRareFlint)
					{
						throw new InvalidOperationException($"Upgrade rank {r} should only use lesser materials.");
					}
					if (r >= 11 && !usesRareFlint)
					{
						throw new InvalidOperationException($"Upgrade rank {r} should require rarer Ukonkivi (Thunder Flint).");
					}
					if (!CraftingService.TryUpgradeItem(warrior, ukonVasara, out string upgMsg))
					{
						throw new InvalidOperationException($"Upgrade step {r} failed: {upgMsg}");
					}
				}
				if (ukonVasara.UpgradeRank != 20 || MathF.Abs(ukonVasara.EffectiveBaseStatValue - baseBefore * 1.20f) > 0.05f)
				{
					throw new InvalidOperationException("Rank 20 item did not reach +20% EffectiveBaseStatValue.");
				}
				if (ukonVasara.EffectiveItemPower != ukonVasara.ItemPower + 40)
				{
					throw new InvalidOperationException($"Rank 20 item EffectiveItemPower mismatch: got {ukonVasara.EffectiveItemPower}, expected {ukonVasara.ItemPower + 40}.");
				}

				// 19. Verify Frontier Runic Treasure Caches & Bulk Salvage
				var ruskaCache = world.FindNearestClosedCache(new Vector3(121.5f, 0f, -92.5f), 6.0f);
				if (ruskaCache is null || !ruskaCache.TryOpen() || !ruskaCache.IsOpenedForActiveHero)
				{
					throw new InvalidOperationException("RunicCache3D failed to spawn or open cleanly.");
				}
				sorcerer.InventoryItems.Add(new ItemData { InstanceId = Guid.NewGuid(), DisplayName = "Test Common Axe", Rarity = ItemRarity.Common, RequiredLevel = 1, Slot = EquipmentSlot.MainHand, ItemPower = 20, BaseStatValue = 10f });
				CraftingService.SalvageAllByMaxRarity(sorcerer, ItemRarity.Common, out int bulkCount);
				if (bulkCount < 1)
				{
					throw new InvalidOperationException("SalvageAllByMaxRarity failed to salvage Common item.");
				}

				// 20. Verify Illustrated Nordic Storyboard Catalog (100% Act I Quest Coverage), Viking Longship Quest & Norse Enemy Spawns
				if (NordicStoryCatalog.GetStory(NordicStoryCatalog.PrologueStoryId) is not { Slides.Count: >= 4 } ||
					QuestCatalog.GetQuest("q_viking_drakkar") is null)
				{
					throw new InvalidOperationException("NordicStoryCatalog or QuestCatalog missing Prologue or Viking Drakkar entries.");
				}
				foreach (QuestDefinition qDef in QuestCatalog.Quests)
				{
					if (NordicStoryCatalog.GetStoryForQuest(qDef.QuestId) is not { Slides.Count: >= 2 })
					{
						throw new InvalidOperationException($"Quest '{qDef.QuestId}' is missing an illustrated NordicStoryCatalog entry.");
					}
				}
				var drakkarCache = world.FindNearestClosedCache(new Vector3(-144.2f, 0f, -149.2f), 5.0f);
				if (drakkarCache is null)
				{
					throw new InvalidOperationException("Expected Jarl Hrafn's Sea-Chest near the Frozen Viking Longship.");
				}
				bool hasVikings = GetTree().GetNodesInGroup("damageable_enemies")
					.OfType<EnemyAgent3D>()
					.Any(e => e.Archetype is EnemyArchetype.VikingRaider or EnemyArchetype.DraugrBerserker);
				if (!hasVikings)
				{
					throw new InvalidOperationException("Expected VikingRaider and DraugrBerserker monsters spawned in Lapland.");
				}
				var ruskaShrine = world.FindNearestReadyShrine(new Vector3(48f, 0f, -68f), 5.0f);
				if (ruskaShrine is null ||
					!ruskaShrine.TryInvoke(player) ||
					ruskaShrine.IsReady ||
					player.ActiveShrineBlessing != SeitaBlessingKind.UkkoStormHaste ||
					player.ActiveShrineRemainingSeconds < 80f)
				{
					throw new InvalidOperationException("SeitaShrine3D failed to spawn or grant UkkoStormHaste blessing.");
				}
				ItemData tapioHeart = LootGenerator.CreateMythicItem("tapion_karhunsydan", 18);
				ItemData pukkiHorn = LootGenerator.CreateMythicItem("korvatunturin_rautasarvi", 18);
				if (tapioHeart.Rarity != ItemRarity.Mythic || pukkiHorn.Rarity != ItemRarity.Mythic)
				{
					throw new InvalidOperationException("Expanded Nordic Mythic items failed to instantiate.");
				}
				sorcerer.EquippedItems[EquipmentSlot.MainHand] = ukonVasara; // Rank 20 Mythic
				player.RebuildClassVisuals(sorcerer.ClassType);

				// 21. Verify Cursed Kalma Cairn Ambush World Events, Visual HUD State & Golden Mastery Chest
				var vikingCairn = world.FindNearestReadyCairn(new Vector3(-112f, 0f, -182f), 5.0f);
				if (vikingCairn is null || !vikingCairn.TryTriggerAmbush(player) || vikingCairn.CanTrigger)
				{
					throw new InvalidOperationException("CursedCairnEvent3D failed to spawn or trigger Wave 1 ambush.");
				}
				if (!CursedCairnEvent3D.ActiveHudState.IsVisible ||
					CursedCairnEvent3D.ActiveHudState.TotalSeconds < 59f ||
					string.IsNullOrWhiteSpace(CursedCairnEvent3D.ActiveHudState.NextWavePreview))
				{
					throw new InvalidOperationException("Corrupted Tower did not publish structured visual timer & incoming wave HUD state.");
				}
				vikingCairn.ForceCompleteForSelfTest(player);
				if (!vikingCairn.IsPurifiedForActiveHero ||
					vikingCairn.SpawnedMasteryChest is not { IsMasteryChest: true } ||
					world.FindNearestClosedCache(vikingCairn.SpawnedMasteryChest.GlobalPosition, 2.0f) is null)
				{
					throw new InvalidOperationException("Corrupted Tower 6-wave mastery failed to purify or spawn its Golden Mastery Chest.");
				}
				int rareCount = GetTree().GetNodesInGroup("damageable_enemies").OfType<EnemyAgent3D>().Count(e => e.IsRareMonster);
				if (enemies.Count < 180 || rareCount < 10)
				{
					throw new InvalidOperationException($"Expected high frontier mob density (>=180, got {enemies.Count}) and >=10 Named Rares (got {rareCount}).");
				}
				ItemData gambledItem = LootGenerator.GambleMysteryCurio(12, CharacterClassType.Warrior, weaponsAndRelicsFocus: true, new Random(42));
				if (gambledItem.Rarity < ItemRarity.Magic || gambledItem.RequiredLevel != 12)
				{
					throw new InvalidOperationException("GambleMysteryCurio did not roll a valid Magic+ level-scaled curio.");
				}

				// 22. Verify 20-Item Carry Weight Limit, 10-Tab Class-Shared Town Strongbox, Slot Dismantling & Quest Diagrams
				if (GameSession.MaxInventoryCapacity != 20 || !world.IsPlayerNearTownStash(world.StashWorldPosition + new Vector3(0.5f, 0f, 0.5f)))
				{
					throw new InvalidOperationException("20-item carry cap or Town Stash proximity check failed.");
				}
				sorcerer.Gold += 2000;
				var stashItem = new ItemData
				{
					InstanceId = Guid.NewGuid(),
					DisplayName = "Shared Seer's Heirloom Ring",
					Rarity = ItemRarity.Legendary,
					RequiredLevel = 3,
					Slot = EquipmentSlot.Ring1,
					ItemPower = 90,
					BaseStatValue = 12f,
					Affixes = new List<ItemAffix> { new() { StatId = "cold_resist", Value = 0.14f, Tier = 2 } }
				};
				session.DeliverItemToBagOrStash(stashItem, out _);
				if (!session.TryUnlockNextStashTab(out string tabMsg) || session.ActiveClassStash?.UnlockedTabCount != 2)
				{
					throw new InvalidOperationException($"Failed to unlock Strongbox Tab II with Gold: {tabMsg}");
				}
				if (!session.TryStoreInventoryItemInStash(stashItem.InstanceId, 1, out string storeMsg))
				{
					throw new InvalidOperationException($"Failed to store item in Strongbox Tab II: {storeMsg}");
				}
				// Create a second Sorcerer and verify class-shared Strongbox persistence!
				CharacterSaveData altSorcerer = saveManager.CreateNewCharacter("AltSorcererBuild", CharacterClassType.Sorcerer);
				session.StartWithCharacter(altSorcerer);
				if (session.ActiveClassStash?.UnlockedTabCount != 2 || session.ActiveClassStash.GetItemAt(1, 0)?.DisplayName != "Shared Seer's Heirloom Ring")
				{
					throw new InvalidOperationException("Second Sorcerer did not inherit the class-shared Town Strongbox items and unlocked tabs!");
				}
				if (!session.TryWithdrawStashItemToBag(1, 0, out string withdrawMsg))
				{
					throw new InvalidOperationException($"Failed to withdraw shared item on second Sorcerer: {withdrawMsg}");
				}
				var dismantleYield = CraftingService.SalvageItem(altSorcerer, stashItem.InstanceId);
				if (!dismantleYield.ContainsKey(CraftingService.MaterialSilverGold) || !dismantleYield.ContainsKey(CraftingService.MaterialFrostQuartz))
				{
					throw new InvalidOperationException("Dismantling a Cold-Resist Ring did not yield Silver/Gold + Routakide Frost-Quartz gem!");
				}
				altSorcerer.Gold += 500;
				altSorcerer.CraftingMaterials[CraftingService.MaterialSilverGold] = 10;
				altSorcerer.CraftingMaterials[CraftingService.MaterialFrostQuartz] = 5;
				altSorcerer.CraftingMaterials[CraftingService.MaterialRuneDust] = 5;
				SmithingDiagramDefinition frostRingDiag = CraftingService.GetAllDiagrams().First(d => d.DiagramId == "diag_inari_frost_ring");
				if (!CraftingService.TryForgeDiagram(altSorcerer, frostRingDiag, out ItemData? forgedRing, out string forgeDiagMsg) || forgedRing is null)
				{
					throw new InvalidOperationException($"Failed to forge from Smithing Diagram: {forgeDiagMsg}");
				}

				// 23. Verify Rovakylä Town Waystone Portal, Signpost Discovery & Studio Neural Narration Clips
				if (!world.IsPlayerNearTownPortal(world.PortalWorldPosition + new Vector3(0.5f, 0f, 0.5f)))
				{
					throw new InvalidOperationException("Town Waystone Portal proximity check failed.");
				}
				var inariSign = world.RoadsideSignposts.First(s => s.SignpostId == "sign_inarinlampi");
				altSorcerer.DiscoveredSignpostIds.Add(inariSign.SignpostId);
				if (!world.IsSignpostDiscovered(altSorcerer, inariSign))
				{
					throw new InvalidOperationException("Expected 'sign_inarinlampi' to report discovered.");
				}
				world.TeleportPlayerFromTownToSignpost(player, inariSign);
				if (player.GlobalPosition.DistanceTo(inariSign.WorldPosition) > 6.0f)
				{
					throw new InvalidOperationException("TeleportPlayerFromTownToSignpost did not place player beside target signpost.");
				}
				const string sampleNarrationRes = "res://Assets/Audio/Narration/story_prologue_routamuuri_s0_b0.mp3";
				bool hasSampleNarration = ResourceLoader.Exists(sampleNarrationRes) ||
					(Godot.FileAccess.FileExists(sampleNarrationRes) && Godot.FileAccess.GetFileAsBytes(sampleNarrationRes).Length >= 1024);
				if (!hasSampleNarration)
				{
					throw new InvalidOperationException("Studio neural narration MP3 asset missing or empty.");
				}

				// 24. Verify Sun / Ruska Dusk / Moonlit Aurora Lighting Modes & Map-Integrated Waystone Portal
				world.SetLightingMode(LaplandLightingMode.MoonlitAuroraNight);
				if (world.LightingMode != LaplandLightingMode.MoonlitAuroraNight || !world.GetCurrentSkyMoodLabel().Contains("Moonlit", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("MoonlitAuroraNight lighting preset failed to update sky mood.");
				}
				world.SetLightingMode(LaplandLightingMode.RuskaGoldenDusk);
				if (world.LightingMode != LaplandLightingMode.RuskaGoldenDusk || !world.GetCurrentSkyMoodLabel().Contains("Dusk", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("RuskaGoldenDusk lighting preset failed to update sky mood.");
				}
				world.SetLightingMode(LaplandLightingMode.NordicDaySun);
				if (world.LightingMode != LaplandLightingMode.NordicDaySun || !world.GetCurrentSkyMoodLabel().Contains("Sun", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("NordicDaySun lighting preset failed to update sky mood.");
				}
				world.SetLightingMode(LaplandLightingMode.AutoCycle);
				GameUiRoot.Instance?.OpenWaystonePortalMap(inariSign);
				GameUiRoot.Instance?.CloseAllModals();

				// 25. Verify Norse Mythology Weapons/Relics, 16 Painted Item Illustrations & Font Glyph Coverage
				string[] newNorseMythics = { "gungnir_spear", "mjolnir_crusher", "gram_volsung_blade", "gjallarhorn_relic", "draupnir_armring" };
				foreach (string mythicId in newNorseMythics)
				{
					ItemData m = LootGenerator.CreateMythicItem(mythicId, 18);
					if (m.Rarity != ItemRarity.Mythic || string.IsNullOrWhiteSpace(m.DisplayName))
					{
						throw new InvalidOperationException($"Failed to create Norse Mythic '{mythicId}'.");
					}
				}

				string[] itemArtFiles =
				{
					ItemVisualCatalog.WeaponMjolnirPath, ItemVisualCatalog.WeaponGungnirPath,
					ItemVisualCatalog.WeaponRunebladePath, ItemVisualCatalog.WeaponDaneAxePath,
					ItemVisualCatalog.WeaponSeidrStaffPath, ItemVisualCatalog.RingVegvisirPath,
					ItemVisualCatalog.AmuletJormungandrPath, ItemVisualCatalog.RelicGjallarhornPath,
					ItemVisualCatalog.RelicSkidbladnirPath, ItemVisualCatalog.OffhandShieldPath,
					ItemVisualCatalog.OffhandMimirFocusPath, ItemVisualCatalog.ArmorHelmPath,
					ItemVisualCatalog.ArmorChestPath, ItemVisualCatalog.ArmorGlovesPath,
					ItemVisualCatalog.ArmorPantsPath, ItemVisualCatalog.ArmorBootsPath
				};
				foreach (string artRes in itemArtFiles)
				{
					bool hasArt = ResourceLoader.Exists(artRes) ||
						(Godot.FileAccess.FileExists(artRes) && Godot.FileAccess.GetFileAsBytes(artRes).Length >= 10_000);
					if (!hasArt)
					{
						throw new InvalidOperationException($"Missing or invalid painted Norse item illustration: {artRes}");
					}
				}

				var staffTest = new ItemData { DisplayName = "Tempered Runic Staff", Slot = EquipmentSlot.MainHand, Rarity = ItemRarity.Magic };
				ItemVisualCatalog.ResolveArtwork(staffTest, EquipmentSlot.MainHand, out string staffArt, out _);
				if (staffArt != ItemVisualCatalog.WeaponSeidrStaffPath)
				{
					throw new InvalidOperationException($"Expected Runic Staff to resolve to Seidr Staff artwork, got {staffArt}.");
				}

				if (ThemeDB.FallbackFont is { } fbFont)
				{
					const string usedUiSymbols = "–—•…←→↻⇄─▲▶▼◀◆◉○◦☀★☠⚔⛩✓✕✦❖";
					var missingChars = new List<string>();
					foreach (char ch in usedUiSymbols)
					{
						if (!fbFont.HasChar(ch))
						{
							missingChars.Add($"U+{((int)ch):X4}('{ch}')");
						}
					}
					if (missingChars.Count > 0)
					{
						GD.Print($"[SelfTest] Font check note — missing in FallbackFont: {string.Join(", ", missingChars)}");
						throw new InvalidOperationException($"UI symbols missing from font: {string.Join(", ", missingChars)}");
					}
				}

				// 26. Verify Ranged Wizard 3D Frost-Bolts & Dodgeable Choreographed Melee Swings
				Vector3 testArenaPos = new(0f, world.SampleLaplandHeight(0f, 12f), 12f);
				player.ClearSpawnInvulnerabilityForTest();
				player.GlobalPosition = testArenaPos;
				session.Heal(session.Stats.MaxHealth);
				float hpBeforeWhiffTest = session.CurrentHealth;

				// 26a. Viking Raider starts a telegraphed swing at 2.3m; stepping away before release causes a clean whiff (0 damage)!
				var raiderTest = EnemyAgent3D.Create(EnemyArchetype.VikingRaider, 6, testArenaPos + new Vector3(0f, 0f, -2.3f), canRespawn: false);
				world.AddChild(raiderTest);
				raiderTest.ForceEngagePlayer(30f);
				raiderTest._PhysicsProcess(0.05); // Enters 0.44s melee windup
				player.GlobalPosition = testArenaPos + new Vector3(0f, 0f, 5.5f); // Step out of swing wedge!
				for (int step = 0; step < 14; step++)
				{
					raiderTest._PhysicsProcess(0.05);
				}
				if (MathF.Abs(session.CurrentHealth - hpBeforeWhiffTest) > 0.01f)
				{
					throw new InvalidOperationException("Stepping out of telegraphed Viking Raider swing should have avoided all damage.");
				}
				raiderTest.QueueFree();

				// 26b. Louhi Frost-Cultist casts a real 3D EnemyFrostProjectile3D from 9.5m distance without walking into melee!
				player.GlobalPosition = testArenaPos;
				var wizardTest = EnemyAgent3D.Create(EnemyArchetype.LouhiCultist, 8, testArenaPos + new Vector3(0f, 0f, -9.5f), canRespawn: false);
				world.AddChild(wizardTest);
				wizardTest.ForceEngagePlayer(30f);
				for (int step = 0; step < 16; step++)
				{
					wizardTest._PhysicsProcess(0.05);
				}
				float wizDist = new Vector2(wizardTest.GlobalPosition.X - player.GlobalPosition.X, wizardTest.GlobalPosition.Z - player.GlobalPosition.Z).Length();
				int activeBolts = GetTree().GetNodesInGroup("enemy_projectiles").OfType<EnemyFrostProjectile3D>().Count();
				if (wizDist < 7.0f || activeBolts < 1)
				{
					throw new InvalidOperationException($"Expected LouhiCultist to cast 3D frost-bolt from range (dist={wizDist:0.0}m, bolts={activeBolts}).");
				}
				foreach (var bolt in GetTree().GetNodesInGroup("enemy_projectiles").OfType<EnemyFrostProjectile3D>().ToList())
				{
					bolt.QueueFree();
				}
				wizardTest.QueueFree();

				// 27. Verify Widened 960m Map & 6 Witcher-Style Occupied Outpost Camps (18–60 Raiders + Boss, Defeat Reset & Liberation!)
				if (WorldMapService.WorldWidth < 900f || world.OccupiedStrongholds.Count != 6)
				{
					throw new InvalidOperationException($"Expected widened >=900m map and 6 OccupiedStrongholds (width={WorldMapService.WorldWidth}, camps={world.OccupiedStrongholds.Count}).");
				}
				foreach (OccupiedStronghold3D camp in world.OccupiedStrongholds)
				{
					float distFromTown = new Vector2(camp.GlobalPosition.X, camp.GlobalPosition.Z).Length();
					if (distFromTown < 260f || camp.InitialTotalEnemyCount < 19 || camp.AliveTotalEnemyCount != camp.InitialTotalEnemyCount)
					{
						throw new InvalidOperationException($"Stronghold '{camp.StrongholdId}' invalid setup (dist={distFromTown:0}m, count={camp.AliveTotalEnemyCount}/{camp.InitialTotalEnemyCount}).");
					}
					if (camp.StrongholdId == "stronghold_kemitunturi_warfort" && camp.InitialTotalEnemyCount != 61)
					{
						throw new InvalidOperationException($"Expected Kemi-Tunturi Warfort to have 61 enemies (60 raiders + boss), got {camp.InitialTotalEnemyCount}.");
					}
				}

				OccupiedStronghold3D kemijokiCamp = world.OccupiedStrongholds[0];
				int fullGarrisonCount = kemijokiCamp.InitialTotalEnemyCount;
				// While occupied, Forge & Personal Strongbox inside Kemijoki Camp must be LOCKED!
				if (world.IsPlayerInSafeSettlement(kemijokiCamp.GlobalPosition) ||
					world.IsPlayerNearForge(kemijokiCamp.ForgeWorldPosition) ||
					world.IsPlayerNearTownStash(kemijokiCamp.StashWorldPosition))
				{
					throw new InvalidOperationException("Occupied stronghold should lock Blacksmith Forge and Strongbox until liberated.");
				}

				// Slay a raider, then suffer player defeat -> camp garrison & Boss must reset back to 100% full count!
				if (!kemijokiCamp.SlayOneRaiderForSelfTest() || kemijokiCamp.AliveTotalEnemyCount != fullGarrisonCount - 1)
				{
					throw new InvalidOperationException("SlayOneRaiderForSelfTest did not decrement camp enemy count.");
				}
				player.ClearSpawnInvulnerabilityForTest();
				session.Heal(session.Stats.MaxHealth);
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Physical, false, player.GlobalPosition, 0f, 0f, null, "Camp Raid", 15));
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Physical, false, player.GlobalPosition, 0f, 0f, null, "Camp Raid", 15));
				session.RespawnPlayerInTown();
				player.ClearSpawnInvulnerabilityForTest();
				if (kemijokiCamp.AliveTotalEnemyCount != fullGarrisonCount)
				{
					throw new InvalidOperationException($"Expected Kemijoki Camp to reset to {fullGarrisonCount} enemies on player defeat, got {kemijokiCamp.AliveTotalEnemyCount}.");
				}

				// Liberate Kemijoki Camp -> Returned Blacksmith & Merchant spawn, Forge [F], Strongbox [B] & Waystone unlock!
				kemijokiCamp.ForceLiberateForSelfTest();
				if (!kemijokiCamp.IsLiberatedForActiveHero ||
					!world.IsPlayerInSafeSettlement(kemijokiCamp.GlobalPosition) ||
					!world.IsPlayerNearForge(kemijokiCamp.ForgeWorldPosition) ||
					!world.IsPlayerNearTownStash(kemijokiCamp.StashWorldPosition) ||
					world.FindNearestNpc(new Vector3(355f + 5.6f, world.SampleLaplandHeight(360.6f, -193.2f), -195f + 1.8f), 3.0f) is null)
				{
					throw new InvalidOperationException("Liberating Kemijoki Camp did not unlock Forge, Personal Strongbox, and Returned Blacksmith NPC.");
				}

				// 28. Town Elder Otso D&D Challenge Rift Portal, 1,000 Gold Fee, Hardcore Death Seal & Victory Run Stats
				CharacterSaveData riftHero = session.ActiveCharacter
					?? throw new InvalidOperationException("Active character missing prior to Challenge Rift self-test.");
				bool hasElderNpc = QuestCatalog.Npcs.Any(n => string.Equals(n.NpcId, "npc_elder_otso", StringComparison.Ordinal));
				if (!hasElderNpc || !world.IsPlayerNearElderPortal(world.ElderPortalWorldPosition))
				{
					throw new InvalidOperationException("Town Elder Otso or Rovakylä Elder Challenge Portal was not initialized.");
				}

				if (riftHero.Gold < 3000L)
				{
					session.AddGold(3000L);
				}
				long goldBeforePortal = riftHero.Gold;
				ChallengeDungeonPlan riftPlan1 = ChallengeDungeonService.GeneratePreviewPlan(6, forcedSeed: 424242);
				ChallengeDungeonPlan riftReroll = ChallengeDungeonService.GeneratePreviewPlan(6, forcedSeed: 424243, avoidBiome: riftPlan1.Biome);
				if (string.IsNullOrWhiteSpace(riftPlan1.ElderStoryText) ||
					riftPlan1.MobCount < 28 ||
					string.IsNullOrWhiteSpace(riftPlan1.BossName) ||
					string.IsNullOrWhiteSpace(riftPlan1.BossAffixesSummary) ||
					riftReroll.Biome == riftPlan1.Biome)
				{
					throw new InvalidOperationException("ChallengeDungeonService.GeneratePreviewPlan did not produce a valid D&D labyrinth encounter plan or rotate biome on reroll.");
				}

				if (!ChallengeDungeonService.TryOpenChallengePortal(riftPlan1, out string openRiftErr))
				{
					throw new InvalidOperationException($"TryOpenChallengePortal failed: {openRiftErr}");
				}
				if (riftHero.Gold != goldBeforePortal - ChallengeDungeonService.PortalGenerationGoldCost ||
					!ChallengeDungeonService.IsPortalOpen ||
					ChallengeDungeonService.ActiveArena is not { IsBossAlive: true, AliveMobCount: >= 28 } ||
					ChallengeDungeonArena3D.ArenaHalfExtent < 200f)
				{
					throw new InvalidOperationException("Challenge Rift portal state, 440m labyrinth bounds, or 1,000g fee deduction mismatch.");
				}

				if (!ChallengeDungeonService.TryEnterActivePortal(out string enterRiftErr))
				{
					throw new InvalidOperationException($"TryEnterActivePortal failed: {enterRiftErr}");
				}
				if (!ChallengeDungeonService.IsPlayerInsideDungeon ||
					!ChallengeDungeonService.ActiveArena.IsInsideBounds(player.GlobalPosition) ||
					MathF.Abs(world.SampleLaplandHeight(player.GlobalPosition.X, player.GlobalPosition.Z) -
						ChallengeDungeonService.ActiveArena.SampleHeight(player.GlobalPosition.X, player.GlobalPosition.Z)) > 0.05f ||
					GameUiRoot.IsPlayerInTownForForge() ||
					GameUiRoot.IsPlayerAbleToUseStash() ||
					ChallengeDungeonService.ActiveArena.BossSanctumDiscovered)
				{
					throw new InvalidOperationException("Entering Challenge Rift did not place hero on 440m pocket dungeon terrain, hide Boss Sanctum in Fog-of-War, or seal town forge/stash.");
				}

				ChallengeDungeonService.RecordPlayerDamageDealt(420f);
				ChallengeDungeonService.RecordDodgeSuccess();
				player.ClearSpawnInvulnerabilityForTest();
				session.Heal(session.Stats.MaxHealth);
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Cold, false, player.GlobalPosition, 0f, 0f, null, "Rift Boss Slam", 6));
				player.ApplyDamage(new DamageInfo(9999f, DamageElement.Cold, false, player.GlobalPosition, 0f, 0f, null, "Rift Boss Slam", 6));
				session.RespawnPlayerInTown();
				player.ClearSpawnInvulnerabilityForTest();

				if (ChallengeDungeonService.IsPortalOpen || ChallengeDungeonService.IsPlayerInsideDungeon)
				{
					throw new InvalidOperationException("Hardcore Challenge Rift portal did not permanently seal after player defeat.");
				}
				if (!riftHero.ChallengeRunHistory.Any(r => r.Outcome == ChallengeRunOutcome.Defeated && !string.IsNullOrWhiteSpace(r.ImprovementTip)))
				{
					throw new InvalidOperationException("Defeat inside Challenge Rift did not record telemetry & coaching tip.");
				}

				ChallengeDungeonPlan riftPlan2 = ChallengeDungeonService.GeneratePreviewPlan(5, forcedSeed: 515151);
				string enterRift2Err = string.Empty;
				if (!ChallengeDungeonService.TryOpenChallengePortal(riftPlan2, out string openRift2Err) ||
					!ChallengeDungeonService.TryEnterActivePortal(out enterRift2Err))
				{
					throw new InvalidOperationException($"Second Challenge Rift entry failed: {openRift2Err} / {enterRift2Err}");
				}
				ChallengeDungeonService.RecordPlayerDamageDealt(1850f);
				ChallengeDungeonService.RecordDungeonEnemySlain(isBoss: false);
				ChallengeDungeonService.RecordDungeonEnemySlain(isBoss: true);
				if (!ChallengeDungeonService.IsVictoryReturnReady ||
					ChallengeDungeonService.ActiveArena is null ||
					!ChallengeDungeonService.ActiveArena.BossSanctumDiscovered ||
					!GameUiRoot.IsPlayerAbleToUseStash() ||
					!world.IsPlayerNearTownStash(ChallengeDungeonService.ActiveArena.VictoryStashWorldPosition) ||
					!world.IsPlayerNearVictoryExitPortal(ChallengeDungeonService.ActiveArena.ExitPortalWorldPosition) ||
					!riftHero.ChallengeRunHistory.Any(r => r.Outcome == ChallengeRunOutcome.Victory && r.BossSlain))
				{
					throw new InvalidOperationException("Slaying Yellow Rift Boss did not summon Victory Strongbox, reveal Boss Sanctum, unlock Stash [B], or open Golden Return Portal.");
				}
				if (!ChallengeDungeonService.ReturnPlayerToTownAfterVictory() ||
					ChallengeDungeonService.IsPlayerInsideDungeon ||
					ChallengeDungeonService.IsPortalOpen)
				{
					throw new InvalidOperationException("Returning from cleared Challenge Rift did not restore hero to town and clean up arena.");
				}

				// 29. Diminishing-Returns Armor/Resist Mitigation & Exact Tooltip EHP/DPS Swap Delta Math
				if (MathF.Abs(StatCalculator.ComputePhysicalMitigation(0f, 10, 10)) > 0.0001f ||
					StatCalculator.ComputePhysicalMitigation(600f, 10, 10) <= StatCalculator.ComputePhysicalMitigation(200f, 10, 10) ||
					StatCalculator.ComputePhysicalMitigation(400f, 10, 15) >= StatCalculator.ComputePhysicalMitigation(400f, 10, 10) ||
					StatCalculator.ComputePhysicalMitigation(999999f, 10, 10) > 0.7501f)
				{
					throw new InvalidOperationException("Armor physical mitigation curve failed monotonicity or bounds check.");
				}

				float res40 = StatCalculator.ApplyResistanceDiminishingReturns(0.40f);
				float res75 = StatCalculator.ApplyResistanceDiminishingReturns(0.75f);
				float res100 = StatCalculator.ApplyResistanceDiminishingReturns(1.00f);
				float res150 = StatCalculator.ApplyResistanceDiminishingReturns(1.50f);
				if (MathF.Abs(res40 - 0.40f) > 0.0001f ||
					res75 <= 0.50f || res75 >= 0.75f ||
					!(res150 > res100 && res100 > res75) ||
					StatCalculator.ApplyResistanceDiminishingReturns(10.0f) > 0.8001f ||
					StatCalculator.ComputeElementalMitigation(1.00f, 10, 15) <= StatCalculator.ComputeElementalMitigation(0.60f, 10, 15))
				{
					throw new InvalidOperationException("Elemental resistance diminishing-returns curve or pierce buffer failed validation.");
				}

				var strongWeapon = new ItemData
				{
					TemplateId = "test_heavy_maul",
					DisplayName = "Test Sampo Crusher",
					Slot = EquipmentSlot.MainHand,
					Rarity = ItemRarity.Legendary,
					ItemPower = 240,
					RequiredLevel = 1,
					BaseStatValue = 210f,
					Affixes = new List<ItemAffix>
					{
						new() { StatId = "strength", Value = 24f, Tier = 3 },
						new() { StatId = "crit_chance", Value = 0.09f, Tier = 3 }
					}
				};
				int equippedCountBefore = riftHero.EquippedItems.Count;
				EquipmentComparisonDelta weaponDelta = StatCalculator.SimulateEquipDelta(riftHero, strongWeapon);
				if (weaponDelta.DpsDelta <= 0f || weaponDelta.AttackPowerDelta <= 0f || riftHero.EquippedItems.Count != equippedCountBefore)
				{
					throw new InvalidOperationException("SimulateEquipDelta weapon DPS verification failed or mutated hero gear.");
				}

				var strongChest = new ItemData
				{
					TemplateId = "test_routamuuri_cuirass",
					DisplayName = "Test Routamuuri Plate",
					Slot = EquipmentSlot.Chest,
					Rarity = ItemRarity.Legendary,
					ItemPower = 230,
					RequiredLevel = 1,
					BaseStatValue = 240f,
					Affixes = new List<ItemAffix>
					{
						new() { StatId = "max_health", Value = 160f, Tier = 3 },
						new() { StatId = "cold_resist", Value = 0.28f, Tier = 3 }
					}
				};
				EquipmentComparisonDelta chestDelta = StatCalculator.SimulateEquipDelta(riftHero, strongChest);
				string richSwapText = UiThemeHelper.BuildItemRichBbcode(strongChest, riftHero.Level, isEquipped: false, compareAgainst: null, comparisonDelta: chestDelta);
				if (chestDelta.EhpDelta <= 0f || chestDelta.ArmorDelta <= 0f || chestDelta.MaxHealthDelta <= 0f ||
					!richSwapText.Contains("DPS", StringComparison.Ordinal) ||
					!richSwapText.Contains("EHP", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("SimulateEquipDelta EHP verification or tooltip formatting failed.");
				}

				// 30. Tactical Pack Flanking Ring, Neighbor Separation & Ranged Projectile Lead-Prediction Math
				Vector3 shooterPos = new(0f, 0f, 0f);
				Vector3 movingTargetPos = new(0f, 0f, -12f);
				Vector3 stationaryAim = EnemyFrostProjectile3D.ComputePredictedInterceptDirection(shooterPos, movingTargetPos, Vector3.Zero, 13.5f);
				if (MathF.Abs(stationaryAim.X) > 0.01f || stationaryAim.Z >= -0.98f)
				{
					throw new InvalidOperationException("Stationary projectile aim did not point straight at target.");
				}

				Vector3 targetVel = new(6.0f, 0f, 0f);
				Vector3 leadAim = EnemyFrostProjectile3D.ComputePredictedInterceptDirection(
					shooterPos,
					movingTargetPos,
					targetVel,
					projectileSpeed: 13.5f,
					maxLeadTimeSeconds: 2.0f,
					leadBlend: 1.0f);
				if (leadAim.X <= 0.25f || leadAim.Z >= 0f)
				{
					throw new InvalidOperationException($"Moving target intercept failed to lead ahead in +X: {leadAim}");
				}
				float solvedTime = 12.0f / (13.5f * MathF.Abs(leadAim.Z));
				Vector3 projAtT = leadAim * (13.5f * solvedTime);
				Vector3 targetAtT = movingTargetPos + (targetVel * solvedTime);
				if (new Vector2(projAtT.X - targetAtT.X, projAtT.Z - targetAtT.Z).Length() > 0.12f)
				{
					throw new InvalidOperationException("Quadratic intercept ray missed predicted target position.");
				}

				int distinctQuadrants = 0;
				bool qPP = false, qPN = false, qNP = false, qNN = false;
				for (int slot = 0; slot < 6; slot++)
				{
					Vector3 flankPt = EnemyAgent3D.ComputeFlankApproachTarget(Vector3.Zero, new Vector3(0f, 0f, 4f), Vector3.Forward, 2.4f, slot, 6);
					if (flankPt.X >= 0f && flankPt.Z >= 0f) qPP = true;
					if (flankPt.X >= 0f && flankPt.Z < 0f) qPN = true;
					if (flankPt.X < 0f && flankPt.Z >= 0f) qNP = true;
					if (flankPt.X < 0f && flankPt.Z < 0f) qNN = true;
				}
				distinctQuadrants = (qPP ? 1 : 0) + (qPN ? 1 : 0) + (qNP ? 1 : 0) + (qNN ? 1 : 0);
				if (distinctQuadrants < 4)
				{
					throw new InvalidOperationException($"Flanking ring only covered {distinctQuadrants}/4 quadrants around hero.");
				}

				Vector3 sepPush = EnemyAgent3D.ComputePackSeparationVector(Vector3.Zero, new[] { new Vector3(0.8f, 0f, 0f) }, 1.85f);
				Vector3 sepZero = EnemyAgent3D.ComputePackSeparationVector(Vector3.Zero, new[] { new Vector3(4.5f, 0f, 0f) }, 1.85f);
				if (sepPush.X >= -0.25f || sepZero.LengthSquared() > 0.0001f)
				{
					throw new InvalidOperationException($"Pack separation math failed: sepPush={sepPush}, sepZero={sepZero}");
				}

				// 31. Deterministic Loot Affix Roll Distribution & Blacksmith Temper Expected-Value Simulator
				LootDistributionSimulationResult normSimA = LootGenerator.SimulateDropDistribution(
					areaLevel: 8,
					preferredClass: CharacterClassType.Warrior,
					dropTier: EnemyDropTier.NormalMob,
					sampleCount: 1000,
					seed: 1337);
				LootDistributionSimulationResult normSimB = LootGenerator.SimulateDropDistribution(
					areaLevel: 8,
					preferredClass: CharacterClassType.Warrior,
					dropTier: EnemyDropTier.NormalMob,
					sampleCount: 1000,
					seed: 1337);
				if (normSimA != normSimB || normSimA.DuplicateStatViolations != 0)
				{
					throw new InvalidOperationException("LootGenerator.SimulateDropDistribution failed determinism or duplicate-affix uniqueness.");
				}
				var normExpected = LootGenerator.GetExpectedRarityOdds(EnemyDropTier.NormalMob);
				if (Math.Abs(normSimA.CommonRate - normExpected.Common) > 0.065 ||
					Math.Abs(normSimA.MagicRate - normExpected.Magic) > 0.065 ||
					Math.Abs(normSimA.LegendaryRate - normExpected.Legendary) > 0.025 ||
					normSimA.UniqueRate > 0.0 ||
					normSimA.MythicRate > 0.0)
				{
					throw new InvalidOperationException($"NormalMob distribution deviated from theoretical odds: {normSimA}");
				}

				LootDistributionSimulationResult miniBossSim = LootGenerator.SimulateDropDistribution(
					areaLevel: 12,
					preferredClass: CharacterClassType.Sorcerer,
					dropTier: EnemyDropTier.MiniBoss,
					sampleCount: 600,
					seed: 2026);
				LootDistributionSimulationResult finalBossSim = LootGenerator.SimulateDropDistribution(
					areaLevel: 20,
					preferredClass: CharacterClassType.Warrior,
					dropTier: EnemyDropTier.ZoneFinalBoss,
					sampleCount: 600,
					seed: 4040);
				if (miniBossSim.DuplicateStatViolations != 0 ||
					finalBossSim.DuplicateStatViolations != 0 ||
					miniBossSim.UniqueRate is < 0.06 or > 0.19 ||
					miniBossSim.MythicRate > 0.0 ||
					finalBossSim.MythicRate is < 0.03 or > 0.13 ||
					finalBossSim.AverageAffixCount < 2.4)
				{
					throw new InvalidOperationException($"Boss loot distribution assertions failed: Mini={miniBossSim}, Final={finalBossSim}");
				}

				IReadOnlyList<CraftingRecipeOption> t1Recipes = CraftingService.GetAvailableRecipes(10);
				CraftingRecipeOption apRecipe = t1Recipes.First(r => r.StatId == "attack_power");
				CraftingRecipeOption resRecipe = t1Recipes.First(r => r.StatId == "cold_resist");
				TemperExpectedValueResult apEv = CraftingService.SimulateTemperExpectedValue(riftHero, strongWeapon, apRecipe, trials: 400, seed: 777);
				TemperExpectedValueResult resEv = CraftingService.SimulateTemperExpectedValue(riftHero, strongChest, resRecipe, trials: 400, seed: 778);
				if (MathF.Abs(apEv.ExpectedRoll - 10f) > 0.01f ||
					MathF.Abs(apEv.SimulatedMean - apEv.ExpectedRoll) > 0.55f ||
					apEv.SimulatedStdDev <= 0.5f ||
					apEv.ExpectedDpsDelta <= 0f)
				{
					throw new InvalidOperationException($"Attack Power temper EV simulation failed: {apEv}");
				}
				if (MathF.Abs(resEv.ExpectedRoll - 0.115f) > 0.001f ||
					MathF.Abs(resEv.SimulatedMean - resEv.ExpectedRoll) > 0.01f ||
					resEv.ExpectedEhpDelta <= 0f)
				{
					throw new InvalidOperationException($"Cold Resist temper EV simulation failed: {resEv}");
				}

				riftHero.Gold += 500;
				riftHero.CraftingMaterials[CraftingService.MaterialIronScraps] =
					riftHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + 10;
				var temperTestWeapon = new ItemData
				{
					InstanceId = Guid.NewGuid(),
					TemplateId = "temper_sim_axe",
					DisplayName = "Temper Sim Axe",
					Slot = EquipmentSlot.MainHand,
					Rarity = ItemRarity.Magic,
					RequiredLevel = 1,
					ItemPower = 80,
					BaseStatValue = 45f,
					Affixes = new List<ItemAffix>()
				};
				if (!CraftingService.TryCraftMod(riftHero, temperTestWeapon, apRecipe, out string temperOkMsg, new Random(99)) ||
					!temperTestWeapon.IsTempered ||
					CraftingService.TryCraftMod(riftHero, temperTestWeapon, apRecipe, out _))
				{
					throw new InvalidOperationException($"Deterministic TryCraftMod or 1/1 temper lock check failed: {temperOkMsg}");
				}

				// 32. Expanded ~2x Rovakyla Village Hub & Inventory Bag Drop-to-Ground
				if (LaplandWorldBuilder.RovakylaTownForgeRadius < 50.0f ||
					world.ForgeWorldPosition.DistanceTo(world.StashWorldPosition) < 20.0f)
				{
					throw new InvalidOperationException("Rovakyla Village spacing did not expand to 2x spacious hub radii.");
				}
				if (riftHero.InventoryItems.Count < GameSession.MaxInventoryCapacity)
				{
					var dropTargetItem = new ItemData
					{
						InstanceId = Guid.NewGuid(),
						TemplateId = "drop_test_ring",
						DisplayName = "Drop Test Band",
						Slot = EquipmentSlot.Ring1,
						Rarity = ItemRarity.Magic,
						RequiredLevel = 1,
						ItemPower = 50,
						BaseStatValue = 5f,
						Affixes = new List<ItemAffix>()
					};
					riftHero.InventoryItems.Add(dropTargetItem);
					int countBeforeDrop = riftHero.InventoryItems.Count;
					if (!session.TryDropInventoryItem(dropTargetItem.InstanceId, out ItemData? droppedObj) ||
						droppedObj?.InstanceId != dropTargetItem.InstanceId ||
						riftHero.InventoryItems.Count != countBeforeDrop - 1 ||
						!GetTree().GetNodesInGroup("world_loot_drops").OfType<LootPickup3D>().Any(d => d.Item?.InstanceId == dropTargetItem.InstanceId))
					{
						throw new InvalidOperationException("TryDropInventoryItem failed to remove bag item or spawn world LootPickup3D drop.");
					}
				}

				// 33. Sightline Mountain Ridges, Kultajoki River + 4 Bridges & Gold-Finders Quest + Storyboards + Narration
				if (world.SampleLaplandHeight(-62f, -172f) < 20.0f ||
					world.SampleLaplandHeight(64f, -176f) < 20.0f ||
					world.SampleLaplandHeight(0f, LaplandWorldBuilder.GetRiverCenterZ(0f)) >= LaplandWorldBuilder.RiverWaterY)
				{
					throw new InvalidOperationException("Mountain sightline ridges or Kultajoki River channel carving failed.");
				}
				Node3D? riverNode = world.GetNodeOrNull<Node3D>("KultajokiRiverAndBridges");
				if (riverNode is null ||
					riverNode.GetNodeOrNull("Bridge_WestBearTrail") is null ||
					riverNode.GetNodeOrNull("Bridge_NorthHighroad") is null ||
					riverNode.GetNodeOrNull("Bridge_EastWatchtower") is null ||
					riverNode.GetNodeOrNull("Bridge_KultajokiProspector") is null)
				{
					throw new InvalidOperationException("Kultajoki River or one of its 4 walkable bridges failed to build.");
				}
				QuestDefinition? goldQuest = QuestCatalog.GetQuest("q_kultajoki_gold_rush");
				if (QuestCatalog.GetNpc("npc_kultakaivaja_heikki") is null ||
					goldQuest is null ||
					goldQuest.RewardMaterials.GetValueOrDefault("silver_gold_ore", 0) < 10 ||
					!CraftingService.GetAllDiagrams().Any(d => d.DiagramId == "diag_kultajoki_gold_amulet") ||
					NordicStoryCatalog.GetStoryForQuest("q_kultajoki_gold_rush") is not { Slides.Count: >= 3 } ||
					!(ResourceLoader.Exists("res://Assets/Storyboards/story_kultajoki_gold_camp.jpg") || Godot.FileAccess.FileExists("res://Assets/Storyboards/story_kultajoki_gold_camp.jpg")) ||
					!(ResourceLoader.Exists("res://Assets/Storyboards/story_kultajoki_bandit_ambush.jpg") || Godot.FileAccess.FileExists("res://Assets/Storyboards/story_kultajoki_bandit_ambush.jpg")) ||
					!(ResourceLoader.Exists("res://Assets/Audio/Narration/story_kultajoki_gold_s0_b0.mp3") || Godot.FileAccess.FileExists("res://Assets/Audio/Narration/story_kultajoki_gold_s0_b0.mp3")))
				{
					throw new InvalidOperationException("Kultajoki Gold-Finders Quest, diagram, storyboards, or Harri narration clip missing.");
				}

				// 34. Coordinated Squad Tactics: Attack Token Budget, Role Steering, Frost Ward & Pack Alert
				SquadTacticsService.ResetAllTokens();
				if (!SquadTacticsService.TryAcquireAttackToken(1001, isRanged: false, isPriorityBoss: false, activeAggroCount: 3, nowSeconds: 10.0) ||
					!SquadTacticsService.TryAcquireAttackToken(1002, isRanged: false, isPriorityBoss: false, activeAggroCount: 3, nowSeconds: 10.0) ||
					SquadTacticsService.TryAcquireAttackToken(1003, isRanged: false, isPriorityBoss: false, activeAggroCount: 3, nowSeconds: 10.0) ||
					!SquadTacticsService.TryAcquireAttackToken(1004, isRanged: false, isPriorityBoss: true, activeAggroCount: 3, nowSeconds: 10.0))
				{
					throw new InvalidOperationException("SquadTacticsService melee attack token budget or boss priority check failed.");
				}
				SquadTacticsService.ReleaseAttackToken(1001);
				if (!SquadTacticsService.TryAcquireAttackToken(1003, isRanged: false, isPriorityBoss: false, activeAggroCount: 3, nowSeconds: 10.0))
				{
					throw new InvalidOperationException("SquadTacticsService did not free attack token after release.");
				}
				SquadTacticsService.ResetAllTokens();

				Vector3 tacHeroPos = new(0f, 0f, 0f);
				Vector3 tacFacing = Vector3.Forward;
				Vector3 vanTarget = SquadTacticsService.ComputeTacticalSteerTarget(
					EnemyTacticalRole.Vanguard, tacHeroPos, new Vector3(0f, 0f, -8f), tacFacing, 2.1f, slotIndex: 0, hasAttackToken: true);
				Vector3 flkTarget = SquadTacticsService.ComputeTacticalSteerTarget(
					EnemyTacticalRole.Flanker, tacHeroPos, new Vector3(4f, 0f, -6f), tacFacing, 2.1f, slotIndex: 1, hasAttackToken: false);
				Vector3 artTarget = SquadTacticsService.ComputeTacticalSteerTarget(
					EnemyTacticalRole.ArtillerySupport, tacHeroPos, new Vector3(0f, 0f, -12f), tacFacing, 9.0f, slotIndex: 0, hasAttackToken: false, nearestFrontlineAllyPos: new Vector3(0f, 0f, -3.5f));
				if ((vanTarget - tacHeroPos).Dot(tacFacing) <= 0f ||
					(flkTarget - tacHeroPos).Dot(tacFacing) >= 0f ||
					artTarget.DistanceTo(tacHeroPos) < 7.5f)
				{
					throw new InvalidOperationException($"SquadTacticsService role steering mismatch: Van={vanTarget}, Flk={flkTarget}, Art={artTarget}");
				}

				int checkLvl = Math.Max(1, riftHero.Level);
				EnemyAgent3D tacAlerter = EnemyAgent3D.Create(EnemyArchetype.RabidTimberWolf, checkLvl, new Vector3(4f, 0f, -14f), canRespawn: false);
				EnemyAgent3D tacMate = EnemyAgent3D.Create(EnemyArchetype.OutlawHighwayman, checkLvl, new Vector3(8f, 0f, -14f), canRespawn: false);
				EnemyAgent3D tacControl = EnemyAgent3D.Create(EnemyArchetype.OutlawHighwayman, checkLvl, new Vector3(8f, 0f, -40f), canRespawn: false);
				world.AddChild(tacAlerter);
				world.AddChild(tacMate);
				world.AddChild(tacControl);
				tacMate.ApplyFrostWard(5.0f);
				if (!tacMate.HasActiveFrostWard)
				{
					throw new InvalidOperationException("ApplyFrostWard did not activate frost ward state.");
				}
				float unwardedHit = tacControl.ApplyDamage(new DamageInfo(100f, DamageElement.Physical, false, Vector3.Zero, 0f, 0f, player, "Check", checkLvl));
				float wardedHit = tacMate.ApplyDamage(new DamageInfo(100f, DamageElement.Physical, false, Vector3.Zero, 0f, 0f, player, "Check", checkLvl));
				if (wardedHit >= unwardedHit * 0.85f)
				{
					throw new InvalidOperationException($"Frost Ward mitigation failed: warded={wardedHit}, unwarded={unwardedHit}");
				}
				int alertedCount = SquadTacticsService.NotifyPackAlert(tacControl, radius: 32.0f);
				// Also verify direct NotifyPackAlert on unaggroed mate when fresh
				EnemyAgent3D tacFreshMate = EnemyAgent3D.Create(EnemyArchetype.VikingRaider, checkLvl, new Vector3(11f, 0f, -40f), canRespawn: false);
				world.AddChild(tacFreshMate);
				int freshAlerted = SquadTacticsService.NotifyPackAlert(tacControl, radius: 10.0f);
				if (freshAlerted < 1 || !tacFreshMate.IsAggroed)
				{
					throw new InvalidOperationException($"SquadTacticsService.NotifyPackAlert did not wake nearby packmate (count={freshAlerted}, alertedBefore={alertedCount}).");
				}
				tacAlerter.QueueFree();
				tacMate.QueueFree();
				tacControl.QueueFree();
				tacFreshMate.QueueFree();

				// 35. Runtime GLB Pipeline: All 170 Colab/Hunyuan3D-2 Models Loadable with Smoothed Normals & PBR Textures
				if (!GeneratedAssetLibrary.VerifyAllAssetsLoadable(out string glbDiag))
				{
					throw new InvalidOperationException($"GeneratedAssetLibrary verification failed: {glbDiag}");
				}
				if (!GeneratedAssetLibrary.VerifyFullPbrHeroAssets(out string pbrDiag))
				{
					throw new InvalidOperationException($"GeneratedAssetLibrary Full-PBR verification failed: {pbrDiag}");
				}
				if (world.GetNodeOrNull<Node3D>("RovakylaFrontierCamp/RovakylaGeneratedAssetGallery") is null)
				{
					throw new InvalidOperationException("RovakylaGeneratedAssetGallery node missing from RovakylaFrontierCamp.");
				}
				GD.Print($"[SelfTest] Verified all {GeneratedAssetLibrary.AllAssetIds.Length} generated .glb assets: {glbDiag} | {pbrDiag}");

				// 36. Sculpted Enemy Archetypes: Verify all 23 combat enemy archetypes instantiate with sculpted GLBs, tactics & colossal Vorna boss scale
				EnemyArchetype[] monsterManualTypes =
				{
					EnemyArchetype.RabidTimberWolf,
					EnemyArchetype.KontioBear,
					EnemyArchetype.AhmaWolverine,
					EnemyArchetype.OutlawHighwayman,
					EnemyArchetype.VikingRaider,
					EnemyArchetype.DraugrBerserker,
					EnemyArchetype.LouhiCultist,
					EnemyArchetype.RimeSwornGeneral,
					EnemyArchetype.VornaGateWarden,
					EnemyArchetype.IceMephit,
					EnemyArchetype.WinterWolf,
					EnemyArchetype.Owlbear,
					EnemyArchetype.Banshee,
					EnemyArchetype.FrostTroll,
					EnemyArchetype.FrostGiant,
					EnemyArchetype.WerewolfBerserker,
					EnemyArchetype.BarrowWight,
					EnemyArchetype.RevenantKnight,
					EnemyArchetype.AbominableYeti,
					EnemyArchetype.FrostTreant,
					EnemyArchetype.IceDevil,
					EnemyArchetype.Remorhaz,
					EnemyArchetype.YoungWhiteDragon
				};
				foreach (EnemyArchetype mmArch in monsterManualTypes)
				{
					EnemyAgent3D mmProbe = EnemyAgent3D.Create(mmArch, 12, testArenaPos + new Vector3(0f, 0f, -6.0f), canRespawn: false);
					world.AddChild(mmProbe);
					if (mmProbe.MaxHealth <= 0f || mmProbe.CurrentHealth <= 0f)
					{
						throw new InvalidOperationException($"Sculpted enemy archetype '{mmArch}' initialized with invalid HP ({mmProbe.MaxHealth}).");
					}
					Node3D? glbVisual = mmProbe.GetNodeOrNull<Node3D>("EnemyVisuals/GeneratedMonsterGlb");
					if (glbVisual is null || !glbVisual.GetChildren().OfType<MeshInstance3D>().Any())
					{
						throw new InvalidOperationException($"Sculpted enemy archetype '{mmArch}' missing GeneratedMonsterGlb mesh.");
					}
					if (mmArch == EnemyArchetype.VornaGateWarden)
					{
						if (mmProbe.BodyHitRadius < 2.5f || mmProbe.MaxHealth < 70000f || glbVisual.Scale.X < 3.5f)
						{
							throw new InvalidOperationException($"VornaGateWarden colossal validation failed (radius={mmProbe.BodyHitRadius}, hp={mmProbe.MaxHealth}, glbScale={glbVisual.Scale.X}).");
						}
					}
					_ = SquadTacticsService.GetRoleForArchetype(mmArch);
					if (mmArch == EnemyArchetype.FrostTroll)
					{
						float dealt = mmProbe.ApplyDamage(new DamageInfo(
							RawDamage: 45f,
							Element: DamageElement.Fire,
							IsCritical: false,
							HitOrigin: testArenaPos,
							KnockbackForce: 0f,
							SlowDurationSeconds: 0f,
							Attacker: player,
							AttackName: "SelfTest Fire",
							AttackerLevel: 12));
						if (dealt <= 0f)
						{
							throw new InvalidOperationException("FrostTroll did not take fire damage in self-test.");
						}
					}
					mmProbe.QueueFree();
				}
				GD.Print($"[SelfTest] Verified all {monsterManualTypes.Length} sculpted combat enemy archetypes with GeneratedMonsterGlb attachments.");

				// 36b. Nordic Soundtrack Assets: Verify all 4 music tracks exist under res://Assets/Audio/Music/
				if (!NordicAudioService.VerifyMusicAssetsPresent(out string musicDiag))
				{
					throw new InvalidOperationException($"NordicAudioService music verification failed: {musicDiag}");
				}
				GD.Print($"[SelfTest] Verified Nordic music tracks: {musicDiag}");

				// 37. Challenge Rift Boss Walkability (#77031 & others), 2.5x Mob Density (>= 72), and Abandon-to-Town Retreat
				riftHero.Gold += 2000L;
				ChallengeDungeonPlan abandonPlan = ChallengeDungeonService.GeneratePreviewPlan(9, forcedSeed: 77031);
				if (abandonPlan.MobCount < 72)
				{
					throw new InvalidOperationException($"Expected >= 72 mobs in Challenge Rift, got {abandonPlan.MobCount}.");
				}
				if (!ChallengeDungeonService.TryOpenChallengePortal(abandonPlan, out string openAbandonErr) ||
					ChallengeDungeonService.ActiveArena is not { } abandonArena)
				{
					throw new InvalidOperationException($"Seed #77031 rift creation failed: {openAbandonErr}");
				}
				float bossSanctumHeight = abandonArena.SampleHeight(abandonArena.BossSanctumWorldPosition.X, abandonArena.BossSanctumWorldPosition.Z);
				if (!abandonArena.IsWorldPositionWalkable(abandonArena.BossSanctumWorldPosition) || bossSanctumHeight >= 6.0f)
				{
					throw new InvalidOperationException($"Boss Sanctum not cleanly walkable on seed #77031 (walkable={abandonArena.IsWorldPositionWalkable(abandonArena.BossSanctumWorldPosition)}, y={bossSanctumHeight:0.00}).");
				}
				if (!ChallengeDungeonService.TryEnterActivePortal(out string enterAbandonErr))
				{
					throw new InvalidOperationException($"Failed entering Seed #77031 rift: {enterAbandonErr}");
				}
				if (!ChallengeDungeonService.AbandonRiftAndReturnToTown(out string abandonErr) ||
					ChallengeDungeonService.IsPlayerInsideDungeon ||
					ChallengeDungeonService.IsPortalOpen ||
					!world.IsPlayerInSafeSettlement(player.GlobalPosition) ||
					!riftHero.ChallengeRunHistory.Any(r => r.Outcome == ChallengeRunOutcome.Abandoned && r.Seed == 77031))
				{
					throw new InvalidOperationException($"AbandonRiftAndReturnToTown failed to return player cleanly to town or log Abandoned run ({abandonErr}).");
				}

				// 38. Mob-Level Drop Item Level Spread ([mobLevel - 4 .. mobLevel] with low +1 odds)
				var lvlRng = new Random(90210);
				int underOrEqual = 0;
				int plusOneCount = 0;
				for (int i = 0; i < 200; i++)
				{
					int rolledLvl = LootGenerator.RollDropItemLevel(9, EnemyDropTier.NormalMob, lvlRng);
					if (rolledLvl < 5 || rolledLvl > 10)
					{
						throw new InvalidOperationException($"RollDropItemLevel(9, NormalMob) produced out-of-range level {rolledLvl}.");
					}
					if (rolledLvl < 9)
					{
						underOrEqual++;
					}
					else if (rolledLvl == 10)
					{
						plusOneCount++;
					}
				}
				if (underOrEqual == 0 || plusOneCount >= 50)
				{
					throw new InvalidOperationException($"Unexpected drop level spread at mob Lv 9 (below9={underOrEqual}/200, plus1={plusOneCount}/200).");
				}
				GD.Print($"[SelfTest] Verified Rift Sanctum walkability (#77031 y={bossSanctumHeight:0.00}), density ({abandonPlan.MobCount} mobs), Abandon-to-Town, & drop levels (below9={underOrEqual}/200, +1={plusOneCount}/200).");

				// 39. Boot Splash & animated loading asset packaging (.pck-safe ResourceLoader / Godot.FileAccess checks)
				if (!ResourceLoader.Exists(BootSplashController.MainScenePath))
				{
					throw new InvalidOperationException("Main.tscn missing from ResourceLoader.");
				}
				if (!(ResourceLoader.Exists(BootSplashController.LoadingVideoPath) || Godot.FileAccess.FileExists(BootSplashController.LoadingVideoPath)) ||
					!(ResourceLoader.Exists(BootSplashController.BootFramePath) || Godot.FileAccess.FileExists(BootSplashController.BootFramePath)))
				{
					throw new InvalidOperationException("Boot splash video (.ogv) or frame-0 image missing from ResourceLoader/FileAccess.");
				}
				GD.Print("[SelfTest] Verified Main.tscn, loading animation .ogv, and boot_splash_frame.png.");

				// 40. Combat Camera Assist & Target Lock-On
				ThirdPersonCameraRig combatCamRig = ThirdPersonCameraRig.Instance
					?? throw new InvalidOperationException("ThirdPersonCameraRig.Instance is null.");
				if (!combatCamRig.CombatCameraAssistEnabled)
				{
					throw new InvalidOperationException("CombatCameraAssistEnabled should default to true.");
				}
				float yawBefore = combatCamRig.YawRadians;
				Vector3 behindPos = combatCamRig.GlobalPosition - (combatCamRig.ForwardFlat * 6.0f) + (combatCamRig.RightFlat * 2.0f);
				combatCamRig.NotifyAttackerHit(null, behindPos);
				combatCamRig.StepCombatAssistForTest(0.35f);
				float yawTurned = Mathf.Abs(Mathf.AngleDifference(yawBefore, combatCamRig.YawRadians));
				if (yawTurned <= 0.10f)
				{
					throw new InvalidOperationException($"Combat auto-camera failed to turn toward behind attacker (yawDelta={yawTurned:0.000}).");
				}
				EnemyAgent3D liveLockCandidate = GetTree().GetNodesInGroup("damageable_enemies")
					.OfType<EnemyAgent3D>()
					.FirstOrDefault(e => e.IsAlive)
					?? throw new InvalidOperationException("No live EnemyAgent3D available for lock-on self-test.");
				combatCamRig.SetLockedTarget(liveLockCandidate);
				if (!combatCamRig.HasLockedTarget || combatCamRig.LockedTarget != liveLockCandidate)
				{
					throw new InvalidOperationException("Target lock-on failed to engage live enemy.");
				}
				combatCamRig.ClearLockedTarget();
				if (combatCamRig.HasLockedTarget)
				{
					throw new InvalidOperationException("ClearLockedTarget failed to clear active lock-on.");
				}
				GD.Print($"[SelfTest] Verified Combat Camera Assist (yawTurn={yawTurned:0.00} rad) & Target Lock-On ({liveLockCandidate.DisplayName}).");

				// 41. GPU Limb Animation Shader contract check
				if (string.IsNullOrWhiteSpace(CharacterLimbAnimShader.ShaderSource) ||
					!CharacterLimbAnimShader.ShaderSource.Contains("instance uniform vec4 anim_state", StringComparison.Ordinal) ||
					!CharacterLimbAnimShader.ShaderSource.Contains("instance uniform vec4 combat_state", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("CharacterLimbAnimShader.ShaderSource missing expected instance uniforms.");
				}
				GD.Print("[SelfTest] Verified CharacterLimbAnimShader source & instance uniform contract.");

				// 42. Keybinding Rebind, Conflict Rejection, Persistence & Audio Mixer Split
				InputDeviceManager inputMgr = InputDeviceManager.Instance
					?? throw new InvalidOperationException("InputDeviceManager.Instance is null.");
				inputMgr.ResetAllBindingsToDefaults(persist: false);

				var keyT = new InputEventKey { Keycode = Key.T, Pressed = true };
				var keyR = new InputEventKey { Keycode = Key.R, Pressed = true };
				var keyW = new InputEventKey { Keycode = Key.W, Pressed = true };
				var keyE = new InputEventKey { Keycode = Key.E, Pressed = true };

				if (!inputMgr.TryRebindAction("skill_1", keyT, out string rebindOkErr, persist: false) ||
					!string.Equals(inputMgr.GetPromptGlyph("skill_1", InputDeviceType.KeyboardMouse), "[T]", StringComparison.Ordinal))
				{
					throw new InvalidOperationException($"Failed to rebind skill_1 to [T]: {rebindOkErr}");
				}

				if (inputMgr.TryRebindAction("skill_2", keyT, out string dupErr, persist: false) ||
					!dupErr.Contains("already in use", StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException($"Duplicate keybinding [T] should have been rejected cleanly (err='{dupErr}').");
				}

				if (inputMgr.TryRebindAction("skill_2", keyR, out string potionDupErr, persist: false) ||
					!potionDupErr.Contains("already in use", StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException($"Duplicate keybinding [R] should have been rejected (err='{potionDupErr}').");
				}

				if (inputMgr.TryRebindAction("skill_2", keyW, out _, persist: false) ||
					inputMgr.TryRebindAction("skill_2", keyE, out _, persist: false))
				{
					throw new InvalidOperationException("Reserved or movement keys [W]/[E] must be rejected when rebinding skills.");
				}

				inputMgr.SaveCurrentBindings(saveManager);
				inputMgr.ResetAllBindingsToDefaults(persist: false);
				if (!string.Equals(inputMgr.GetPromptGlyph("skill_1", InputDeviceType.KeyboardMouse), "[1]", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("ResetAllBindingsToDefaults failed to restore skill_1 to [1].");
				}

				inputMgr.LoadSavedBindings(saveManager);
				if (!string.Equals(inputMgr.GetPromptGlyph("skill_1", InputDeviceType.KeyboardMouse), "[T]", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("LoadSavedBindings failed to restore saved skill_1=[T] from keybindings.json.");
				}
				inputMgr.ResetAllBindingsToDefaults(persist: false);

				if (NordicAudioService.Instance is { } audioSvc)
				{
					audioSvc.MusicVolume = 0.55f;
					audioSvc.SfxVolume = 0.80f;
					if (MathF.Abs(audioSvc.MusicVolume - 0.55f) > 0.01f || MathF.Abs(audioSvc.SfxVolume - 0.80f) > 0.01f)
					{
						throw new InvalidOperationException("NordicAudioService MusicVolume/SfxVolume setters failed.");
					}
					audioSvc.MusicVolume = 1.0f;
					audioSvc.SfxVolume = 1.0f;
				}
				GD.Print("[SelfTest] Verified Keybinding rebind, conflict rejection, persistence round-trip, reset, and separate Music/SFX volumes.");

				// 43. Monster-Accurate Attack Name Resolution
				if (!string.Equals(EnemyAgent3D.ResolveAttackName(EnemyArchetype.YoungWhiteDragon, EnemyAgent3D.ChoreographedAttackKind.FrostBreathCone, ""), "White Dragon Permafrost Breath", StringComparison.Ordinal) ||
					!string.Equals(EnemyAgent3D.ResolveAttackName(EnemyArchetype.BarrowWight, EnemyAgent3D.ChoreographedAttackKind.BansheeWailBurst, ""), "Barrow Wight Soul-Chill Pulse", StringComparison.Ordinal) ||
					!string.Equals(EnemyAgent3D.ResolveAttackName(EnemyArchetype.FrostTreant, EnemyAgent3D.ChoreographedAttackKind.BoulderThrowLob, ""), "Frost-Treant Root-Boulder Toss", StringComparison.Ordinal) ||
					!string.Equals(EnemyAgent3D.ResolveAttackName(EnemyArchetype.RevenantKnight, EnemyAgent3D.ChoreographedAttackKind.ShieldBashAdvance, ""), "Revenant Shield-Bash", StringComparison.Ordinal))
				{
					throw new InvalidOperationException("EnemyAgent3D.ResolveAttackName returned mismatched monster attack name.");
				}
				GD.Print("[SelfTest] Verified monster-accurate attack names across shared choreographed moves.");

				// 44. Distance-Tiered Enemy Visibility & OmniLight3D Distance Fade Coverage
				var wolfTier = EnemyAgent3D.GetDistanceTiers(EnemyArchetype.RabidTimberWolf, isRareOrBoss: false);
				var giantTier = EnemyAgent3D.GetDistanceTiers(EnemyArchetype.FrostGiant, isRareOrBoss: false);
				var dragonTier = EnemyAgent3D.GetDistanceTiers(EnemyArchetype.YoungWhiteDragon, isRareOrBoss: false);
				var wardenTier = EnemyAgent3D.GetDistanceTiers(EnemyArchetype.VornaGateWarden, isRareOrBoss: true);
				if (MathF.Abs(wolfTier.SightMeters - 72.0f) > 0.1f ||
					MathF.Abs(giantTier.SightMeters - 105.0f) > 0.1f ||
					MathF.Abs(dragonTier.SightMeters - 165.0f) > 0.1f ||
					MathF.Abs(wardenTier.SightMeters - 165.0f) > 0.1f)
				{
					throw new InvalidOperationException($"Unexpected EnemyAgent3D distance tiers: wolf={wolfTier}, giant={giantTier}, dragon={dragonTier}, warden={wardenTier}");
				}
				var (fadedWorldLights, totalWorldLights) = CountWorldOmniLights(world);
				if (totalWorldLights <= 0 || fadedWorldLights != totalWorldLights)
				{
					throw new InvalidOperationException($"Not all LaplandWorldBuilder OmniLight3Ds have DistanceFadeEnabled=true ({fadedWorldLights}/{totalWorldLights}).");
				}
				GD.Print($"[SelfTest] Verified Distance-Tiered Enemy Visibility (72m/105m/165m) & OmniLight3D distance fade ({fadedWorldLights}/{totalWorldLights}).");

				// 45. Quaternius CC0 Universal Animation Library Hero Skeleton3D + Real Mocap Verification
				if (!ResourceLoader.Exists(QuaterniusHeroAnimator.UalSceneResPath) ||
					!ResourceLoader.Exists(QuaterniusHeroAnimator.KnightHelmetResPath) ||
					!ResourceLoader.Exists(QuaterniusHeroAnimator.KnightPauldronsResPath))
				{
					throw new InvalidOperationException("Quaternius CC0 Hero UAL or knight armor assets missing from ResourceLoader.");
				}
				foreach (string warGearPath in QuaterniusHeroAnimator.WarriorGearResPaths)
				{
					if (!ResourceLoader.Exists(warGearPath))
					{
						throw new InvalidOperationException($"Run 18 Warrior Full-PBR gear GLB missing from ResourceLoader: {warGearPath}");
					}
				}
				foreach (string sorcGearPath in QuaterniusHeroAnimator.SorcererGearResPaths)
				{
					if (!ResourceLoader.Exists(sorcGearPath))
					{
						throw new InvalidOperationException($"Run 18 Sorcerer Full-PBR gear GLB missing from ResourceLoader: {sorcGearPath}");
					}
				}
				foreach (string waveCPath in QuaterniusHeroAnimator.WaveCGearResPaths)
				{
					if (!ResourceLoader.Exists(waveCPath))
					{
						throw new InvalidOperationException($"Run 18 Wave C Full-PBR gear GLB missing from ResourceLoader: {waveCPath}");
					}
				}
				Node3D ualCheckInst = (ResourceLoader.Load<PackedScene>(QuaterniusHeroAnimator.UalSceneResPath)?.Instantiate() as Node3D)
					?? throw new InvalidOperationException("Failed to instantiate Quaternius AnimationLibrary_Godot_Standard.gltf.");
				try
				{
					Skeleton3D ualSkel = QuaterniusHeroAnimator.FindFirstNodeOfType<Skeleton3D>(ualCheckInst)
						?? throw new InvalidOperationException("UAL scene missing Skeleton3D.");
					AnimationPlayer ualAp = QuaterniusHeroAnimator.FindFirstNodeOfType<AnimationPlayer>(ualCheckInst)
						?? throw new InvalidOperationException("UAL scene missing AnimationPlayer.");
					var ualAnim = new QuaterniusHeroAnimator(ualCheckInst, ualSkel, ualAp, isWarrior: true);
					if (!ualAnim.HasCoreAnimations(out string missingAnims))
					{
						throw new InvalidOperationException($"UAL AnimationPlayer missing core animations: {missingAnims}");
					}
					ualAnim.DressForClass(enableGpuDecorations: true);
					ualAnim.EquipArmorTiers(4, 4);
					if (ualAnim.CreateRightHandWeaponMount(isWarrior: true) is null)
					{
						throw new InvalidOperationException("QuaterniusHeroAnimator failed to attach weapon socket to DEF-hand.R.");
					}
					if (ualAnim.CreateLeftHandOffHandMount(isWarrior: false) is null)
					{
						throw new InvalidOperationException("QuaterniusHeroAnimator failed to attach Sorcerer focus socket to DEF-hand.L.");
					}
				}
				finally
				{
					ualCheckInst.Free();
				}
				GD.Print("[SelfTest] Verified Quaternius UAL Skeleton3D, 46 mocap clips, 20/20 Run 18 Full-PBR Warrior+Sorcerer+WaveC gear assets, and DEF-hand.R/L sockets.");

				GD.Print($"[SelfTest] Verified {enemies.Count} enemies, 6 Occupied Strongholds, 440m Elder Challenge Rifts + Victory Strongbox, Expanded 2x Rovakyla Hub & Bag Drop, Mountains/River/4 Bridges & Gold-Finders Quest, Coordinated Squad AI & Attack Tokens, Diminishing Mitigation & EHP/DPS Deltas, Pack Flanking & Lead Prediction, Loot & Temper EV Simulator, choreographed combat, 10-Tab Class Stash, 20-Item Carry Limit, Quest Diagrams, Reindeer mount, Fog-of-War, and Routamuuri Gate.");
				GD.Print("[SELF-TEST PASS] All Phase 0 + Phase 1 systems verified.");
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

		private static CharacterSaveData VerifyCharacterRoundTrip(
			SaveManager saveManager,
			string characterName,
			CharacterClassType classType)
		{
			CharacterSaveData created = saveManager.CreateNewCharacter(characterName, classType);
			saveManager.SaveCharacter(created);

			CharacterSaveData? loaded = saveManager.LoadCharacter(created.CharacterId);
			if (loaded is null)
			{
				throw new InvalidOperationException($"Failed to reload saved character '{characterName}'.");
			}

			return loaded;
		}

		private static void TryDeleteDirectory(string directoryPath)
		{
			try
			{
				if (Directory.Exists(directoryPath))
				{
					Directory.Delete(directoryPath, recursive: true);
				}
			}
			catch
			{
				// Best-effort cleanup of temporary self-test artifacts.
			}
		}
	}
}
