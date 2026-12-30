using System;
using System.Collections.Generic;
using System.Reflection;
using AbyssSniff.Reroll;
using BehaviorDesigner.Runtime.Tasks;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Project.Ingame;
using Project.Ingame.AI.BehaviorTree.DefensiveUnit;
using Project.Ingame.AI.Fsm;
using Project.Ingame.AI.Fsm.DefensiveUnit;
using Project.Ingame.AI.Fsm.SupporterState;
using Project.Ingame.DefensiveUnit.Components;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class AutoDefensiveTowerPatch
{
	private const string HarmonyId = "com.abysssniff.autodefensivetower";

	private const int ActionLogLimit = 60;

	private static readonly HashSet<IntPtr> BypassedBeforeStates = new HashSet<IntPtr>();

	private static readonly HashSet<IntPtr> BypassedAfterStates = new HashSet<IntPtr>();

	private static readonly HashSet<IntPtr> BypassedStopStates = new HashSet<IntPtr>();

	private static readonly HashSet<string> OnceMarkers = new HashSet<string>();

	private static readonly Dictionary<string, TaskStatus> BtLastResults = new Dictionary<string, TaskStatus>();

	private static Harmony _harmony;

	private static int _actionLogCount;

	private static int _btProbeLogCount;

	public static void Initialize()
	{
		//IL_02ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f7: Expected O, but got Unknown
		//IL_030d: Unknown result type (might be due to invalid IL or missing references)
		//IL_031b: Expected O, but got Unknown
		//IL_0332: Unknown result type (might be due to invalid IL or missing references)
		//IL_0340: Expected O, but got Unknown
		//IL_0357: Unknown result type (might be due to invalid IL or missing references)
		//IL_0365: Expected O, but got Unknown
		//IL_037c: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Expected O, but got Unknown
		//IL_03a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b0: Expected O, but got Unknown
		//IL_03c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d6: Expected O, but got Unknown
		//IL_03ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fc: Expected O, but got Unknown
		//IL_0414: Unknown result type (might be due to invalid IL or missing references)
		//IL_0422: Expected O, but got Unknown
		//IL_043a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0448: Expected O, but got Unknown
		//IL_046a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0478: Expected O, but got Unknown
		//IL_049a: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a8: Expected O, but got Unknown
		//IL_04cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d8: Expected O, but got Unknown
		//IL_04fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0508: Expected O, but got Unknown
		//IL_0574: Unknown result type (might be due to invalid IL or missing references)
		//IL_0582: Expected O, but got Unknown
		//IL_0660: Unknown result type (might be due to invalid IL or missing references)
		//IL_066d: Expected O, but got Unknown
		//IL_0707: Unknown result type (might be due to invalid IL or missing references)
		//IL_0715: Expected O, but got Unknown
		//IL_0779: Unknown result type (might be due to invalid IL or missing references)
		//IL_0787: Expected O, but got Unknown
		//IL_07aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_07b7: Expected O, but got Unknown
		try
		{
			MethodInfo methodInfo = AccessTools.Method(typeof(DefensiveUnitAIBeforeActivateWaitState), "StateBeginInternal", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(typeof(DefensiveUnitAIBeforeActivateWaitState), "StateUpdateInternal", (Type[])null, (Type[])null);
			MethodInfo methodInfo3 = AccessTools.Method(typeof(DefensiveUnitAIAfterActivateWaitState), "StateBeginInternal", (Type[])null, (Type[])null);
			MethodInfo methodInfo4 = AccessTools.Method(typeof(DefensiveUnitAIStopState), "StateBeginInternal", (Type[])null, (Type[])null);
			MethodInfo methodInfo5 = AccessTools.Method(typeof(DefensiveUnitAIActionState), "StateBeginInternal", (Type[])null, (Type[])null);
			MethodInfo methodInfo6 = AccessTools.Method(typeof(DefensiveUnitBTCheckRidingSupporterState), "OnUpdate", (Type[])null, (Type[])null);
			MethodInfo methodInfo7 = AccessTools.Method(typeof(DefensiveUnitBTTimelineAction), "OnStart", (Type[])null, (Type[])null);
			MethodInfo methodInfo8 = AccessTools.Method(typeof(DefensiveUnitBTRandomTimelineAction), "OnStart", (Type[])null, (Type[])null);
			MethodInfo methodInfo9 = AccessTools.Method(typeof(DefensiveUnitTimelineSkillComponent), "ExecuteTimelineBasedSkillEffectGroups", (Type[])null, (Type[])null);
			MethodInfo methodInfo10 = AccessTools.Method(typeof(DefensiveUnitSupporterRide), "RideSupporter", (Type[])null, (Type[])null);
			MethodInfo methodInfo11 = AccessTools.Method(typeof(DefensiveUnitSupporterRide), "LeaveSupporter", (Type[])null, (Type[])null);
			MethodInfo methodInfo12 = AccessTools.Method(typeof(DefensiveUnitAISupporterRideLogic), "GetFreeSupporter", (Type[])null, (Type[])null);
			MethodInfo methodInfo13 = AccessTools.Method(typeof(SupporterAI), "RequestToNextState", new Type[3]
			{
				typeof(SupporterAI.CommonState),
				typeof(SupporterAI.CommonState),
				typeof(FsmStateOrder)
			}, (Type[])null);
			if (methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null || methodInfo5 == null || methodInfo6 == null || methodInfo7 == null || methodInfo8 == null || methodInfo9 == null)
			{
				Plugin.ErrorBoth($"[AutoTower] install failed: before={methodInfo != null} beforeUpdate={methodInfo2 != null} after={methodInfo3 != null} stop={methodInfo4 != null} action={methodInfo5 != null} ridingCheck={methodInfo6 != null} timeline={methodInfo7 != null} randomTimeline={methodInfo8 != null} skillEffects={methodInfo9 != null}");
				return;
			}
			_harmony = new Harmony("com.abysssniff.autodefensivetower");
			_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_BeforeActivate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_BeforeActivateUpdate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo3, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_AfterActivate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_Stop", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo5, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_Action", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo6, (HarmonyMethod)null, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Post_CheckRidingSupporter", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo7, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_Timeline", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo8, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_RandomTimeline", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo9, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_SkillEffects", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			if (methodInfo10 != null)
			{
				_harmony.Patch((MethodBase)methodInfo10, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_RideSupporter", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo11 != null)
			{
				_harmony.Patch((MethodBase)methodInfo11, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_LeaveSupporter", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo12 != null)
			{
				_harmony.Patch((MethodBase)methodInfo12, (HarmonyMethod)null, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Post_GetFreeSupporter", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo13 != null)
			{
				_harmony.Patch((MethodBase)methodInfo13, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_SupporterRequestState", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			int num = 0;
			Type[] array = new Type[3]
			{
				typeof(SupporterMoveDefensiveUnitState),
				typeof(SupporterWaitDefensiveUnitState),
				typeof(SupporterLeaveDefensiveUnitState)
			};
			for (int i = 0; i < array.Length; i++)
			{
				MethodInfo methodInfo14 = AccessTools.Method(array[i], "StateBeginInternal", (Type[])null, (Type[])null);
				if (!(methodInfo14 == null))
				{
					_harmony.Patch((MethodBase)methodInfo14, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_SupporterStateBegin", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num++;
				}
			}
			int num2 = 0;
			array = new Type[10]
			{
				typeof(DefensiveUnitBTCheckActionRange),
				typeof(DefensiveUnitBTCheckBattleRunning),
				typeof(DefensiveUnitBTCheckRidingSupporterState),
				typeof(DefensiveUnitBTCheckSkillTargets),
				typeof(DefensiveUnitBTCheckTargetAerial),
				typeof(DefensiveUnitBTCheckTargets),
				typeof(DefensiveUnitBTIntervalActiveTimer),
				typeof(DefensiveUnitBTNextActionIsCrashConditional),
				typeof(DefensiveUnitBTRandomTimelineAction),
				typeof(DefensiveUnitBTTimelineAction)
			};
			for (int i = 0; i < array.Length; i++)
			{
				MethodInfo methodInfo15 = AccessTools.Method(array[i], "OnUpdate", (Type[])null, (Type[])null);
				if (!(methodInfo15 == null))
				{
					_harmony.Patch((MethodBase)methodInfo15, (HarmonyMethod)null, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Post_BtUpdate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num2++;
				}
			}
			int num3 = 0;
			array = new Type[5]
			{
				typeof(DefensiveUnitBTChangeAIState),
				typeof(DefensiveUnitBTClearTargetList),
				typeof(DefensiveUnitBTEnd),
				typeof(DefensiveUnitBTRangeCheckSendSucceedState),
				typeof(DefensiveUnitBTSetTargets)
			};
			for (int i = 0; i < array.Length; i++)
			{
				MethodInfo methodInfo16 = AccessTools.Method(array[i], "OnStart", (Type[])null, (Type[])null);
				if (!(methodInfo16 == null))
				{
					_harmony.Patch((MethodBase)methodInfo16, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_BtStart", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num3++;
				}
			}
			MethodInfo methodInfo17 = AccessTools.PropertySetter(typeof(DefensiveUnitSkillComponent), "OwnerRegister");
			MethodInfo methodInfo18 = AccessTools.Method(typeof(DefensiveUnitSkillComponent), "InitializeParameter", (Type[])null, (Type[])null);
			if (methodInfo17 != null)
			{
				_harmony.Patch((MethodBase)methodInfo17, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Pre_SetOwnerRegister", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo18 != null)
			{
				_harmony.Patch((MethodBase)methodInfo18, (HarmonyMethod)null, new HarmonyMethod(typeof(AutoDefensiveTowerPatch), "Post_SkillInitialize", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			Plugin.WarnBoth($"[AutoTower] installed v6 native ride handoff: native assignment, supporter move blocked; BT update={num2}, start={num3}, ownerSetter={methodInfo17 != null}, skillInitialize={methodInfo18 != null}, ride={methodInfo10 != null}, leave={methodInfo11 != null}, getFree={methodInfo12 != null}, supporterRequest={methodInfo13 != null}, supporterStates={num}.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoTower] install failed: " + ex);
		}
	}

	private static void Pre_BeforeActivate(DefensiveUnitAIBeforeActivateWaitState __instance)
	{
		if (CharacterFixes.Enabled && !((Object)(object)__instance == (Object)null) && __instance._isSupporterRideUnit)
		{
			LogOnce("NATIVE_RIDE_SEARCH_BEGIN", ((Il2CppObjectBase)__instance).Pointer, "ride=" + PointerText(__instance._supporterRide));
		}
	}

	private static void Pre_BeforeActivateUpdate(DefensiveUnitAIBeforeActivateWaitState __instance)
	{
		if (!CharacterFixes.Enabled || (Object)(object)__instance == (Object)null || !__instance._isSupporterRideUnit || (Object)(object)__instance._supporterRide == (Object)null || __instance._supporterRide.Supporter == null)
		{
			return;
		}
		try
		{
			IComponentRegister<IUnitRegister> supporter = __instance._supporterRide.Supporter;
			DefensiveUnitStatusCondition statusCondition = __instance._statusCondition;
			if (statusCondition != null)
			{
				statusCondition.AddFlag((DefensiveUnitStatusCondition.ConditionType)2);
			}
			__instance._isSupporterRideUnit = false;
			IntPtr pointer = ((Il2CppObjectBase)__instance).Pointer;
			if (BypassedBeforeStates.Add(pointer))
			{
				DefensiveUnitStatusCondition statusCondition2 = __instance._statusCondition;
				bool value = statusCondition2 != null && statusCondition2.HasFlag((DefensiveUnitStatusCondition.ConditionType)2);
				Plugin.WarnBoth($"[AutoTower] NATIVE_RIDE_HANDOFF state=BeforeActivateWait ptr=0x{pointer.ToInt64():X} supporterFlag={value} supporterRef={PointerText(supporter)}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoTower] native ride handoff failed open: " + ex.Message);
		}
	}

	private static bool Pre_SupporterRequestState(SupporterAI __instance, SupporterAI.CommonState state, SupporterAI.CommonState endToNextState, FsmStateOrder stateOrder)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Invalid comparison between Unknown and I4
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		if (!CharacterFixes.Enabled || __instance == null || (int)state != 9)
		{
			return true;
		}
		LogOnce("SUPPORTER_MOVE_BLOCKED", ((Il2CppObjectBase)__instance).Pointer, $"current={__instance.CurrentCommonState} requested={state} end={endToNextState} order={stateOrder}");
		return false;
	}

	private static void Pre_AfterActivate(DefensiveUnitAIAfterActivateWaitState __instance)
	{
		if (CharacterFixes.Enabled && !((Object)(object)__instance == (Object)null) && __instance._isSupporterRideUnit)
		{
			__instance._isSupporterRideUnit = false;
			IntPtr pointer = ((Il2CppObjectBase)__instance).Pointer;
			if (BypassedAfterStates.Add(pointer))
			{
				Plugin.WarnBoth($"[AutoTower] BYPASS state=AfterActivateWait ptr=0x{pointer.ToInt64():X}");
			}
		}
	}

	private static void Pre_Stop(DefensiveUnitAIStopState __instance)
	{
		if (CharacterFixes.Enabled && !((Object)(object)__instance == (Object)null) && __instance._isSupporterRideUnit)
		{
			__instance._isSupporterRideUnit = false;
			IntPtr pointer = ((Il2CppObjectBase)__instance).Pointer;
			if (BypassedStopStates.Add(pointer))
			{
				Plugin.WarnBoth($"[AutoTower] BYPASS state=Stop ptr=0x{pointer.ToInt64():X}");
			}
		}
	}

	private static void Pre_Action(DefensiveUnitAIActionState __instance)
	{
		if (!((Object)(object)__instance == (Object)null) && _actionLogCount < 60)
		{
			_actionLogCount++;
			Plugin.LogBoth($"[AutoTower] ACTION mode={ModeTag()} ptr=0x{((Il2CppObjectBase)__instance).Pointer.ToInt64():X} count={_actionLogCount}");
		}
	}

	private static void Post_CheckRidingSupporter(DefensiveUnitBTCheckRidingSupporterState __instance, ref TaskStatus __result)
	{
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		if (!CharacterFixes.Enabled || __instance == null || !__instance._needSupporter || (Object)(object)__instance._supporterRide == (Object)null || __instance._statusCondition == null)
		{
			return;
		}
		try
		{
			if (__instance._statusCondition.HasFlag((DefensiveUnitStatusCondition.ConditionType)2))
			{
				TaskStatus value = __result;
				if ((int)__result != 2)
				{
					__result = (TaskStatus)2;
				}
				LogOnce("RIDING_GATE", ((Il2CppObjectBase)__instance).Pointer, $"native={value} result={__result}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoTower] riding gate failed open: " + ex.Message);
		}
	}

	private static void Pre_Timeline(DefensiveUnitBTTimelineAction __instance)
	{
		LogOnce("TIMELINE_START", (__instance != null) ? ((Il2CppObjectBase)__instance).Pointer : IntPtr.Zero, "");
	}

	private static void Pre_RandomTimeline(DefensiveUnitBTRandomTimelineAction __instance)
	{
		LogOnce("RANDOM_TIMELINE_START", (__instance != null) ? ((Il2CppObjectBase)__instance).Pointer : IntPtr.Zero, "");
	}

	private static void Pre_SkillEffects(DefensiveUnitTimelineSkillComponent __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			string text = "null";
			try
			{
				text = PointerText(((DefensiveUnitSkillComponent)__instance).OwnerRegister);
			}
			catch
			{
				text = "error";
			}
			LogOnce("SKILL_EFFECTS_UPDATE", ((Il2CppObjectBase)__instance).Pointer, "owner=" + text);
		}
	}

	private unsafe static void Post_BtUpdate(object __instance, TaskStatus __result, MethodBase __originalMethod)
	{
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_012a: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		if (__instance != null && !(__originalMethod == null) && _btProbeLogCount < 240)
		{
			IntPtr intPtr = PointerOf(__instance);
			string text = __originalMethod.DeclaringType?.Name ?? "?";
			string text2 = ModeTag();
			string key = text2 + "|" + text + "|" + intPtr.ToInt64().ToString("X");
			if (!BtLastResults.TryGetValue(key, out var value) || value != __result)
			{
				BtLastResults[key] = __result;
				_btProbeLogCount++;
				Plugin.WarnBoth($"[AutoTowerProbe] mode={text2} BT node={text} ptr=0x{intPtr.ToInt64():X} result={__result} change={(((int)value == 0) ? "first" : (((object)(*(TaskStatus*)(&value))/*cast due to .constrained prefix*/).ToString() + "->" + ((object)(*(TaskStatus*)(&__result))/*cast due to .constrained prefix*/).ToString()))}");
			}
		}
	}

	private static void Pre_BtStart(object __instance, MethodBase __originalMethod)
	{
		if (__instance != null && !(__originalMethod == null))
		{
			LogOnce("BT_START_" + (__originalMethod.DeclaringType?.Name ?? "?"), PointerOf(__instance), "");
		}
	}

	private static void Pre_SetOwnerRegister(DefensiveUnitSkillComponent __instance, IComponentRegister<IUnitRegister> value)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			LogOnce("OWNER_SET", ((Il2CppObjectBase)__instance).Pointer, "value=" + PointerText(value));
		}
	}

	private static void Post_SkillInitialize(DefensiveUnitSkillComponent __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			string text = "null";
			try
			{
				text = PointerText(__instance.OwnerRegister);
			}
			catch
			{
				text = "error";
			}
			LogOnce("SKILL_INIT", ((Il2CppObjectBase)__instance).Pointer, "owner=" + text);
		}
	}

	private static void LogOnce(string marker, IntPtr pointer, string details)
	{
		string text = ModeTag();
		string item = text + "|" + marker + "|" + pointer.ToInt64().ToString("X");
		if (OnceMarkers.Add(item))
		{
			Plugin.LogBoth($"[AutoTowerProbe] mode={text} {marker} ptr=0x{pointer.ToInt64():X}" + (string.IsNullOrEmpty(details) ? "" : (" " + details)));
		}
	}

	private static void Pre_RideSupporter(DefensiveUnitSupporterRide __instance, IComponentRegister<IUnitRegister> supporter)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			LogOnce("RIDE_SUPPORTER", ((Il2CppObjectBase)__instance).Pointer, "supporter=" + PointerText(supporter));
		}
	}

	private static void Pre_LeaveSupporter(DefensiveUnitSupporterRide __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			LogOnce("LEAVE_SUPPORTER", ((Il2CppObjectBase)__instance).Pointer, "supporter=" + PointerText(__instance.Supporter));
		}
	}

	private static void Post_GetFreeSupporter(DefensiveUnitAISupporterRideLogic __instance, IComponentRegister<IUnitRegister> __result)
	{
		if (__instance != null)
		{
			LogOnce("GET_FREE_SUPPORTER", ((Il2CppObjectBase)__instance).Pointer, "result=" + PointerText(__result));
		}
	}

	private static void Pre_SupporterStateBegin(object __instance, MethodBase __originalMethod)
	{
		if (__instance != null && !(__originalMethod == null))
		{
			LogOnce("SUPPORTER_STATE_" + (__originalMethod.DeclaringType?.Name ?? "?"), PointerOf(__instance), "");
		}
	}

	private static string ModeTag()
	{
		if (!CharacterFixes.Enabled)
		{
			return "vanilla";
		}
		return "auto";
	}

	private static IntPtr PointerOf(object value)
	{
		Il2CppObjectBase val = (Il2CppObjectBase)((value is Il2CppObjectBase) ? value : null);
		if (val == null)
		{
			return IntPtr.Zero;
		}
		return val.Pointer;
	}

	private static string PointerText(object value)
	{
		IntPtr intPtr = PointerOf(value);
		if (value != null)
		{
			return $"0x{intPtr.ToInt64():X}";
		}
		return "null";
	}
}
