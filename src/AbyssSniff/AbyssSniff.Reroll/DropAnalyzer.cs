using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using AbyssSniff.Patches;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Project.Ingame.Exploration.AreaState;
using Project.Master;
using Project.Nether;
using Project.Nether.FloorSelection;
using Project.Title;
using UnityEngine;
using UnityEngine.SceneManagement;

using Object = UnityEngine.Object;

namespace AbyssSniff.Reroll;

public static class DropAnalyzer
{
	private static RerollConfig _config;

	private static int _rerollCount;

	private static readonly string DmmLaunchUrl = "dmmgameplayer://play/ACL/dotabyss_x_cl/cl/win";

	private static readonly string RestartScript = Plugin.DataPath("reroll_restart.bat");

	private static volatile bool _evaluateGateOpen;

	private static bool _netherReloadPending;

	private static bool _netherTransitionPending;

	private static float _netherRollResponseRt = -1f;

	private static bool _explorationInPlaceReroll;

	public static volatile bool ForgePendingClear;

	public static string ForgeDropItems = "";

	public static string ForgeDestroyedEnemies = "";

	public static volatile int LastQuestType = -1;

	public static volatile int LastQuestId = -1;

	private static int _defeatAttempts;

	private const int MaxDefeatAttempts = 25;

	private static float _defeatMgrActiveSince = -1f;

	public static bool RequireRank5 => ExplorationFilter.MinRank >= 5;

	private static string MarkerPath => Plugin.DataPath("REROLL_MARKER");

	public static void ToggleRank5()
	{
		try
		{
			ExplorationFilter.ToggleRank5();
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("ToggleRank5: " + ex.Message);
		}
	}

	public static void Initialize()
	{
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected O, but got Unknown
		_config = RerollConfig.Load();
		CharacterFixes.Initialize(_config);
		Plugin.ConsoleLogEnabled = _config.console_log_enabled;
		ManualLogSource log = Plugin.Log;
		bool flag = default(bool);
		BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(80, 1, out flag);
		if (flag)
		{
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[AbyssSniff] console log: ");
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(_config.console_log_enabled ? "ON" : "OFF");
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" | disk log + packet dumps: disabled in public release");
		}
		log.LogInfo(val);
		Plugin.LogBoth($"[Reroll] Config: enabled={_config.enabled}, mode={_config.mode}, filters={_config.desired_drops.Count}");
		foreach (DropFilter desired_drop in _config.desired_drops)
		{
			Plugin.LogBoth($"[Reroll]   Filter: content_type={desired_drop.content_type} content_id={desired_drop.content_id} min_amount={desired_drop.min_amount} comment={desired_drop.comment}");
		}
		if (_config.quest_drop_targets != null && _config.quest_drop_targets.Count > 0)
		{
			Plugin.LogBoth($"[Reroll] Quest targets ({_config.quest_drop_targets.Count}) — these REPLACE all other gates, but ONLY for their own quest_id:");
			foreach (QuestDropTarget quest_drop_target in _config.quest_drop_targets)
			{
				Plugin.LogBoth($"[Reroll]   qid={quest_drop_target.quest_id} qt={quest_drop_target.quest_type?.ToString() ?? "any"} filters={quest_drop_target.desired_drops?.Count ?? 0} ({quest_drop_target.comment})");
				if (quest_drop_target.desired_drops == null)
				{
					continue;
				}
				foreach (DropFilter desired_drop2 in quest_drop_target.desired_drops)
				{
					Plugin.LogBoth($"[Reroll]     ct={Fmt(desired_drop2.content_type)} id={Fmt(desired_drop2.content_id)} min_count={desired_drop2.min_count ?? 1} ({desired_drop2.comment})");
				}
			}
		}
		_evaluateGateOpen = true;
		_explorationInPlaceReroll = false;
		AutoPlayer.RetryChallenge = false;
		AutoPlayer.ResetLandingSignals();
		AutoPlayer.WaitingForResume = false;
		try
		{
			if (File.Exists(MarkerPath))
			{
				ArmLandingGate("REROLL_MARKER relaunch");
				File.Delete(MarkerPath);
				Plugin.WarnBoth("[Reroll] REROLL_MARKER found — reroll relaunch.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Reroll] Marker check failed: " + ex.Message);
		}
		MainThreadDispatcher.Init();
		RerollToggles.Initialize(_config.enabled, _config.force_chain_auto_enabled);
		ExplorationFilter.Initialize(_config.exploration_min_rarity);
		ForceChainAuto.Configure(_config.force_chain_min_mana, _config.force_chain_require_full_chain, _config.force_chain_min_chain_num, _config.force_chain_cooldown_sec, _config.force_chain_allow_names);
		NetherRoute.Configure(_config.nether_route_overlay, _config.nether_route_console, _config.nether_strong_floor_types, _config.nether_secondary_floor_types);
		NetherRoute.LoadMasterTypes();
		NetherCheckpointPatch.Configure(_config.nether_checkpoint_override_floor);
		NetherAutoPather.Init(_config.nether_autopath_enabled, _config.nether_autopath_settle_sec);
		NetherBuffPicker.Configure(_config.nether_autobuff_mode, _config.nether_safe_code_cap, _config.nether_auto_next);
		NetherBuffPicker.ConfigureStrategy(_config.nether_buff_lease_first, _config.nether_buff_purple_needs_safe_lead, _config.nether_buff_safe_lead_required, _config.nether_buff_balance_rush_impact, _config.nether_buff_build_safe_lead_for_purple, _config.nether_buff_purple_first_until_erosion, _config.nether_buff_block_code_ids, _config.nether_buff_colour_priority_anti, _config.nether_buff_colour_priority_no_anti);
		NetherBuffPicker.LoadCatalog();
		if (_config.nether_rules != null && _config.nether_rules.Count > 0)
		{
			Plugin.LogBoth($"[Reroll] Nether rules ({_config.nether_rules.Count}) [gold>=r{_config.nether_gold_min_rarity}, red>=r{_config.nether_red_min_rarity}]:");
			foreach (NetherRule nether_rule in _config.nether_rules)
			{
				Plugin.LogBoth($"[Reroll]   L{nether_rule.floor_min}-{nether_rule.floor_max} types[{string.Join(",", nether_rule.floor_types)}] gold>={nether_rule.pass_gold_count} red>={nether_rule.pass_red_count} ids[{string.Join(",", nether_rule.pass_content_ids)}] cap={nether_rule.reroll_attempt_cap} equipCt={nether_rule.equip_content_type?.ToString() ?? "any"} ({nether_rule.comment})");
				if (nether_rule.pass_requirements == null)
				{
					continue;
				}
				foreach (NetherDropRequirement pass_requirement in nether_rule.pass_requirements)
				{
					Plugin.LogBoth($"[Reroll]     REQ need>={((pass_requirement.min_total <= 0) ? 1 : pass_requirement.min_total)} of [{string.Join(",", pass_requirement.content_ids ?? new List<int>())}] must-include[{string.Join(",", pass_requirement.require_any_of ?? new List<int>())}] countAmount={pass_requirement.count_amount} ({pass_requirement.comment})");
				}
			}
		}
		if (_config.auto_play)
		{
			AutoPlayer.Init(_config.auto_click_labels, _config.center_click_labels, _config.auto_click_delay_sec, _config.idle_center_click_sec, _config.center_click_y_frac);
			AutoPlayer.ConfigureErrorThrottle(_config.error_slow_click_sec, _config.error_slow_window_sec);
			AutoPlayer.ConfigureRetry(_config.exploration_retry_settle_sec);
			AutoPlayer.ConfigureClearReentry(_config.clear_reentry_via_retry_call, _config.clear_reentry_settle_sec);
			AutoPlayer.ConfigureStaminaGuard(_config.stamina_guard_enabled);
			Plugin.LogBoth(_evaluateGateOpen ? "[Reroll] Auto-play enabled — landing gate starts OPEN; title/GAME START detection will arm 復帰 waiting only when needed." : "[Reroll] Auto-play enabled — landing gate is already ARMED by a confirmed reload/relaunch flow.");
		}
		BattleDeathWatcher.Initialize();
		BattleDeathWatcher.ResetForNewBattle();
	}

