using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Project.Ingame;

namespace AbyssSniff.Patches;

public static class AttackContinuousProbePatch
{
	private sealed class RollTrace
	{
		public int Id;

		public int UnitId;

		public string Name;

		public int Total;

		public int MaxCount;

		public int BeforeProbability;

		public int BeforeCount;

		public int? RngProbability;

		public bool? RngResult;
	}

	private sealed class UnitTimeline
	{
		public string Name;

		public DateTime? PreviousRollAt;

		public bool PreviousResult;

		public int PreviousProbability;

		public int PreviousTotalProbability;

		public int PreviousAfterCount;

		public int ResetsSincePreviousRoll;

		public DateTime? FirstHitAt;

		public DateTime? LastHitAt;

		public long TotalDamage;

		public int TotalHits;

		public long DirectDamage;

		public int DirectHits;

		public readonly HashSet<string> Skills = new HashSet<string>();

		public int ActiveActionId;

		public DateTime? ActionStartedAt;

		public string ActionType;

		public bool ActionContinuousAtStart;

		public int ActionProbabilityAtStart;

		public int ActionCountAtStart;

		public long ActionTotalDamage;

		public int ActionTotalHits;

		public long ActionDirectDamage;

		public int ActionDirectHits;
	}

	private const string HarmonyId = "com.abysssniff.attackcontinuousprobe";

	private static readonly string LogPath = Plugin.DataPath("attack_continuous_probe.log");

	private const int MaxRows = 3000;

	private static readonly object Sync = new object();

	private static readonly object TimelineSync = new object();

	private static Harmony _harmony;

	private static int _rows;

	private static int _rollId;

	private static int _actionId;

	private static readonly Dictionary<int, UnitTimeline> Timelines = new Dictionary<int, UnitTimeline>();

	private static MethodInfo _sequenceStatusGetter;

	private static MethodInfo _sequenceContinuousGetter;

