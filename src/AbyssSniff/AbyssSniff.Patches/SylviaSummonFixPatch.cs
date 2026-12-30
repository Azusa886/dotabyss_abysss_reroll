using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project.Ingame;
using Project.Ingame.AI;
using Project.Ingame.AI.Fsm;
using Project.Ingame.AI.Fsm.AdventurerState;
using Project.Ingame.AI.Fsm.AdventurerState.SkillSequences;
using Project.Ingame.Servant.Components;
using Project.Ingame.Skills;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class SylviaSummonFixPatch
{
	private const string HarmonyId = "com.abysssniff.sylviasummonfix";

	private const string SylviaName = "シルヴィア";

	private static Harmony _harmony;

	private static Type _characterStatusType;

	private static MethodInfo _tryCastCharacterStatus;

	private static Type[] _candidateComponentTypes;

	private static readonly object Sync = new object();

	private static readonly System.Collections.Generic.HashSet<IntPtr> TargetControllerPointers = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> TargetRegisterPointers = new System.Collections.Generic.HashSet<IntPtr>();

	public static void Initialize()
	{
		//IL_013a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0144: Expected O, but got Unknown
		//IL_015a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Expected O, but got Unknown
		try
		{
			_characterStatusType = AccessTools.TypeByName("Project.Ingame.CharacterStatus");
			_candidateComponentTypes = new Type[9]
			{
				typeof(AdventurerBattleFsmStateController),
				typeof(AssistCharacterFsmController),
				typeof(ExplorationCharacterFsmController),
				typeof(AdventurerBehaviorTreeController),
				typeof(ServantFsmStateController),
				typeof(ServantBehaviorTreeController),
				typeof(CharacterTimelineSkillComponent),
				typeof(CharacterSkillContainer),
				typeof(NewUnitSkillComponent)
			};
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(SummonContainer)).FirstOrDefault((MethodInfo m) => m.Name == "SummonMirrorCharacter" && m.GetParameters().Length == 6);
			if (_characterStatusType == null || methodInfo == null)
			{
				Plugin.ErrorBoth($"[SylviaFix] install failed: status={_characterStatusType != null} summonMirror={methodInfo != null}");
			}
			else
			{
				_harmony = new Harmony("com.abysssniff.sylviasummonfix");
				_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(SylviaSummonFixPatch), "Pre_SummonMirror", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				PatchTransitionProbe();
				Plugin.WarnBoth("[SylviaFix] installed: existing Sylvia Mirror executes its ActionNormal on FC recast.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[SylviaFix] install failed: " + ex);
		}
	}

	private static void PatchTransitionProbe()
	{
		//IL_0198: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Expected O, but got Unknown
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Expected O, but got Unknown
		//IL_01e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f0: Expected O, but got Unknown
		//IL_0207: Unknown result type (might be due to invalid IL or missing references)
		//IL_0215: Expected O, but got Unknown
		MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(AdventurerBattleFsmStateController)).FirstOrDefault((MethodInfo m) => m.Name == "OnChangeState" && m.GetParameters().Length == 2);
		MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(ActionState)).FirstOrDefault((MethodInfo m) => m.Name == "StateBeginInternal" && m.GetParameters().Length == 0);
		MethodInfo methodInfo3 = AccessTools.GetDeclaredMethods(typeof(NormalActionSequence)).FirstOrDefault((MethodInfo m) => m.Name == "SetupSkillInternal" && m.GetParameters().Length == 0);
		MethodInfo methodInfo4 = AccessTools.GetDeclaredMethods(typeof(NormalActionSequence)).FirstOrDefault((MethodInfo m) => m.Name == "ExecuteSkillInternal" && m.GetParameters().Length == 0);
		if (methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null)
		{
			throw new MissingMethodException($"transition probe hooks: change={methodInfo != null} action={methodInfo2 != null} setup={methodInfo3 != null} execute={methodInfo4 != null}");
		}
		_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(SylviaSummonFixPatch), "Pre_OnChangeState", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(SylviaSummonFixPatch), "Pre_ActionStateBegin", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		_harmony.Patch((MethodBase)methodInfo3, new HarmonyMethod(typeof(SylviaSummonFixPatch), "Pre_NormalSetup", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		_harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(typeof(SylviaSummonFixPatch), "Pre_NormalExecute", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
	}

	private static void Pre_SummonMirror(SummonContainer __instance, int maxSummonCount)
	{
		//IL_0269: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			if ((Object)(object)__instance == (Object)null || maxSummonCount <= 0 || !SylviaSummonProbePatch.IsFcWindowActiveForFix())
			{
				return;
			}
			string text = RegisterName(__instance._register);
			if (text != "シルヴィア")
			{
				return;
			}
			Il2CppSystem.Collections.Generic.List<IComponentRegister<IUnitRegister>> mirrorSummonUnits = __instance.MirrorSummonUnits;
			if (mirrorSummonUnits == null || mirrorSummonUnits.Count < maxSummonCount)
			{
				return;
			}
			for (int i = 0; i < mirrorSummonUnits.Count; i++)
			{
				IComponentRegister<IUnitRegister> val = mirrorSummonUnits[i];
				CharacterSkillContainer val2 = FindComponent<CharacterSkillContainer>((object)val);
				AdventurerBattleFsmStateController val3 = FindComponent<AdventurerBattleFsmStateController>((object)val);
				if ((Object)(object)val2 == (Object)null || val3 == null)
				{
					Plugin.WarnBoth($"[SylviaFix] MIRROR_ACTION_MISSING owner={text} index={i} skills={(Object)(object)val2 != (Object)null} fsm={val3 != null} components=[{DescribeComponents(val)}]");
					continue;
				}
				string value = (((Object)(object)((FsmStateController)val3).CurrentState == (Object)null) ? "<null>" : $"{((FsmStateController)val3).CurrentState.CategoryId}/{((FsmStateController)val3).CurrentState.StateId}");
				bool value2 = val2.IsSkillExecuting();
				lock (Sync)
				{
					TargetControllerPointers.Add(NativePointer(val3));
					TargetRegisterPointers.Add(NativePointer(val));
				}
				val2.SetSkillType((ActionSkillType)10);
				Il2CppSystem.ValueTuple<int, int> val4 = new Il2CppSystem.ValueTuple<int, int>(0, 5);
				bool value3 = ((FsmStateController)val3).RequestToNextState(val4, (FsmStateOrder)10);
				Plugin.WarnBoth($"[SylviaFix] MIRROR_ACTION owner={text} index={i} before={value} wasExecuting={value2} skill={val2.CurrentSkillType} requestAccepted={value3}");
			}
			Plugin.WarnBoth($"[SylviaFix] FC_RECAST owner={text} mirrors={mirrorSummonUnits.Count} max={maxSummonCount} " + "mode=ActionNormal");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[SylviaFix] FC recast failed open: " + ex.Message);
		}
	}

	private static void Pre_OnChangeState(AdventurerBattleFsmStateController __instance, FsmStateBase beforeState, FsmStateBase currentState)
	{
		if (IsTargetController(__instance))
		{
			Plugin.WarnBoth("[SylviaFix] FSM_CHANGE before=" + StateText(beforeState) + " current=" + StateText(currentState));
		}
	}

	private static void Pre_ActionStateBegin(object __instance)
	{
		if (IsTargetStateObject(__instance))
		{
			Plugin.WarnBoth("[SylviaFix] ACTION_STATE_BEGIN type=" + __instance.GetType().FullName);
		}
	}

	private static void Pre_NormalSetup(object __instance)
	{
		if (IsTargetStateObject(__instance))
		{
			Plugin.WarnBoth("[SylviaFix] NORMAL_SETUP type=" + __instance.GetType().FullName);
		}
	}

	private static void Pre_NormalExecute(object __instance)
	{
		if (IsTargetStateObject(__instance))
		{
			Plugin.WarnBoth("[SylviaFix] NORMAL_EXECUTE type=" + __instance.GetType().FullName);
		}
	}

	private static bool IsTargetController(object controller)
	{
		IntPtr intPtr = NativePointer(controller);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		lock (Sync)
		{
			return TargetControllerPointers.Contains(intPtr);
		}
	}

	private static bool IsTargetStateObject(object stateObject)
	{
		try
		{
			IntPtr intPtr = NativePointer(AccessTools.Property(stateObject.GetType(), "_register")?.GetValue(stateObject) ?? AccessTools.Field(stateObject.GetType(), "_register")?.GetValue(stateObject));
			if (intPtr == IntPtr.Zero)
			{
				return false;
			}
			lock (Sync)
			{
				return TargetRegisterPointers.Contains(intPtr);
			}
		}
		catch
		{
			return false;
		}
	}

	private static string StateText(FsmStateBase state)
	{
		if (!((Object)(object)state == (Object)null))
		{
			return $"{state.CategoryId}/{state.StateId}:{((object)state).GetType().Name}";
		}
		return "<null>";
	}

	private static string DescribeComponents(object register)
	{
		try
		{
			if (register == null)
			{
				return "register=null";
			}
			object obj = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null)?.Invoke(register, null);
			if (obj == null)
			{
				return "components=null";
			}
			MethodInfo methodInfo = AccessTools.Method(obj.GetType(), "get_Count", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(obj.GetType(), "get_Item", (Type[])null, (Type[])null);
			if (methodInfo == null || methodInfo2 == null)
			{
				return "components=unreadable";
			}
			int num = (int)methodInfo.Invoke(obj, null);
			System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
			for (int i = 0; i < num; i++)
			{
				object component = methodInfo2.Invoke(obj, new object[1] { i });
				Type[] candidateComponentTypes = _candidateComponentTypes;
				foreach (Type type in candidateComponentTypes)
				{
					object obj2 = TryCast(component, type);
					if (obj2 != null)
					{
						list.Add($"{i}:{type.FullName}{DescribeCandidate(obj2)}");
					}
				}
			}
			return $"count={num};hits={string.Join("|", list)}";
		}
		catch (Exception ex)
		{
			return "error:" + ex.Message;
		}
	}

	private static object TryCast(object component, Type targetType)
	{
		if (component == null || targetType == null)
		{
			return null;
		}
		try
		{
			return component.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)?.MakeGenericMethod(targetType).Invoke(component, null);
		}
		catch
		{
			return null;
		}
	}

	private static string DescribeCandidate(object value)
	{
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			AdventurerBattleFsmStateController val = (AdventurerBattleFsmStateController)((value is AdventurerBattleFsmStateController) ? value : null);
			if (val != null)
			{
				FsmStateBase currentState = ((FsmStateController)val).CurrentState;
				return ((Object)(object)currentState == (Object)null) ? "(current=null)" : $"(current={currentState.CategoryId}/{currentState.StateId})";
			}
			ServantFsmStateController val2 = (ServantFsmStateController)((value is ServantFsmStateController) ? value : null);
			if (val2 != null)
			{
				FsmStateBase currentState2 = ((FsmStateController)val2).CurrentState;
				return ((Object)(object)currentState2 == (Object)null) ? "(current=null)" : $"(current={currentState2.CategoryId}/{currentState2.StateId})";
			}
			CharacterSkillContainer val3 = (CharacterSkillContainer)((value is CharacterSkillContainer) ? value : null);
			if (val3 != null)
			{
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(59, 5);
				defaultInterpolatedStringHandler.AppendLiteral("(current=");
				defaultInterpolatedStringHandler.AppendFormatted<ActionSkillType>(val3.CurrentSkillType);
				defaultInterpolatedStringHandler.AppendLiteral(",executing=");
				defaultInterpolatedStringHandler.AppendFormatted(val3.IsSkillExecuting());
				defaultInterpolatedStringHandler.AppendLiteral(",");
				defaultInterpolatedStringHandler.AppendLiteral("normalAsset=");
				UnitSkillAsset actionNormalAsset = val3.ActionNormalAsset;
				defaultInterpolatedStringHandler.AppendFormatted((actionNormalAsset != null) ? ((Object)actionNormalAsset).name : null);
				defaultInterpolatedStringHandler.AppendLiteral(",actionAsset=");
				UnitSkillAsset actionSkillAsset = val3.ActionSkillAsset;
				defaultInterpolatedStringHandler.AppendFormatted((actionSkillAsset != null) ? ((Object)actionSkillAsset).name : null);
				defaultInterpolatedStringHandler.AppendLiteral(",");
				defaultInterpolatedStringHandler.AppendLiteral("chainAsset=");
				UnitSkillAsset chainSkillAsset = val3.ChainSkillAsset;
				defaultInterpolatedStringHandler.AppendFormatted((chainSkillAsset != null) ? ((Object)chainSkillAsset).name : null);
				defaultInterpolatedStringHandler.AppendLiteral(")");
				return defaultInterpolatedStringHandler.ToStringAndClear();
			}
		}
		catch (Exception ex)
		{
			return "(describeError=" + ex.Message + ")";
		}
		return "";
	}

	private static IntPtr NativePointer(object value)
	{
		try
		{
			Il2CppObjectBase val = (Il2CppObjectBase)((value is Il2CppObjectBase) ? value : null);
			return (val != null) ? val.Pointer : IntPtr.Zero;
		}
		catch
		{
			return IntPtr.Zero;
		}
	}

	private static T FindComponent<T>(object register) where T : Il2CppObjectBase
	{
		try
		{
			if (register == null)
			{
				return default(T);
			}
			object obj = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null)?.Invoke(register, null);
			if (obj == null)
			{
				return default(T);
			}
			MethodInfo methodInfo = AccessTools.Method(obj.GetType(), "get_Count", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(obj.GetType(), "get_Item", (Type[])null, (Type[])null);
			if (methodInfo == null || methodInfo2 == null)
			{
				return default(T);
			}
			int num = (int)methodInfo.Invoke(obj, null);
			for (int i = 0; i < num; i++)
			{
				object? obj2 = methodInfo2.Invoke(obj, new object[1] { i });
				Il2CppObjectBase val = (Il2CppObjectBase)((obj2 is Il2CppObjectBase) ? obj2 : null);
				if (val != null)
				{
					T val2 = val.TryCast<T>();
					if (val2 != null)
					{
						return val2;
					}
				}
			}
		}
		catch
		{
		}
		return default(T);
	}

	private static string RegisterName(object register)
	{
		try
		{
			object obj = FindComponentByRuntimeType(register, _characterStatusType);
			if (obj == null)
			{
				return "?";
			}
			return AccessTools.Method(obj.GetType(), "get_Name", (Type[])null, (Type[])null)?.Invoke(obj, null)?.ToString() ?? "?";
		}
		catch
		{
			return "?";
		}
	}

	private static object FindComponentByRuntimeType(object register, Type targetType)
	{
		if (register == null || targetType == null)
		{
			return null;
		}
		object obj = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null)?.Invoke(register, null);
		if (obj == null)
		{
			return null;
		}
		MethodInfo methodInfo = AccessTools.Method(obj.GetType(), "get_Count", (Type[])null, (Type[])null);
		MethodInfo methodInfo2 = AccessTools.Method(obj.GetType(), "get_Item", (Type[])null, (Type[])null);
		if (methodInfo == null || methodInfo2 == null)
		{
			return null;
		}
		int num = (int)methodInfo.Invoke(obj, null);
		for (int i = 0; i < num; i++)
		{
			object obj2 = methodInfo2.Invoke(obj, new object[1] { i });
			if (obj2 == null)
			{
				continue;
			}
			if (_tryCastCharacterStatus == null)
			{
				MethodInfo methodInfo3 = obj2.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
				if (methodInfo3 == null)
				{
					continue;
				}
				_tryCastCharacterStatus = methodInfo3.MakeGenericMethod(targetType);
			}
			object obj3;
			try
			{
				obj3 = _tryCastCharacterStatus.Invoke(obj2, null);
			}
			catch
			{
				obj3 = null;
			}
			if (obj3 != null)
			{
				return obj3;
			}
		}
		return null;
	}
}