	public static void ArmLandingGate(string source)
	{
		_evaluateGateOpen = false;
		AutoPlayer.ResetLandingSignals();
		AutoPlayer.WaitingForResume = true;
		Plugin.WarnBoth("[Reroll] Landing gate ARMED (" + source + ") — waiting for 復帰 click or main screen before evaluating Nether start-battle.");
	}

	public static void ConfirmMainScreenWithoutResume()
	{
		if (AutoPlayer.WaitingForResume && !AutoPlayer.ResumeSeen && AutoPlayer.MainScreenSeen)
		{
			_evaluateGateOpen = true;
			AutoPlayer.WaitingForResume = false;
			Plugin.WarnBoth("[Reroll] Landing gate OPEN (main screen settled; no 復帰 dialog) — cleared WaitingForResume for a fresh stage entry.");
		}
	}

	public static void CheckResponse(byte[] data)
	{
		byte[] bytes = Encoding.UTF8.GetBytes("stage_detail");
		int num = FindBytes(data, bytes);
		if (num < 0)
		{
			return;
		}
		string text = ExtractMsgpackString(data, num + bytes.Length);
		if (text == null || (!text.Contains("floor_parts") && !text.Contains("\"drops\"")))
		{
			return;
		}
		int num2 = ExtractQuestType(data);
		int num3 = ExtractQuestId(data);
		LastQuestType = num2;
		LastQuestId = num3;
		BattleDeathWatcher.ResetForNewBattle();
		bool flag = text.Contains("\"defensive_object\"");
		bool flag2 = flag && _config.chapter_disaster_quest_ids != null && _config.chapter_disaster_quest_ids.Contains(num3);
		bool flag3 = flag && !flag2 && _config.event_disaster_quest_ids != null && _config.event_disaster_quest_ids.Contains(num3);
		bool flag4 = num2 == 110 || num2 == 111;
		bool flag5 = num2 == 4 || flag2 || flag3;
		bool flag6 = !flag4 && !flag5 && !flag;
		bool flag7 = flag && !flag5;
		string text2 = (flag4 ? "NETHER(深淵)" : (flag2 ? $"CHAPTER-DISASTER(章節災厄 qid={num3})" : (flag3 ? $"EVENT-DISASTER(活動災厄 qid={num3})" : ((num2 == 4) ? "DISASTER(災厄)" : (flag7 ? $"DEFEND-NO-TARGET(防衛戰 qid={num3}, 無紀念碑池)" : ((num2 == 5) ? "EXPLORATION(探索)" : $"NON-NETHER(qt={num2})"))))));
		if (flag4 && _netherTransitionPending)
		{
			Plugin.WarnBoth("[Reroll] Ignoring duplicate NETHER start-battle while floor-selection transition is still pending.");
			return;
		}
		DpsProbePatch.Reset($"auto new stage qt={num2} qid={num3}");
		Plugin.LogBoth("============================================================");
		Plugin.LogBoth("[Reroll] >>> BATTLE RESPONSE DETECTED — " + text2 + " <<<");
		Plugin.LogBoth("============================================================");
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			if (!rootElement.TryGetProperty("drops", out var value))
			{
				Plugin.WarnBoth("[Reroll] No 'drops' field in stage_detail");
				return;
			}
			List<DropInfo> list = new List<DropInfo>();
			foreach (JsonElement item2 in value.EnumerateArray())
			{
				JsonElement value2;
				JsonElement value3;
				JsonElement value4;
				DropInfo item = new DropInfo
				{
					sid = item2.GetProperty("sid").GetInt32(),
					content_id = item2.GetProperty("content_id").GetInt32(),
					content_type = item2.GetProperty("content_type").GetInt32(),
					amount = item2.GetProperty("amount").GetInt32(),
					rarity_level = (item2.TryGetProperty("rarity_level", out value2) ? value2.GetInt32() : 0),
					bonus_type = (item2.TryGetProperty("bonus_type", out value3) ? value3.GetInt32() : 0),
					is_rare_drop = (item2.TryGetProperty("is_rare_drop", out value4) ? value4.GetInt32() : 0)
				};
				list.Add(item);
			}
			Plugin.LogBoth($"[Reroll] Total drops: {list.Count}");
			foreach (DropInfo item3 in list)
			{
				Plugin.LogBoth($"[Reroll]   content_type={item3.content_type} content_id={item3.content_id} amount={item3.amount} rarity_level={item3.rarity_level} rare={item3.is_rare_drop} bonus={item3.bonus_type}");
			}
			if (rootElement.TryGetProperty("enemies", out var value5))
			{
				foreach (JsonElement item4 in value5.EnumerateArray())
				{
					if (!item4.TryGetProperty("drops", out var value6) || value6.GetArrayLength() <= 0)
					{
						continue;
					}
					List<int> list2 = new List<int>();
					foreach (JsonElement item5 in value6.EnumerateArray())
					{
						list2.Add(item5.GetInt32());
					}
					Plugin.LogBoth($"[Reroll]   Enemy sid={item4.GetProperty("sid")} carries drop sids: [{string.Join(", ", list2)}]");
				}
			}
			SaveDropsSummary(list);
			if (flag7)
			{
				Plugin.WarnBoth("[Reroll] " + text2 + ": defend battle not in chapter_disaster_quest_ids — no monument to farm here, ignoring (no reroll). (煉獄のモニュメント only drops on the higher-difficulty battles configured in chapter_disaster_quest_ids.)");
				AutoPlayer.WaitingForResume = false;
				return;
			}
			if (flag6 || flag5)
			{
				Plugin.LogBoth("[Reroll] " + text2 + ": no cached replay for non-Nether → evaluating this start-battle directly.");
			}
			else if (_netherReloadPending)
			{
				_netherReloadPending = false;
				Plugin.WarnBoth("[Reroll] " + text2 + ": nether_reload re-entry — no cached replay, evaluating this roll directly.");
			}
			else if (!_evaluateGateOpen)
			{
				if (!(AutoPlayer.ResumeSeen ? AutoPlayer.ResumeRequested : AutoPlayer.MainScreenSeen))
				{
					Plugin.WarnBoth($"[Reroll] Ignoring {text2} start-battle — cached auto-fetch during loading (resumeSeen={AutoPlayer.ResumeSeen}, resumeRequested={AutoPlayer.ResumeRequested}, mainScreenSeen={AutoPlayer.MainScreenSeen}). Waiting for 再開する click or main screen before evaluating.");
					return;
				}
				_evaluateGateOpen = true;
				Plugin.WarnBoth($"[Reroll] Landing gate OPEN ({(AutoPlayer.ResumeSeen ? "復歸 clicked" : "main screen reached")}) — this {text2} roll is deliberate → evaluating.");
			}
			AutoPlayer.WaitingForResume = false;
			if (!RerollToggles.Master)
			{
				Plugin.LogBoth("[Reroll] 總開關 OFF（右上角面板；初值＝config.enabled）— log only，不 reroll。");
				return;
			}
			RerollToggles.Kind k = (flag4 ? RerollToggles.Kind.Nether : (flag5 ? RerollToggles.Kind.Disaster : RerollToggles.Kind.Exploration));
			if (!RerollToggles.Get(k))
			{
				Plugin.WarnBoth($"[Reroll] {RerollToggles.Label(k)} reroll 開關 OFF（右上角面板）— {text2} 只判定+log，不 reroll。");
				_rerollCount = 0;
				if (_config.auto_play)
				{
					AutoPlayer.Enabled = true;
				}
				return;
			}
			if (flag4 && _config.nether_min_reroll_floor > 0 && NetherRoute.LastBattleLevel >= 0 && NetherRoute.LastBattleLevel < _config.nether_min_reroll_floor)
			{
				Plugin.WarnBoth($"[Reroll] NETHER floor L{NetherRoute.LastBattleLevel} < min_reroll_floor {_config.nether_min_reroll_floor} — early floor, PASS (no reroll, climb through).");
				_rerollCount = 0;
				if (_config.auto_play)
				{
					AutoPlayer.Enabled = true;
				}
				return;
			}
			if (flag4 && _config.nether_reroll_only_floor_types != null && _config.nether_reroll_only_floor_types.Count > 0 && FindNetherRule(NetherRoute.LastBattleLevel, NetherRoute.LastBattleType) == null)
			{
				int lastBattleType = NetherRoute.LastBattleType;
				if (lastBattleType == -1)
				{
					Plugin.WarnBoth("[Reroll] NETHER floor type unknown (open the nether map once so it's captured) — evaluating normally.");
				}
				else if (!_config.nether_reroll_only_floor_types.Contains(lastBattleType))
				{
					Plugin.WarnBoth($"[Reroll] NETHER floor type {lastBattleType} not reroll-worthy (only {string.Join(",", _config.nether_reroll_only_floor_types)} are) " + "— non-強敵/ボス gold≈0.2% max 1, rerolling would loop forever → PASS, no reroll.");
					_rerollCount = 0;
					if (_config.auto_play)
					{
						AutoPlayer.Enabled = true;
					}
					return;
				}
			}
			if (CheckFilters(list, flag6, flag5, flag2, flag4, flag3))
			{
				Plugin.LogBoth("************************************************************");
				Plugin.LogBoth("[Reroll] *** MATCH FOUND! Letting battle proceed. ***");
				Plugin.LogBoth("************************************************************");
				_rerollCount = 0;
				if (flag6)
				{
					if (_config.exploration_forge_full_clear)
					{
						ArmFullClearForge(rootElement);
					}
					_explorationInPlaceReroll = true;
					AutoPlayer.RetryChallenge = true;
				}
				else
				{
					AutoPlayer.RetryChallenge = false;
				}
				if (_config.auto_play)
				{
					AutoPlayer.Enabled = true;
				}
				Plugin.LogBoth("[Reroll] MATCH claimed — automation stays ALIVE; non-Nether will 再挑戦 to keep farming the same stage.");
				return;
			}
			_rerollCount++;
			Plugin.WarnBoth($"[Reroll] No match (attempt #{_rerollCount}). Mode: {_config.mode}");
			ExecuteRerollBranch(flag6, flag5);
		}
		catch (Exception value7)
		{
			Plugin.ErrorBoth($"[Reroll] Parse error: {value7}");
		}
	}

	private static void ExecuteRerollBranch(bool flag6, bool flag5)
	{
		if (flag5)
		{
			if (_config.disaster_reroll_mode == "retreat")
			{
				float disaster_retreat_delay_sec = _config.disaster_retreat_delay_sec;
				Plugin.WarnBoth($"[Reroll] DISASTER retreat-reroll: starting UI retreat sequence in {disaster_retreat_delay_sec}s (attempt #{_rerollCount}) — no attempt consumed.");
				MainThreadDispatcher.ScheduleOnMainThread(delegate
				{
					if (!RerollToggles.Master || !RerollToggles.Disaster)
					{
						Plugin.WarnBoth("[Reroll] 災厄 reroll 開關在等待期間被關掉 — 取消這次撤退。");
					}
					else
					{
						AutoPlayer.StartDisasterReroll();
					}
				}, disaster_retreat_delay_sec);
			}
			else
			{
				Plugin.WarnBoth("[Reroll] DISASTER: disaster_reroll_mode is not \"retreat\" — log only, retreat manually to reroll.");
			}
		}
		else if (flag6 && _config.exploration_reroll_mode == "defeat")
		{
			bool flag8 = !_explorationInPlaceReroll;
			float num4 = (flag8 ? _config.exploration_defeat_resume_delay_sec : _config.exploration_defeat_delay_sec);
			Plugin.WarnBoth($"[Reroll] EXPLORATION defeat-reroll: scheduling party-wipe defeat in {num4}s ({(flag8 ? "post-復歸" : "in-place")}, attempt #{_rerollCount})...");
			_defeatAttempts = 0;
			_defeatMgrActiveSince = -1f;
			_explorationInPlaceReroll = true;
			AutoPlayer.RetryChallenge = true;
			if (_config.auto_play)
			{
				AutoPlayer.Enabled = true;
			}
			MainThreadDispatcher.ScheduleOnMainThread(delegate
			{
				if (!RerollToggles.Master || !RerollToggles.Exploration)
				{
					Plugin.WarnBoth("[Reroll] 探索 reroll 開關在等待期間被關掉 — 取消這次全滅。");
					AutoPlayer.RetryChallenge = false;
				}
				else
				{
					TriggerExplorationDefeat();
				}
			}, num4);
		}
		else if (_config.mode == "scene_reload")
		{
			Plugin.WarnBoth($"[Reroll] SCENE_RELOAD: Scheduling Boot scene load (attempt #{_rerollCount})...");
			ArmLandingGate("scene_reload → Boot");
			WriteMarker();
			int attempt = _rerollCount;
			MainThreadDispatcher.ScheduleOnMainThread(delegate
			{
				try
				{
					Plugin.LogBoth($"[Reroll] Loading Boot scene now (attempt #{attempt})...");
					SceneManager.LoadScene("Boot");
					Plugin.LogBoth("[Reroll] Boot scene load triggered on main thread.");
				}
				catch (Exception value8)
				{
					Plugin.ErrorBoth($"[Reroll] SceneManager.LoadScene failed: {value8}");
					Plugin.WarnBoth("[Reroll] Fallback: restarting process...");
					RestartViaDmm();
				}
			}, 1.5f);
		}
		else if (_config.mode == "nether_reload")
		{
			float num5 = Math.Max(0f, _config.nether_return_delay_sec);
			float num6 = Math.Max(num5, _config.reload_delay_sec);
			Plugin.WarnBoth($"[Reroll] NETHER_RELOAD: return to floor selection in {num5:0.0}s; hold re-entry for {num6:0.0}s total (attempt #{_rerollCount}).");
			_netherReloadPending = true;
			_netherTransitionPending = true;
			MarkNetherRollResponse();
			NetherAutoPather.SuppressFor(num6);
			if (_config.auto_play)
			{
				AutoPlayer.Enabled = true;
			}
			AutoPlayer.ArmNetherErrorWatch(30f);
			MainThreadDispatcher.ScheduleOnMainThread(TransitionNetherFloorSelection, num5);
		}
		else if (_config.mode == "title_reload")
		{
			Plugin.WarnBoth($"[Reroll] TITLE_RELOAD: returning to title scene in-process (attempt #{_rerollCount})...");
			ArmLandingGate("title_reload");
			_explorationInPlaceReroll = false;
			AutoPlayer.RetryChallenge = false;
			if (_config.auto_play)
			{
				AutoPlayer.Enabled = true;
			}
			MainThreadDispatcher.ScheduleOnMainThread(ChangeToTitleLoadingScene, _config.reload_delay_sec);
		}
		else if (_config.mode == "restart")
		{
			Plugin.WarnBoth($"[Reroll] RESTART: Relaunching via DMM (attempt #{_rerollCount})...");
			WriteMarker();
			Task.Delay(1000).ContinueWith(delegate
			{
				RestartViaDmm();
			});
		}
		else if (_config.mode == "auto_reroll")
		{
			Plugin.WarnBoth("[Reroll] AUTO-REROLL: Closing game in 2 seconds...");
			WriteMarker();
			Task.Delay(2000).ContinueWith(delegate
			{
				Environment.Exit(0);
			});
		}
	}

	public static void OnNetherCharacterDied(string characterName)
	{
		try
		{
			if (_config == null)
			{
				return;
			}
			if (!RerollToggles.Master || !RerollToggles.Nether)
			{
				Plugin.LogBoth($"[DeathWatch] NETHER character died ({characterName}) — reroll toggle OFF, no action.");
				return;
			}
			if (LastQuestType != 110 && LastQuestType != 111)
			{
				Plugin.LogBoth($"[DeathWatch] character died ({characterName}) but quest_type={LastQuestType} is not NETHER — ignored (death reroll only applies to the two Nether modes).");
				return;
			}
			_rerollCount++;
			Plugin.WarnBoth($"[Reroll] NETHER character died ({characterName}) — trigger reroll (attempt #{_rerollCount}, mode={_config.mode}); same action as no-match reroll.");
			ExecuteRerollBranch(flag6: false, flag5: false);
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth("[DeathWatch] NETHER death reroll failed: " + value);
		}
	}

	private static void ChangeToTitleLoadingScene()
	{
		try
		{
			Plugin.LogBoth("[Reroll] Invoking Project.Title.TopScene.ChangeToTitleLoadingScene()...");
			Project.Title.TopScene.ChangeToTitleLoadingScene();
			Plugin.LogBoth("[Reroll] ChangeToTitleLoadingScene() returned — title transition started.");
			AutoPlayer.SuppressClicksFor(_config.post_reload_grace_sec);
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth($"[Reroll] ChangeToTitleLoadingScene failed: {value}");
			Plugin.WarnBoth("[Reroll] Fallback: restarting process via DMM...");
			WriteMarker();
			RestartViaDmm();
		}
	}

	public static void BailViaExplorationDefeat()
	{
		if (_config == null)
		{
			Plugin.ErrorBoth("[Bail] Config not loaded — cannot bail.");
			return;
		}
		_defeatAttempts = 0;
		_defeatMgrActiveSince = -1f;
		Plugin.WarnBoth("[Bail] Scheduling ResultDefeat() to leave the battle (QUEST FAILED → exit normally).");
		MainThreadDispatcher.ScheduleOnMainThread(TriggerExplorationDefeat, 0.3f);
	}

	private static void TriggerExplorationDefeat()
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		try
		{
			Plugin.LogBoth("[Reroll] TriggerExplorationDefeat: entered — locating manager...");
			ExplorationAreaManager val = FindExplorationAreaManager();
			if ((Object)val == (Object)null)
			{
				_defeatMgrActiveSince = -1f;
				_defeatAttempts++;
				if (_defeatAttempts <= 25)
				{
					if (_defeatAttempts == 1 || _defeatAttempts % 5 == 0)
					{
						Plugin.WarnBoth($"[Reroll] Battle not ready (no active manager) — try #{_defeatAttempts}/{25}, retrying in 1s...");
					}
					MainThreadDispatcher.ScheduleOnMainThread(TriggerExplorationDefeat, 1f);
				}
				else
				{
					Plugin.ErrorBoth("[Reroll] Battle never became ready after retries — could not trigger defeat. (Battle may not have entered, or type moved.)");
				}
				return;
			}
			float time = Time.time;
			if (_defeatMgrActiveSince < 0f)
			{
				_defeatMgrActiveSince = time;
			}
			float num = time - _defeatMgrActiveSince;
			if (num < _config.exploration_defeat_ready_settle_sec)
			{
				_defeatAttempts++;
				Plugin.LogBoth($"[Reroll] Manager active {num:0.0}s/{_config.exploration_defeat_ready_settle_sec:0.0}s settle — waiting for FSM init before querying area (try #{_defeatAttempts})...");
				MainThreadDispatcher.ScheduleOnMainThread(TriggerExplorationDefeat, 1f);
				return;
			}
			Plugin.LogBoth($"[Reroll] TriggerExplorationDefeat: manager active {num:0.0}s (settled) — querying area...");
			bool flag = false;
			try
			{
				flag = val.GetCurrentArea() != null;
			}
			catch
			{
				flag = false;
			}
			if (!flag)
			{
				_defeatAttempts++;
				if (_defeatAttempts <= 25)
				{
					if (_defeatAttempts % 5 == 0)
					{
						Plugin.WarnBoth($"[Reroll] Manager active but area not ready — try #{_defeatAttempts}/{25}, retrying in 1s...");
					}
					MainThreadDispatcher.ScheduleOnMainThread(TriggerExplorationDefeat, 1f);
				}
				else
				{
					Plugin.ErrorBoth("[Reroll] Area never became ready after retries — could not trigger defeat.");
				}
			}
			else
			{
				Plugin.LogBoth($"[Reroll] Battle ready (area active, after {_defeatAttempts} readiness poll(s)) — invoking ResultDefeat() (genuine party-wipe, no attempt deducted)...");
				val.ResultDefeat();
				Plugin.LogBoth("[Reroll] ResultDefeat() returned — defeat sequence started.");
				_defeatAttempts = 0;
			}
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth($"[Reroll] TriggerExplorationDefeat failed: {value}");
		}
	}

	private static ExplorationAreaManager FindExplorationAreaManager()
	{
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Expected O, but got Unknown
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Expected O, but got Unknown
		try
		{
			Plugin.LogBoth("[Reroll] FindExplorationAreaManager: resolving type + scanning objects...");
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<ExplorationAreaManager>());
			if (val == null)
			{
				return null;
			}
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			Plugin.LogBoth($"[Reroll] FindExplorationAreaManager: {length} candidate object(s).");
			for (int i = 0; i < length; i++)
			{
				ExplorationAreaManager val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<ExplorationAreaManager>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					if ((Object)((Component)val2).gameObject != (Object)null && ((Component)val2).gameObject.activeInHierarchy)
					{
						return val2;
					}
				}
				catch
				{
				}
			}
			return null;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Reroll] FindExplorationAreaManager: " + ex.Message);
			return null;
		}
	}

	public static void MarkNetherRollResponse()
	{
		_netherRollResponseRt = Time.realtimeSinceStartup;
	}

	private static string DescribeSceneState()
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			int sceneCount = SceneManager.sceneCount;
			List<string> list = new List<string>();
			for (int i = 0; i < sceneCount; i++)
			{
				Scene sceneAt = SceneManager.GetSceneAt(i);
				list.Add(sceneAt.name + (sceneAt.isLoaded ? "" : "(LOADING)"));
			}
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(29, 3);
			defaultInterpolatedStringHandler.AppendLiteral("scenes[");
			defaultInterpolatedStringHandler.AppendFormatted(string.Join(",", list));
			defaultInterpolatedStringHandler.AppendLiteral("] active='");
			Scene activeScene = SceneManager.GetActiveScene();
			defaultInterpolatedStringHandler.AppendFormatted(activeScene.name);
			defaultInterpolatedStringHandler.AppendLiteral("' battleHud=");
			defaultInterpolatedStringHandler.AppendFormatted(AutoPlayer.IsBattleUiLive() ? "LIVE" : "-");
			return defaultInterpolatedStringHandler.ToStringAndClear();
		}
		catch (Exception ex)
		{
			return "scene-probe failed: " + ex.Message;
		}
	}

	private static void TransitionNetherFloorSelection()
	{
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			float value = ((_netherRollResponseRt < 0f) ? (-1f) : (Time.realtimeSinceStartup - _netherRollResponseRt));
			Plugin.WarnBoth($"[NRProbe] PRE-transition t={value:0.00}s after roll — {DescribeSceneState()}");
			Plugin.LogBoth("[Reroll] Invoking Project.Nether.NetherUtility.TransitionNetherFloorSelectionScene()...");
			NetherUtility.TransitionNetherFloorSelectionScene(GetCurrentNetherTypeOrNether1(), false, (NetherSkipRewardsModel)null);
			Plugin.LogBoth("[Reroll] TransitionNetherFloorSelectionScene() returned — back to floor map.");
			Plugin.WarnBoth("[NRProbe] POST-transition — " + DescribeSceneState());
		}
		catch (Exception value2)
		{
			Plugin.ErrorBoth($"[Reroll] TransitionNetherFloorSelectionScene failed: {value2}");
		}
		finally
		{
			_netherTransitionPending = false;
		}
	}

	public static void NetherFallbackTitleReload(string reason)
	{
		if (_config != null)
		{
			Plugin.WarnBoth("[Reroll] NETHER fallback → TITLE reload (" + reason + ") — 復帰 flow will re-land and re-evaluate.");
			_netherTransitionPending = false;
			_netherReloadPending = false;
			ArmLandingGate("Nether fallback title reload: " + reason);
			_explorationInPlaceReroll = false;
			AutoPlayer.RetryChallenge = false;
			if (_config.auto_play)
			{
				AutoPlayer.Enabled = true;
			}
			MainThreadDispatcher.ScheduleOnMainThread(ChangeToTitleLoadingScene, 2f);
		}
	}

	public static void MoveToNetherFloor(int level, int index)
	{
		MainThreadDispatcher.ScheduleOnMainThread(delegate
		{
			//IL_0007: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Expected O, but got Unknown
			try
			{
				SubViewController val = FindNetherSubViewController();
				if ((Object)val == (Object)null)
				{
					Plugin.ErrorBoth($"[NetherMove] No live SubViewController — not on the floor-selection screen? (L{level} idx{index})");
				}
				else
				{
					Plugin.LogBoth($"[NetherMove] Invoking OnFloorClickedEventAsync(L{level}, idx{index}) on live SubViewController...");
					val.OnFloorClickedEventAsync(level, index);
					Plugin.LogBoth("[NetherMove] OnFloorClickedEventAsync returned (UniTask started).");
				}
			}
			catch (Exception value)
			{
				Plugin.ErrorBoth($"[NetherMove] OnFloorClickedEventAsync failed: {value}");
			}
		}, 0.3f);
	}

	public static SubViewController FindNetherSubViewController()
	{
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<SubViewController>());
			if (val == null)
			{
				return null;
			}
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			for (int i = 0; i < length; i++)
			{
				SubViewController val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<SubViewController>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					if ((Object)((Component)val2).gameObject != (Object)null && ((Component)val2).gameObject.activeInHierarchy)
					{
						return val2;
					}
				}
				catch
				{
				}
			}
			return null;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[NetherMove] FindNetherSubViewController: " + ex.Message);
			return null;
		}
	}

	private static void WriteMarker()
	{
		try
		{
			File.WriteAllText(MarkerPath, $"attempt={_rerollCount} time={DateTime.Now:O}");
		}
		catch
		{
		}
	}

	private static void RestartViaDmm()
	{
		try
		{
			Plugin.LogBoth("[Reroll] Writing restart script and launching...");
			int id = Process.GetCurrentProcess().Id;
			int num = _config?.restart_delay_sec ?? 30;
			if (num < 1)
			{
				num = 1;
			}
			string contents = $"@echo off\necho [Reroll] Waiting for game (PID {id}) to exit...\n:wait\ntasklist /fi \"PID eq {id}\" 2>nul | find \"{id}\" >nul\nif not errorlevel 1 (\n    timeout /t 1 /nobreak >nul\n    goto wait\n)\necho [Reroll] Game exited. Waiting {num}s before DMM relaunch...\ntimeout /t {num} /nobreak >nul\necho [Reroll] Launching via DMM: {DmmLaunchUrl}\nstart \"\" \"{DmmLaunchUrl}\"\necho [Reroll] Done.\n";
			File.WriteAllText(RestartScript, contents, Encoding.Default);
			Plugin.LogBoth("[Reroll] Restart script written to " + RestartScript);
			Process.Start(new ProcessStartInfo
			{
				FileName = "cmd.exe",
				Arguments = "/c \"" + RestartScript + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				WindowStyle = ProcessWindowStyle.Hidden
			});
			Plugin.LogBoth("[Reroll] Restart script launched. Exiting game now...");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Reroll] RestartViaDmm failed: " + ex.Message);
		}
		Environment.Exit(0);
	}

	private static QuestDropTarget FindQuestTarget(int questType, int questId)
	{
		if (questId < 0 || _config?.quest_drop_targets == null)
		{
			return null;
		}
		foreach (QuestDropTarget quest_drop_target in _config.quest_drop_targets)
		{
			if (quest_drop_target != null && quest_drop_target.quest_id == questId && (!quest_drop_target.quest_type.HasValue || quest_drop_target.quest_type.Value == questType))
			{
				return quest_drop_target;
			}
		}
		return null;
	}

	private static bool EvaluateQuestTarget(QuestDropTarget t, List<DropInfo> drops, int questType, int questId)
	{
		string text = $"QUEST-TARGET(qt={questType} qid={questId})";
		if (t.desired_drops == null || t.desired_drops.Count == 0)
		{
			Plugin.WarnBoth("[Reroll] " + text + ": entry has no desired_drops — PASS (log only).");
			return true;
		}
		foreach (DropFilter desired_drop in t.desired_drops)
		{
			int num = desired_drop.min_count ?? 1;
			int num2 = 0;
			foreach (DropInfo drop in drops)
			{
				if (FilterMatches(desired_drop, drop))
				{
					num2++;
				}
			}
			Plugin.LogBoth($"[Reroll]   {text} [{desired_drop.comment ?? "filter"}] ct={Fmt(desired_drop.content_type)} id={Fmt(desired_drop.content_id)} rarity>={Fmt(desired_drop.min_rarity_level)} → matched {num2}/{num}");
			if (num2 >= num)
			{
				Plugin.LogBoth("[Reroll] " + text + " '" + t.comment + "': filter '" + desired_drop.comment + "' satisfied — PASS.");
				return true;
			}
		}
		Plugin.WarnBoth($"[Reroll] {text} '{t.comment}': no filter satisfied ({drops.Count} drops) — FAIL (reroll).");
		return false;
	}

	private static bool CheckFilters(List<DropInfo> drops, bool isNonNether, bool isDisaster, bool isChapterDisaster, bool isNether = false, bool isEventDisaster = false)
	{
		QuestDropTarget questDropTarget = FindQuestTarget(LastQuestType, LastQuestId);
		if (questDropTarget != null)
		{
			return EvaluateQuestTarget(questDropTarget, drops, LastQuestType, LastQuestId);
		}
		if (isNether && _config.nether_rules != null && _config.nether_rules.Count > 0)
		{
			int lastBattleLevel = NetherRoute.LastBattleLevel;
			int lastBattleType = NetherRoute.LastBattleType;
			if (lastBattleLevel < 0 || lastBattleType < 0)
			{
				Plugin.WarnBoth($"[Reroll] NETHER rule gate: floor level/type unknown (level={lastBattleLevel}, type={lastBattleType}; open the nether map once) — falling back to legacy gate.");
			}
			else
			{
				NetherRule netherRule = FindNetherRule(lastBattleLevel, lastBattleType);
				if (netherRule != null)
				{
					return EvaluateNetherRule(netherRule, drops, lastBattleLevel, lastBattleType);
				}
				Plugin.WarnBoth($"[Reroll] NETHER rule gate: no rule matches L{lastBattleLevel} type {lastBattleType} — falling back to legacy gate.");
			}
		}
		if (isEventDisaster)
		{
			List<DropFilter> list = _config.event_disaster_desired_drops;
			if (list == null || list.Count == 0)
			{
				list = _config.disaster_desired_drops;
			}
			if (list == null || list.Count == 0)
			{
				Plugin.WarnBoth("[Reroll] EVENT-DISASTER: no event_disaster_desired_drops configured — PASS (log only).");
				return true;
			}
			foreach (DropFilter item in list)
			{
				int num = item.min_count ?? 1;
				int num2 = 0;
				foreach (DropInfo drop in drops)
				{
					if (FilterMatches(item, drop))
					{
						num2++;
					}
				}
				Plugin.LogBoth($"[Reroll]   EVENT-DISASTER [{item.comment ?? "filter"}] ct={Fmt(item.content_type)} id={Fmt(item.content_id)} → matched {num2}/{num}");
				if (num2 >= num)
				{
					Plugin.LogBoth("[Reroll] EVENT-DISASTER: filter '" + item.comment + "' satisfied — PASS.");
					return true;
				}
			}
			Plugin.WarnBoth($"[Reroll] EVENT-DISASTER: no filter satisfied ({drops.Count} drops) — FAIL (retreat-reroll).");
			return false;
		}
		if (isChapterDisaster)
		{
			List<int> chapter_disaster_pass_content_ids = _config.chapter_disaster_pass_content_ids;
			if (chapter_disaster_pass_content_ids == null || chapter_disaster_pass_content_ids.Count == 0)
			{
				Plugin.WarnBoth("[Reroll] CHAPTER-DISASTER: no chapter_disaster_pass_content_ids configured — PASS (log only).");
				return true;
			}
			foreach (DropInfo drop2 in drops)
			{
				if (chapter_disaster_pass_content_ids.Contains(drop2.content_id))
				{
					Plugin.LogBoth($"[Reroll] CHAPTER-DISASTER: 煉獄のモニュメント content_id={drop2.content_id} (ct={drop2.content_type}) dropped — PASS.");
					return true;
				}
			}
			Plugin.WarnBoth($"[Reroll] CHAPTER-DISASTER: no 煉獄のモニュメント ({drops.Count} drops) — FAIL (retreat-reroll).");
			return false;
		}
		if (isDisaster)
		{
			if (_config.disaster_desired_drops == null || _config.disaster_desired_drops.Count == 0)
			{
				Plugin.WarnBoth("[Reroll] DISASTER: no disaster_desired_drops configured — PASS (log only).");
				return true;
			}
			foreach (DropFilter disaster_desired_drop in _config.disaster_desired_drops)
			{
				int num3 = disaster_desired_drop.min_count ?? 1;
				int num4 = 0;
				foreach (DropInfo drop3 in drops)
				{
					if (FilterMatches(disaster_desired_drop, drop3))
					{
						num4++;
					}
				}
				Plugin.LogBoth($"[Reroll]   DISASTER [{disaster_desired_drop.comment ?? "filter"}] ct={Fmt(disaster_desired_drop.content_type)} id={Fmt(disaster_desired_drop.content_id)} → matched {num4}/{num3}");
				if (num4 >= num3)
				{
					Plugin.LogBoth("[Reroll] DISASTER: filter '" + disaster_desired_drop.comment + "' satisfied — PASS.");
					return true;
				}
			}
			Plugin.WarnBoth($"[Reroll] DISASTER: no filter satisfied ({drops.Count} drops) — FAIL (retreat-reroll).");
			return false;
		}
		if (isNonNether)
		{
			int minRarity = ExplorationFilter.MinRarity;
			int num5 = 0;
			Plugin.LogBoth("[Reroll] NON-NETHER filter: " + ExplorationFilter.Describe());
			foreach (DropInfo drop4 in drops)
			{
				if (drop4.rarity_level > num5)
				{
					num5 = drop4.rarity_level;
				}
			}
			foreach (DropInfo drop5 in drops)
			{
				string text = ExplorationFilter.Explain(drop5);
				string value = ExplorationFilter.Label(ExplorationFilter.CategoryOf(drop5.content_id));
				int value2 = ExplorationFilter.RankOf(drop5.content_id);
				if (text == null)
				{
					Plugin.LogBoth($"[Reroll] NON-NETHER drop content_id={drop5.content_id} (ct={drop5.content_type}) rarity_level={drop5.rarity_level} 種類={value} Rank={value2} — PASS（符合 {ExplorationFilter.Describe()}）。");
					return true;
				}
				if (drop5.rarity_level >= minRarity)
				{
					Plugin.LogBoth($"[Reroll] NON-NETHER drop content_id={drop5.content_id} (ct={drop5.content_type}) rarity_level={drop5.rarity_level} 種類={value} Rank={value2} — skip（{text}）。");
				}
			}
			Plugin.WarnBoth($"[Reroll] NON-NETHER: {drops.Count} drops（最高 rarity_level={num5}）— 沒有符合「{ExplorationFilter.Describe()}」的掉落 — FAIL (reroll).");
			return false;
		}
		int weaponType = _config.weapon_content_type;
		int min_weapon_rarity = _config.min_weapon_rarity;
		if (_config.require_rare_equip)
		{
			if (_config.desired_drops != null && _config.desired_drops.Count > 0)
			{
				return EvaluateDesiredDrops(drops);
			}
			int rare_equip_min_rarity = _config.rare_equip_min_rarity;
			int num6 = 0;
			int num7 = 0;
			foreach (DropInfo drop6 in drops)
			{
				if (drop6.content_type == weaponType)
				{
					if (drop6.rarity_level > num7)
					{
						num7 = drop6.rarity_level;
					}
					if (drop6.rarity_level >= rare_equip_min_rarity)
					{
						num6++;
					}
				}
			}
			if (num6 > 0)
			{
				Plugin.LogBoth($"[Reroll] require_rare_equip: {num6} equipment (ct={weaponType}) with rarity_level >= {rare_equip_min_rarity} — PASS.");
				return true;
			}
			Plugin.WarnBoth($"[Reroll] require_rare_equip: 0 equipment (ct={weaponType}) with rarity_level >= {rare_equip_min_rarity} (max seen={num7}, {drops.Count} drops) — FAIL (reroll).");
			return false;
		}
		List<DropInfo> list2 = drops.FindAll((DropInfo d) => d.content_type == weaponType);
		if (list2.Count == 0)
		{
			Plugin.LogBoth($"[Reroll] No weapon (content_type={weaponType}) dropped — PASS (stage has no weapon to reroll for).");
			return true;
		}
		foreach (DropInfo item2 in list2)
		{
			if (item2.rarity_level >= min_weapon_rarity)
			{
				Plugin.LogBoth($"[Reroll] Weapon content_id={item2.content_id} rarity_level={item2.rarity_level} >= {min_weapon_rarity} — PASS.");
				return true;
			}
		}
		int num8 = 0;
		foreach (DropInfo item3 in list2)
		{
			if (item3.rarity_level > num8)
			{
				num8 = item3.rarity_level;
			}
		}
		Plugin.WarnBoth($"[Reroll] {list2.Count} weapon(s) dropped, max rarity_level={num8} < {min_weapon_rarity} — FAIL (reroll).");
		return false;
	}

	private static NetherRule FindNetherRule(int level, int type)
	{
		if (level < 0 || type < 0 || _config?.nether_rules == null)
		{
			return null;
		}
		foreach (NetherRule nether_rule in _config.nether_rules)
		{
			if ((nether_rule.nether_type == 0 || nether_rule.nether_type == NetherRoute.CurrentNetherType) && level >= nether_rule.floor_min && level <= nether_rule.floor_max && nether_rule.floor_types != null && nether_rule.floor_types.Contains(type))
			{
				return nether_rule;
			}
		}
		return null;
	}

	private static bool EvaluateNetherRule(NetherRule rule, List<DropInfo> drops, int level, int type)
	{
		int nether_gold_min_rarity = _config.nether_gold_min_rarity;
		int nether_red_min_rarity = _config.nether_red_min_rarity;
		int? equip_content_type = rule.equip_content_type;
		int num = 0;
		int num2 = 0;
		bool flag = false;
		int value = 0;
		foreach (DropInfo drop in drops)
		{
			int num3;
			if (equip_content_type.HasValue)
			{
				num3 = ((drop.content_type == equip_content_type.Value) ? 1 : 0);
				if (num3 == 0)
				{
					goto IL_006d;
				}
			}
			else
			{
				num3 = 1;
			}
			if (drop.rarity_level >= nether_gold_min_rarity)
			{
				num++;
			}
			goto IL_006d;
			IL_006d:
			if (num3 != 0 && drop.rarity_level >= nether_red_min_rarity)
			{
				num2++;
			}
			if (rule.pass_content_ids != null && rule.pass_content_ids.Contains(drop.content_id))
			{
				flag = true;
				value = drop.content_id;
			}
		}
		string text = null;
		if (rule.pass_requirements != null)
		{
			foreach (NetherDropRequirement pass_requirement in rule.pass_requirements)
			{
				if (EvaluateNetherRequirement(pass_requirement, drops) && text == null)
				{
					text = pass_requirement.comment ?? "requirement";
				}
			}
		}
		int num4 = _rerollCount + 1;
		bool flag2 = rule.reroll_attempt_cap > 0 && num4 >= rule.reroll_attempt_cap;
		bool flag3 = rule.pass_gold_count > 0 && num >= rule.pass_gold_count;
		bool flag4 = rule.pass_red_count > 0 && num2 >= rule.pass_red_count;
		bool flag5 = text != null;
		bool flag6 = flag3 || flag4 || flag || flag5 || flag2;
		string value2 = ((!flag6) ? "no condition met" : (flag3 ? $"gold {num}>={rule.pass_gold_count}" : (flag4 ? $"red {num2}>={rule.pass_red_count}" : (flag ? $"content_id {value} (鑑定石/指定物)" : (flag5 ? ("requirement '" + text + "'") : $"reroll cap {num4}>={rule.reroll_attempt_cap} (打滿放行)")))));
		Plugin.LogBoth($"[Reroll] NETHER rule '{rule.comment}' @L{level} type{type} (equipCt={equip_content_type?.ToString() ?? "any"}): gold={num}/{rule.pass_gold_count} red={num2}/{rule.pass_red_count} id-hit={flag} req-hit={flag5} attempt={num4}/{rule.reroll_attempt_cap} → {(flag6 ? "PASS" : "FAIL")} ({value2}).");
		return flag6;
	}

	private static bool EvaluateNetherRequirement(NetherDropRequirement req, List<DropInfo> drops)
	{
		string text = req.comment ?? "requirement";
		if (req.content_ids == null || req.content_ids.Count == 0)
		{
			Plugin.WarnBoth("[Reroll]   REQ [" + text + "] has no content_ids — skipped (never satisfied).");
			return false;
		}
		int num = ((req.min_total <= 0) ? 1 : req.min_total);
		int num2 = 0;
		int num3 = 0;
		bool flag = req.require_any_of == null || req.require_any_of.Count == 0;
		StringBuilder stringBuilder = new StringBuilder();
		foreach (DropInfo drop in drops)
		{
			if (req.content_ids.Contains(drop.content_id))
			{
				int num4 = ((!req.count_amount) ? 1 : ((drop.amount <= 0) ? 1 : drop.amount));
				num2 += num4;
				num3++;
				if (!flag && req.require_any_of.Contains(drop.content_id))
				{
					flag = true;
				}
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(9, 4, stringBuilder2);
				handler.AppendFormatted(drop.content_id);
				handler.AppendLiteral("x");
				handler.AppendFormatted(num4);
				handler.AppendLiteral("(ct=");
				handler.AppendFormatted(drop.content_type);
				handler.AppendLiteral(",r=");
				handler.AppendFormatted(drop.rarity_level);
				handler.AppendLiteral(")");
				stringBuilder2.Append(ref handler);
			}
		}
		bool flag2 = req.require_all_content_ids == null || req.require_all_content_ids.TrueForAll((int id) => drops.Exists((DropInfo drop) => drop.content_id == id));
		bool flag3 = num2 >= num && flag && flag2;
		if (req.require_all_content_ids != null && req.require_all_content_ids.Count > 0)
		{
			Plugin.LogBoth($"[Reroll]   REQ [{text}] require-all[{string.Join(",", req.require_all_content_ids)}]={flag2}");
		}
		Plugin.LogBoth($"[Reroll]   REQ [{text}] hits={num3} total={num2}/{num} mandatory[{string.Join(",", req.require_any_of ?? new List<int>())}]={flag} {{{stringBuilder}}} → {(flag3 ? "OK" : "no")}");
		return flag3;
	}

	private static bool EvaluateDesiredDrops(List<DropInfo> drops)
	{
		bool flag = !string.Equals(_config.match_mode, "all", StringComparison.OrdinalIgnoreCase);
		Plugin.LogBoth($"[Reroll] Evaluating {_config.desired_drops.Count} desired_drops filter(s), match_mode={(flag ? "any/OR" : "all/AND")}:");
		bool flag2 = true;
		foreach (DropFilter desired_drop in _config.desired_drops)
		{
			int num = desired_drop.min_count ?? 1;
			int num2 = 0;
			foreach (DropInfo drop in drops)
			{
				if (FilterMatches(desired_drop, drop))
				{
					num2++;
				}
			}
			bool flag3 = num2 >= num;
			Plugin.LogBoth($"[Reroll]   [{desired_drop.comment ?? "filter"}] ct={Fmt(desired_drop.content_type)} id={Fmt(desired_drop.content_id)} rarity>={Fmt(desired_drop.min_rarity_level)} amount>={Fmt(desired_drop.min_amount)} → matched {num2}/{num} → {(flag3 ? "OK" : "no")}");
			if (flag && flag3)
			{
				Plugin.LogBoth("[Reroll] desired_drops (any/OR): filter '" + desired_drop.comment + "' satisfied — PASS.");
				return true;
			}
			if (!flag3)
			{
				flag2 = false;
			}
		}
		if (!flag && flag2)
		{
			Plugin.LogBoth("[Reroll] desired_drops (all/AND): every filter satisfied — PASS.");
			return true;
		}
		Plugin.WarnBoth($"[Reroll] desired_drops: no {(flag ? "filter" : "full set")} satisfied ({drops.Count} drops) — FAIL (reroll).");
		return false;
	}

	private static void ArmFullClearForge(JsonElement root)
	{
		try
		{
			List<string> list = new List<string>();
			if (root.TryGetProperty("drops", out var value))
			{
				foreach (JsonElement item in value.EnumerateArray())
				{
					if (item.TryGetProperty("sid", out var value2))
					{
						list.Add(value2.GetInt32().ToString());
					}
				}
			}
			List<string> list2 = new List<string>();
			if (root.TryGetProperty("enemies", out var value3))
			{
				foreach (JsonElement item2 in value3.EnumerateArray())
				{
					if (item2.TryGetProperty("sid", out var value4))
					{
						list2.Add(value4.GetInt32().ToString());
					}
				}
			}
			ForgeDropItems = string.Join(",", list);
			ForgeDestroyedEnemies = string.Join(",", list2);
			ForgePendingClear = true;
			Plugin.WarnBoth($"[Reroll] FULL-CLEAR FORGE armed: next exploration clear → drop_items={list.Count}, destroyed_enemies={list2.Count} (claim ALL previewed drops; play_time/floor_parts kept genuine).");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Reroll] ArmFullClearForge failed: " + ex.Message);
		}
	}

	private static bool FilterMatches(DropFilter f, DropInfo d)
	{
		if (f.content_type.HasValue && d.content_type != f.content_type.Value)
		{
			return false;
		}
		if (f.content_id.HasValue && d.content_id != f.content_id.Value)
		{
			return false;
		}
		if (f.min_rarity_level.HasValue && d.rarity_level < f.min_rarity_level.Value)
		{
			return false;
		}
		if (f.min_amount.HasValue && d.amount < f.min_amount.Value)
		{
			return false;
		}
		if (f.is_rare_drop.HasValue && d.is_rare_drop != f.is_rare_drop.Value)
		{
			return false;
		}
		return true;
	}

	private static string Fmt(int? v)
	{
		if (!v.HasValue)
		{
			return "-";
		}
		return v.Value.ToString();
	}

	private static void SaveDropsSummary(List<DropInfo> drops)
	{
		if (!Plugin.FileLogEnabled)
		{
			return;
		}
		try
		{
			string path = Plugin.DataPath("last_drops.json");
			JsonSerializerOptions options = new JsonSerializerOptions
			{
				WriteIndented = true
			};
			string contents = JsonSerializer.Serialize(drops, options);
			File.WriteAllText(path, contents);
		}
		catch
		{
		}
	}

	private static int ExtractQuestType(byte[] data)
	{
		byte[] bytes = Encoding.UTF8.GetBytes("quest_type");
		int num = FindBytes(data, bytes);
		if (num < 0)
		{
			return -1;
		}
		num += bytes.Length;
		if (num >= data.Length)
		{
			return -1;
		}
		byte b = data[num++];
		if (b <= 127)
		{
			return b;
		}
		switch (b)
		{
		case 204:
			if (num >= data.Length)
			{
				return -1;
			}
			return data[num];
		case 205:
			if (num + 1 >= data.Length)
			{
				return -1;
			}
			return (data[num] << 8) | data[num + 1];
		case 208:
			if (num >= data.Length)
			{
				return -1;
			}
			return (sbyte)data[num];
		default:
			return -1;
		}
	}

	private static int ExtractQuestId(byte[] data)
	{
		byte[] bytes = Encoding.UTF8.GetBytes("quest_id");
		int num = FindBytes(data, bytes);
		if (num < 0)
		{
			return -1;
		}
		num += bytes.Length;
		if (num >= data.Length)
		{
			return -1;
		}
		byte b = data[num++];
		if (b <= 127)
		{
			return b;
		}
		switch (b)
		{
		case 204:
			if (num >= data.Length)
			{
				return -1;
			}
			return data[num];
		case 205:
			if (num + 1 >= data.Length)
			{
				return -1;
			}
			return (data[num] << 8) | data[num + 1];
		case 206:
			if (num + 3 >= data.Length)
			{
				return -1;
			}
			return (data[num] << 24) | (data[num + 1] << 16) | (data[num + 2] << 8) | data[num + 3];
		case 208:
			if (num >= data.Length)
			{
				return -1;
			}
			return (sbyte)data[num];
		default:
			return -1;
		}
	}

	private static string ExtractMsgpackString(byte[] data, int pos)
	{
		if (pos >= data.Length)
		{
			return null;
		}
		byte b = data[pos++];
		int num;
		if (b >= 160 && b <= 191)
		{
			num = b & 0x1F;
		}
		else
		{
			switch (b)
			{
			case 217:
				if (pos >= data.Length)
				{
					return null;
				}
				num = data[pos++];
				break;
			case 218:
				if (pos + 1 >= data.Length)
				{
					return null;
				}
				num = (data[pos] << 8) | data[pos + 1];
				pos += 2;
				break;
			case 219:
				if (pos + 3 >= data.Length)
				{
					return null;
				}
				num = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
				pos += 4;
				break;
			default:
				return null;
			}
		}
		if (pos + num > data.Length || num <= 0 || num > 1000000)
		{
			return null;
		}
		return Encoding.UTF8.GetString(data, pos, num);
	}

	private static int FindBytes(byte[] haystack, byte[] needle)
	{
		for (int i = 0; i <= haystack.Length - needle.Length; i++)
		{
			bool flag = true;
			for (int j = 0; j < needle.Length; j++)
			{
				if (haystack[i + j] != needle[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return i;
			}
		}
		return -1;
	}

	public static NetherType GetCurrentNetherTypeOrNether1()
	{
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		SubViewController val = FindNetherSubViewController();
		if (val != null)
		{
			NetherModel netherModel = NetherAutoPather.GetNetherModel(val);
			if (netherModel != null)
			{
				return netherModel.NetherType;
			}
		}
		int num = NetherRoute.CurrentNetherType;
		if (num == 0)
		{
			num = 1;
		}
		return (NetherType)num;
	}
}