	[ThreadStatic]
	private static RollTrace _activeRoll;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Expected O, but got Unknown
		//IL_0141: Expected O, but got Unknown
		//IL_0141: Expected O, but got Unknown
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a8: Expected O, but got Unknown
		//IL_01bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Expected O, but got Unknown
		//IL_01e1: Expected O, but got Unknown
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0176: Unknown result type (might be due to invalid IL or missing references)
		//IL_0183: Expected O, but got Unknown
		//IL_0183: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.attackcontinuousprobe");
			MethodInfo methodInfo = Declared("IsSuccessAttackContinuous", 0);
			MethodInfo methodInfo2 = Declared("IsSuccess", 1);
			MethodInfo methodInfo3 = AccessTools.PropertyGetter(typeof(UnitAttackContinuous), "IsAttackContinuous");
			MethodInfo methodInfo4 = Declared("ResetAttackContinuous", 0);
			if (methodInfo == null || methodInfo3 == null || methodInfo4 == null)
			{
				Plugin.ErrorBoth($"[ContinuousProbe] install failed: roll={methodInfo != null}, rng={methodInfo2 != null}, state={methodInfo3 != null}, reset={methodInfo4 != null}");
				return;
			}
			_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Pre_Roll", (Type[])null), new HarmonyMethod(typeof(AttackContinuousProbePatch), "Post_Roll", (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Final_Roll", (Type[])null), (HarmonyMethod)null);
			if (methodInfo2 != null)
			{
				_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Pre_Rng", (Type[])null), new HarmonyMethod(typeof(AttackContinuousProbePatch), "Post_Rng", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			_harmony.Patch((MethodBase)methodInfo3, (HarmonyMethod)null, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Post_GetState", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Pre_Reset", (Type[])null), new HarmonyMethod(typeof(AttackContinuousProbePatch), "Post_Reset", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			InstallActionBoundaryPatches();
			ProbeLog($"=== probe installed: UnitAttackContinuous roll/state/reset + action boundaries; rngDetail={methodInfo2 != null} ===", force: true);
			Plugin.WarnBoth($"[ContinuousFix] installed (native idle-sequence probability sync + diagnostic logging; rngDetail={methodInfo2 != null}).");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ContinuousProbe] install failed: " + ex);
		}
	}

	private static MethodInfo Declared(string name, int parameterCount)
	{
		return AccessTools.GetDeclaredMethods(typeof(UnitAttackContinuous)).FirstOrDefault((MethodInfo m) => m.Name == name && m.GetParameters().Length == parameterCount);
	}

	private static void InstallActionBoundaryPatches()
	{
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Expected O, but got Unknown
		//IL_0147: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Expected O, but got Unknown
		Type type = AccessTools.TypeByName("Project.Ingame.AI.Fsm.CommonState.SkillSequences.SkillSequenceBase");
		Type type2 = AccessTools.TypeByName("Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.AdventurerSkillSequenceBase");
		_sequenceStatusGetter = ((type != null) ? AccessTools.PropertyGetter(type, "_status") : null);
		_sequenceContinuousGetter = ((type2 != null) ? AccessTools.PropertyGetter(type2, "_attackContinuous") : null);
		string[] obj = new string[4] { "Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.NormalActionSequence", "Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.ActionSkillSequence", "Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.ChainSkillSequence", "Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.HpTriggerSkillSequence" };
		int num = 0;
		string[] array = obj;
		for (int i = 0; i < array.Length; i++)
		{
			Type type3 = AccessTools.TypeByName(array[i]);
			if (!(type3 == null))
			{
				MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type3).FirstOrDefault((MethodInfo m) => m.Name == "SetupSkillInternal" && m.GetParameters().Length == 0);
				MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(type3).FirstOrDefault((MethodInfo m) => m.Name == "EndSequenceInternal" && m.GetParameters().Length == 0);
				if (methodInfo != null)
				{
					_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Pre_ActionStart", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num++;
				}
				if (methodInfo2 != null)
				{
					_harmony.Patch((MethodBase)methodInfo2, (HarmonyMethod)null, new HarmonyMethod(typeof(AttackContinuousProbePatch), "Post_ActionEnd", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num++;
				}
			}
		}
		ProbeLog($"ACTION_PATCH installed={num}/8 statusGetter={_sequenceStatusGetter != null} continuousGetter={_sequenceContinuousGetter != null}", force: true);
	}

	private static void Pre_Roll(UnitAttackContinuous __instance, out RollTrace __state)
	{
		SynchronizeFreshProbability(__instance);
		__state = Snapshot(__instance);
		__state.Id = Interlocked.Increment(ref _rollId);
		_activeRoll = __state;
	}

	private static void SynchronizeFreshProbability(UnitAttackContinuous instance)
	{
		try
		{
			ICharacterStatus val = ((instance != null) ? instance._status : null);
			CharacterStatus val2 = ((val != null) ? ((Il2CppObjectBase)val).TryCast<CharacterStatus>() : null);
			if (val == null || val2 == null)
			{
				return;
			}
			int remainCountMax = instance.RemainCountMax;
			int remainCount = instance.RemainCount;
			if (instance.IsIdle)
			{
				int num = val2.TotalAttackContinuousProbability();
				int num2 = CurrentProbability(instance);
				if (num >= 0 && num2 != num)
				{
					instance.SyncCurrentProbability();
					ProbeLog($"SYNC unit={val.UniqueIdInIngame} cached={num2} total={num} synced={CurrentProbability(instance)} count={remainCount}/{remainCountMax}");
				}
			}
		}
		catch (Exception ex)
		{
			ProbeLog("SYNC_ERROR " + ex.Message);
		}
	}

	private static void Post_Roll(UnitAttackContinuous __instance, bool __result, RollTrace __state)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		if (__state == null)
		{
			return;
		}
		if (__result)
		{
			try
			{
				UnitAttackContinuous obj = __instance;
				object obj2;
				if (obj == null)
				{
					obj2 = null;
				}
				else
				{
					ICharacterStatus status = obj._status;
					obj2 = ((status != null) ? ((Il2CppObjectBase)status).TryCast<CharacterStatus>() : null);
				}
				CharacterStatus val = (CharacterStatus)obj2;
				if (val != null && (int)val.Side == 0)
				{
					DpsProbePatch.RecordAttackContinuous(__state.UnitId, val.Name);
				}
			}
			catch (Exception ex)
			{
				ProbeLog("COUNT_ERROR " + ex.Message);
			}
		}
		RecordCompletedAction(__state, __result, Safe(() => __instance.RemainCount, __state.BeforeCount));
		ProbeLog($"ROLL id={__state.Id} unit={__state.UnitId} name={__state.Name ?? "?"} total={__state.Total} maxCount={__state.MaxCount} beforeProb={__state.BeforeProbability} beforeCount={__state.BeforeCount} rngProb={N(__state.RngProbability)} rngResult={N(__state.RngResult)} result={__result} afterProb={CurrentProbability(__instance)} afterCount={Safe(() => __instance.RemainCount, -1)} armed={Safe(() => __instance.IsAttackContinuous, fallback: false)}");
	}

	private static Exception Final_Roll(Exception __exception, RollTrace __state)
	{
		if (__exception != null)
		{
			ProbeLog($"ROLL_EXCEPTION id={__state?.Id ?? (-1)} type={__exception.GetType().Name} message={__exception.Message}");
		}
		if (_activeRoll == __state)
		{
			_activeRoll = null;
		}
		return __exception;
	}

	private static void Pre_Rng(int probability)
	{
		if (_activeRoll != null)
		{
			_activeRoll.RngProbability = probability;
		}
	}

	private static void Post_Rng(bool __result)
	{
		if (_activeRoll != null)
		{
			_activeRoll.RngResult = __result;
		}
	}

	private static void Post_GetState(UnitAttackContinuous __instance, bool __result)
	{
		if (__result && _activeRoll == null)
		{
			ProbeLog($"STATE_TRUE unit={UnitId(__instance)} prob={CurrentProbability(__instance)} count={Safe(() => __instance.RemainCount, -1)}");
		}
	}

	private static void Pre_Reset(UnitAttackContinuous __instance, out string __state)
	{
		__state = $"unit={UnitId(__instance)} prob={CurrentProbability(__instance)} count={Safe(() => __instance.RemainCount, -1)} armed={Safe(() => __instance.IsAttackContinuous, fallback: false)}";
	}

	private static void Post_Reset(UnitAttackContinuous __instance, string __state)
	{
		MarkReset(UnitId(__instance));
		ProbeLog($"RESET before({__state}) after(prob={CurrentProbability(__instance)} count={Safe(() => __instance.RemainCount, -1)} armed={Safe(() => __instance.IsAttackContinuous, fallback: false)})");
	}

	private static RollTrace Snapshot(UnitAttackContinuous instance)
	{
		ICharacterStatus status = Safe(() => instance._status, null);
		CharacterStatus characterStatus = Safe(delegate
		{
			ICharacterStatus obj = status;
			return (obj == null) ? null : ((Il2CppObjectBase)obj).TryCast<CharacterStatus>();
		}, null);
		return new RollTrace
		{
			UnitId = Safe(() => status.UniqueIdInIngame, -1),
			Name = Safe(() => characterStatus.Name, "?"),
			Total = Safe(() => characterStatus.TotalAttackContinuousProbability(), -1),
			MaxCount = Safe(() => instance.RemainCountMax, -1),
			BeforeProbability = CurrentProbability(instance),
			BeforeCount = Safe(() => instance.RemainCount, -1)
		};
	}

	public static void ObservePlayerDamage(int unitId, string ownerName, string skill, int value, bool directAction)
	{
		if (unitId < 0 || value <= 0)
		{
			return;
		}
		lock (TimelineSync)
		{
			if (!Timelines.TryGetValue(unitId, out var value2))
			{
				value2 = new UnitTimeline();
				Timelines[unitId] = value2;
			}
			value2.Name = ownerName;
			DateTime now = DateTime.Now;
			value2.TotalDamage += value;
			value2.TotalHits++;
			if (value2.ActionStartedAt.HasValue)
			{
				value2.ActionTotalDamage += value;
				value2.ActionTotalHits++;
			}
			if (directAction)
			{
				if (!value2.FirstHitAt.HasValue)
				{
					value2.FirstHitAt = now;
				}
				value2.LastHitAt = now;
				value2.DirectDamage += value;
				value2.DirectHits++;
				if (value2.ActionStartedAt.HasValue)
				{
					value2.ActionDirectDamage += value;
					value2.ActionDirectHits++;
				}
				if (!string.IsNullOrEmpty(skill))
				{
					value2.Skills.Add(skill);
				}
			}
		}
	}

	private static void Pre_ActionStart(object __instance)
	{
		try
		{
			if (!TryGetPlayerSequence(__instance, out var unitId, out var name, out var continuous))
			{
				return;
			}
			string text = __instance.GetType().Name;
			PropertyInfo propertyInfo = AccessTools.Property(__instance.GetType(), "_actionSkillType");
			if (propertyInfo != null)
			{
				text = text + ":" + Convert.ToString(propertyInfo.GetValue(__instance), CultureInfo.InvariantCulture);
			}
			string text2 = null;
			int num = Interlocked.Increment(ref _actionId);
			lock (TimelineSync)
			{
				if (!Timelines.TryGetValue(unitId, out var value))
				{
					value = new UnitTimeline();
					Timelines[unitId] = value;
				}
				if (value.ActionStartedAt.HasValue)
				{
					text2 = BuildActionLine("ACTION_INTERRUPTED", unitId, value, DateTime.Now);
				}
				value.Name = name;
				value.ActiveActionId = num;
				value.ActionStartedAt = DateTime.Now;
				value.ActionType = text;
				value.ActionContinuousAtStart = Safe(() => continuous != null && continuous.IsAttackContinuous, fallback: false);
				value.ActionProbabilityAtStart = CurrentProbability(continuous);
				value.ActionCountAtStart = Safe(() => continuous.RemainCount, -1);
				value.ActionTotalDamage = 0L;
				value.ActionTotalHits = 0;
				value.ActionDirectDamage = 0L;
				value.ActionDirectHits = 0;
			}
			if (text2 != null)
			{
				ProbeLog(text2);
			}
			ProbeLog($"ACTION_START id={num} unit={unitId} name={name} type={text} continuous={Safe(() => continuous != null && continuous.IsAttackContinuous, fallback: false)} prob={CurrentProbability(continuous)} count={Safe(() => continuous.RemainCount, -1)}");
		}
		catch (Exception ex)
		{
			ProbeLog("ACTION_START_ERROR " + ex.Message);
		}
	}

	private static void Post_ActionEnd(object __instance)
	{
		try
		{
			if (!TryGetPlayerSequence(__instance, out var unitId, out var _, out var _))
			{
				return;
			}
			string text = null;
			lock (TimelineSync)
			{
				if (Timelines.TryGetValue(unitId, out var value) && value.ActionStartedAt.HasValue)
				{
					text = BuildActionLine("ACTION_END", unitId, value, DateTime.Now);
					value.ActionStartedAt = null;
				}
			}
			if (text != null)
			{
				ProbeLog(text);
			}
		}
		catch (Exception ex)
		{
			ProbeLog("ACTION_END_ERROR " + ex.Message);
		}
	}

	private static string BuildActionLine(string marker, int unitId, UnitTimeline timeline, DateTime endedAt)
	{
		double num = (timeline.ActionStartedAt.HasValue ? (endedAt - timeline.ActionStartedAt.Value).TotalMilliseconds : (-1.0));
		return $"{marker} id={timeline.ActiveActionId} unit={unitId} name={timeline.Name ?? "?"} type={timeline.ActionType ?? "?"} continuousAtStart={timeline.ActionContinuousAtStart} prob={timeline.ActionProbabilityAtStart} count={timeline.ActionCountAtStart} elapsedMs={num.ToString("0", CultureInfo.InvariantCulture)} directDamage={timeline.ActionDirectDamage} directHits={timeline.ActionDirectHits} totalDamage={timeline.ActionTotalDamage} totalHits={timeline.ActionTotalHits}";
	}

	private static bool TryGetPlayerSequence(object instance, out int unitId, out string name, out UnitAttackContinuous continuous)
	{
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		unitId = -1;
		name = "?";
		continuous = null;
		if (instance == null || _sequenceStatusGetter == null)
		{
			return false;
		}
		object? obj = _sequenceStatusGetter.Invoke(instance, null);
		ICharacterStatus val = (ICharacterStatus)((obj is ICharacterStatus) ? obj : null);
		CharacterStatus val2 = ((val != null) ? ((Il2CppObjectBase)val).TryCast<CharacterStatus>() : null);
		if (val2 == null || (int)val2.Side != 0)
		{
			return false;
		}
		unitId = val.UniqueIdInIngame;
		name = val2.Name;
		object? obj2 = _sequenceContinuousGetter?.Invoke(instance, null);
		continuous = (UnitAttackContinuous)((obj2 is UnitAttackContinuous) ? obj2 : null);
		return unitId >= 0;
	}

	private static void RecordCompletedAction(RollTrace roll, bool result, int afterCount)
	{
		string text = null;
		DateTime now = DateTime.Now;
		lock (TimelineSync)
		{
			if (!Timelines.TryGetValue(roll.UnitId, out var value))
			{
				value = new UnitTimeline();
				Timelines[roll.UnitId] = value;
			}
			if (!string.IsNullOrEmpty(roll.Name) && roll.Name != "?")
			{
				value.Name = roll.Name;
			}
			if (value.PreviousRollAt.HasValue)
			{
				double totalMilliseconds = (now - value.PreviousRollAt.Value).TotalMilliseconds;
				string value2 = (value.FirstHitAt.HasValue ? (value.FirstHitAt.Value - value.PreviousRollAt.Value).TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) : "NA");
				string value3 = (value.LastHitAt.HasValue ? (value.LastHitAt.Value - value.PreviousRollAt.Value).TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) : "NA");
				string value4 = ((value.Skills.Count > 0) ? string.Join(",", value.Skills) : "none");
				text = $"CYCLE unit={roll.UnitId} name={value.Name ?? roll.Name ?? "?"} previousResult={value.PreviousResult} previousProb={value.PreviousProbability} previousTotal={value.PreviousTotalProbability} previousAfterCount={value.PreviousAfterCount} currentBeforeCount={roll.BeforeCount} elapsedMs={totalMilliseconds.ToString("0", CultureInfo.InvariantCulture)} firstDirectHitMs={value2} lastDirectHitMs={value3} directDamage={value.DirectDamage} directHits={value.DirectHits} totalDamage={value.TotalDamage} totalHits={value.TotalHits} skills={value4} resets={value.ResetsSincePreviousRoll}";
			}
			value.PreviousRollAt = now;
			value.PreviousResult = result;
			value.PreviousProbability = roll.BeforeProbability;
			value.PreviousTotalProbability = roll.Total;
			value.PreviousAfterCount = afterCount;
			value.ResetsSincePreviousRoll = 0;
			value.FirstHitAt = null;
			value.LastHitAt = null;
			value.TotalDamage = 0L;
			value.TotalHits = 0;
			value.DirectDamage = 0L;
			value.DirectHits = 0;
			value.Skills.Clear();
		}
		if (text != null)
		{
			ProbeLog(text);
		}
	}

	private static void MarkReset(int unitId)
	{
		if (unitId < 0)
		{
			return;
		}
		lock (TimelineSync)
		{
			if (!Timelines.TryGetValue(unitId, out var value))
			{
				value = new UnitTimeline();
				Timelines[unitId] = value;
			}
			value.ResetsSincePreviousRoll++;
		}
	}

	private static int UnitId(UnitAttackContinuous instance)
	{
		return Safe(() => instance._status.UniqueIdInIngame, -1);
	}

	private static int CurrentProbability(UnitAttackContinuous instance)
	{
		return Safe(() => instance.CurrentProbability.Value, -1);
	}

	private static T Safe<T>(Func<T> action, T fallback)
	{
		try
		{
			return action();
		}
		catch
		{
			return fallback;
		}
	}

	private static string N<T>(T? value) where T : struct
	{
		if (!value.HasValue)
		{
			return "NA";
		}
		return Convert.ToString(value.Value, CultureInfo.InvariantCulture);
	}

	private static void ProbeLog(string message, bool force = false)
	{
		lock (Sync)
		{
			if (!force && _rows >= 3000)
			{
				return;
			}
			if (!force)
			{
				_rows++;
			}
			try
			{
				File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
			}
			catch
			{
			}
		}
	}
}
