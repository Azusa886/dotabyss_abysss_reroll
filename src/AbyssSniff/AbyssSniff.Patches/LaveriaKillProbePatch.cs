using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project.Ingame;
using Project.Ingame.Abilities;
using Project.Ingame.BattleTrigger;

namespace AbyssSniff.Patches;

public static class LaveriaKillProbePatch
{
	private sealed class TriggerObservation
	{
		public string OwnerName;

		public float Threshold;
	}

	private const string HarmonyId = "com.abysssniff.laveriakillprobe";

	private const string LaveriaName = "ラヴェリア";

	private const long BlazeEdgeEffectId = 10043L;

	private static readonly object Sync = new object();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, TriggerObservation> ObservedTriggers = new System.Collections.Generic.Dictionary<IntPtr, TriggerObservation>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> TargetTriggers = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.Dictionary<Type, MethodInfo> NameGetters = new System.Collections.Generic.Dictionary<Type, MethodInfo>();

	private static Harmony _harmony;

	private static Type _characterStatusType;

	private static MethodInfo _tryCastCharacterStatus;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		//IL_025a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0268: Expected O, but got Unknown
		//IL_027f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0294: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a1: Expected O, but got Unknown
		//IL_02a1: Expected O, but got Unknown
		//IL_02b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_02da: Expected O, but got Unknown
		//IL_02da: Expected O, but got Unknown
		//IL_02f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0306: Unknown result type (might be due to invalid IL or missing references)
		//IL_0313: Expected O, but got Unknown
		//IL_0313: Expected O, but got Unknown
		//IL_0324: Unknown result type (might be due to invalid IL or missing references)
		//IL_032b: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.laveriakillprobe");
			_characterStatusType = AccessTools.TypeByName("Project.Ingame.CharacterStatus");
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(BattleTriggerDeadEnemy)).FirstOrDefault((MethodInfo m) => m.Name == "Initialize" && m.GetParameters().Length == 2);
			MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(BattleTriggerDeadEnemy)).FirstOrDefault((MethodInfo m) => m.Name.Contains("Initialize_b__2_0", StringComparison.Ordinal));
			MethodInfo methodInfo3 = AccessTools.GetDeclaredMethods(typeof(BattleTriggerDeadEnemy)).FirstOrDefault((MethodInfo m) => m.Name == "CheckComplete" && m.GetParameters().Length == 1);
			MethodInfo methodInfo4 = AccessTools.GetDeclaredMethods(typeof(BattleTriggerDeadEnemy)).FirstOrDefault((MethodInfo m) => m.Name == "Complete" && m.GetParameters().Length == 0);
			System.Collections.Generic.List<MethodInfo> list = (from m in AccessTools.GetDeclaredMethods(typeof(AbilityController))
				where m.Name == "AddAbility" && m.ReturnType == typeof(AbilityBase)
				select m).ToList();
			if (_characterStatusType == null || methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null || list.Count == 0)
			{
				Plugin.ErrorBoth($"[LaveriaProbe] install failed: status={_characterStatusType != null} initialize={methodInfo != null} callback={methodInfo2 != null} check={methodInfo3 != null} complete={methodInfo4 != null} addAbility={list.Count}");
				return;
			}
			_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(LaveriaKillProbePatch), "Pre_Initialize", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(LaveriaKillProbePatch), "Pre_DeadUnitCallback", (Type[])null), new HarmonyMethod(typeof(LaveriaKillProbePatch), "Post_DeadUnitCallback", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo3, new HarmonyMethod(typeof(LaveriaKillProbePatch), "Pre_CheckComplete", (Type[])null), new HarmonyMethod(typeof(LaveriaKillProbePatch), "Post_CheckComplete", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(typeof(LaveriaKillProbePatch), "Pre_Complete", (Type[])null), new HarmonyMethod(typeof(LaveriaKillProbePatch), "Post_Complete", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			HarmonyMethod val = new HarmonyMethod(typeof(LaveriaKillProbePatch), "Post_AddAbility", (Type[])null);
			foreach (MethodInfo item in list)
			{
				_harmony.Patch((MethodBase)item, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			Plugin.WarnBoth($"[LaveriaProbe] installed read-only: owner={"ラヴェリア"} effect={10043} AddAbilityOverloads={list.Count}");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaProbe] install failed: " + ex);
		}
	}

	private static void Pre_Initialize(BattleTriggerDeadEnemy __instance, IComponentRegister<IUnitRegister> register, float threshold)
	{
		try
		{
			IntPtr intPtr = NativePointer(__instance);
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			string text = RegisterName(register);
			lock (Sync)
			{
				TargetTriggers.Remove(intPtr);
				if (text == "ラヴェリア")
				{
					ObservedTriggers[intPtr] = new TriggerObservation
					{
						OwnerName = text,
						Threshold = threshold
					};
				}
				else
				{
					ObservedTriggers.Remove(intPtr);
				}
			}
			if (text == "ラヴェリア")
			{
				Log($"INITIALIZE trigger={PointerText(intPtr)} owner={text} threshold={threshold:R}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaProbe] initialize probe failed open: " + ex.Message);
		}
	}

	private static void Post_AddAbility(AbilityController __instance, AbilityBase __result)
	{
		if (__result == null)
		{
			return;
		}
		try
		{
			long abilityEffectId = __result.AbilityEffectId;
			string text = RegisterName(((__instance != null) ? __instance._register : null) ?? __result._register);
			bool flag = text == "ラヴェリア" && abilityEffectId == 10043;
			System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
			Il2CppSystem.Collections.Generic.List<BattleTriggerBase> activateTriggers = __result.ActivateTriggers;
			if (activateTriggers != null)
			{
				for (int i = 0; i < activateTriggers.Count; i++)
				{
					BattleTriggerBase val = activateTriggers[i];
					if (val == null)
					{
						continue;
					}
					IntPtr intPtr = NativePointer(val);
					bool flag2 = ((Il2CppObjectBase)val).TryCast<BattleTriggerDeadEnemy>() != null;
					if (intPtr != IntPtr.Zero && flag2)
					{
						TriggerObservation value;
						lock (Sync)
						{
							TargetTriggers.Remove(intPtr);
							ObservedTriggers.TryGetValue(intPtr, out value);
							if (flag)
							{
								TargetTriggers.Add(intPtr);
							}
						}
						list.Add("DeadEnemy@" + PointerText(intPtr) + ((value == null) ? "(threshold=?)" : $"(threshold={value.Threshold:R})"));
					}
					else
					{
						list.Add(((object)val).GetType().Name);
					}
				}
			}
			if (text == "ラヴェリア" || abilityEffectId == 10043)
			{
				Log($"ABILITY_MAP owner={text} effect={abilityEffectId} level={__result.Level} target={flag} triggers=[{string.Join(",", list)}]", force: true);
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaProbe] ability mapping failed open: " + ex.Message);
		}
	}

	private static void Pre_DeadUnitCallback(BattleTriggerDeadEnemy __instance, Project.Ingame.IngamePubSub.DeadUnit deadUnit, out bool __state)
	{
		__state = ReadComplete(__instance);
		if (IsTarget(__instance))
		{
			Log($"CALLBACK_PRE dead={RegisterName(deadUnit.Unit)} complete={__state}");
		}
	}

	private static void Post_DeadUnitCallback(BattleTriggerDeadEnemy __instance, Project.Ingame.IngamePubSub.DeadUnit deadUnit, bool __state)
	{
		if (IsTarget(__instance))
		{
			Log($"CALLBACK_POST dead={RegisterName(deadUnit.Unit)} complete={__state}->{ReadComplete(__instance)}");
		}
	}

	private static void Pre_CheckComplete(BattleTriggerDeadEnemy __instance, IComponentRegister<IUnitRegister> deadUnit, out bool __state)
	{
		__state = ReadComplete(__instance);
		if (IsTarget(__instance))
		{
			Log($"CHECK_PRE dead={RegisterName(deadUnit)} complete={__state}");
		}
	}

	private static void Post_CheckComplete(BattleTriggerDeadEnemy __instance, IComponentRegister<IUnitRegister> deadUnit, bool __state)
	{
		if (IsTarget(__instance))
		{
			Log($"CHECK_POST dead={RegisterName(deadUnit)} complete={__state}->{ReadComplete(__instance)}");
		}
	}

	private static void Pre_Complete(BattleTriggerDeadEnemy __instance, out bool __state)
	{
		__state = ReadComplete(__instance);
		if (IsTarget(__instance))
		{
			Log($"COMPLETE_PRE complete={__state}");
		}
	}

	private static void Post_Complete(BattleTriggerDeadEnemy __instance, bool __state)
	{
		if (IsTarget(__instance))
		{
			Log($"COMPLETE_POST complete={__state}->{ReadComplete(__instance)}");
		}
	}

	private static bool IsTarget(BattleTriggerDeadEnemy trigger)
	{
		IntPtr intPtr = NativePointer(trigger);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		lock (Sync)
		{
			return TargetTriggers.Contains(intPtr);
		}
	}

	private static bool ReadComplete(BattleTriggerDeadEnemy trigger)
	{
		try
		{
			return ((trigger == null) ? ((bool?)null) : ((BattleTriggerBase)trigger).IsComplete?.Value) == true;
		}
		catch
		{
			return false;
		}
	}

	private static string RegisterName(object register)
	{
		try
		{
			if (register == null || _characterStatusType == null)
			{
				return "?";
			}
			object obj = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null)?.Invoke(register, null);
			if (obj == null)
			{
				return "?";
			}
			MethodInfo methodInfo = AccessTools.Method(obj.GetType(), "get_Count", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(obj.GetType(), "get_Item", (Type[])null, (Type[])null);
			if (methodInfo == null || methodInfo2 == null)
			{
				return "?";
			}
			int num = (int)methodInfo.Invoke(obj, null);
			for (int i = 0; i < num; i++)
			{
				object obj2 = TryCastCharacterStatus(methodInfo2.Invoke(obj, new object[1] { i }));
				if (obj2 != null)
				{
					Type type = obj2.GetType();
					if (!NameGetters.TryGetValue(type, out var value))
					{
						value = AccessTools.Method(type, "get_Name", (Type[])null, (Type[])null);
						NameGetters[type] = value;
					}
					return value?.Invoke(obj2, null)?.ToString() ?? "?";
				}
			}
		}
		catch
		{
		}
		return "?";
	}

	private static object TryCastCharacterStatus(object component)
	{
		try
		{
			if (component == null || _characterStatusType == null)
			{
				return null;
			}
			if (_tryCastCharacterStatus == null)
			{
				MethodInfo methodInfo = component.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
				if (methodInfo == null)
				{
					return null;
				}
				_tryCastCharacterStatus = methodInfo.MakeGenericMethod(_characterStatusType);
			}
			return _tryCastCharacterStatus.Invoke(component, null);
		}
		catch
		{
			return null;
		}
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

	private static string PointerText(IntPtr pointer)
	{
		return "0x" + pointer.ToInt64().ToString("X");
	}

	private static void Log(string message, bool force = false)
	{
		if (force)
		{
			Plugin.WarnBoth("[LaveriaProbe] " + message);
		}
		else
		{
			Plugin.LogBoth("[LaveriaProbe] " + message);
		}
	}
}
