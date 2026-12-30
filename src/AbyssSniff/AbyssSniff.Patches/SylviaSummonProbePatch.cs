using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Project.Ingame;
using Project.Ingame.Skills;
using UnityEngine;

namespace AbyssSniff.Patches;

public static class SylviaSummonProbePatch
{
	private const string HarmonyId = "com.abysssniff.sylviasummonprobe";

	private const float FcWindowSeconds = 15f;

	private const float DuplicateLogSeconds = 5f;

	private static readonly Dictionary<string, float> LastLogAt = new Dictionary<string, float>();

	private static Harmony _harmony;

	private static float _fcWindowUntil;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.sylviasummonprobe");
			PatchPrefix(typeof(ForceChainController), "ChainSkillSequenceAsync", "Pre_ChainSkillSequence");
			PatchCharacterChainEntry("Project.Ingame.AI.Fsm.AdventurerState.SkillSequences.ChainSkillSequence");
			PatchCharacterChainEntry("Project.Ingame.AI.Fsm.SupporterState.SkillSequences.ChainSkillSequence");
			PatchPrefix(typeof(SkillEffectSummonServant), "Execute", "Pre_ServantEffect");
			PatchPrefix(typeof(SkillEffectSummonMirror), "Execute", "Pre_MirrorEffect");
			PatchPrefix(typeof(SummonContainer), "SummonServantCharacter", "Pre_SummonServant");
			PatchPrefix(typeof(SummonContainer), "SummonMirrorCharacter", "Pre_SummonMirror");
			PatchPostfix(typeof(SkillExecuteConditionServantSummonExist), "IsSatisfied", "Post_Condition");
			PatchPostfix(typeof(SkillExecuteConditionServantSummonNotExist), "IsSatisfied", "Post_Condition");
			PatchPostfix(typeof(SkillExecuteConditionMirrorSummonExist), "IsSatisfied", "Post_Condition");
			PatchPostfix(typeof(SkillExecuteConditionMirrorSummonNotExist), "IsSatisfied", "Post_Condition");
			Plugin.WarnBoth("[SylviaProbe] installed (read-only FC summon-path monitoring).");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[SylviaProbe] install failed: " + ex);
		}
	}

	private static void PatchPrefix(Type type, string methodName, string patchName)
	{
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Expected O, but got Unknown
		MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo m) => m.Name == methodName);
		if (methodInfo == null)
		{
			throw new MissingMethodException(type.FullName, methodName);
		}
		_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(SylviaSummonProbePatch), patchName, (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
	}

	private static void PatchPostfix(Type type, string methodName, string patchName)
	{
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Expected O, but got Unknown
		MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo m) => m.Name == methodName);
		if (methodInfo == null)
		{
			throw new MissingMethodException(type.FullName, methodName);
		}
		_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(SylviaSummonProbePatch), patchName, (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
	}

	private static void PatchCharacterChainEntry(string typeName)
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Expected O, but got Unknown
		Type type = AccessTools.TypeByName(typeName);
		if (!(type == null))
		{
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo m) => m.Name == "SetupSkillInternal" && m.GetParameters().Length == 0);
			if (!(methodInfo == null))
			{
				_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(SylviaSummonProbePatch), "Pre_CharacterChainSkill", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
		}
	}

	private static void Pre_ChainSkillSequence()
	{
		_fcWindowUntil = Time.realtimeSinceStartup + 15f;
		Log("FC_CHAIN_START", force: true);
	}

	private static void Pre_CharacterChainSkill(object __instance)
	{
		_fcWindowUntil = Time.realtimeSinceStartup + 15f;
		Log("CHARACTER_CHAIN_SKILL_START type=" + (__instance?.GetType().FullName ?? "<null>"), force: true);
	}

	private static void Pre_ServantEffect(SkillExecuteParameter parameter)
	{
		Log("EFFECT path=Servant " + DescribeParameter(parameter), force: true);
	}

	private static void Pre_MirrorEffect(SkillExecuteParameter parameter)
	{
		Log("EFFECT path=Mirror " + DescribeParameter(parameter), force: true);
	}

	private static void Pre_SummonServant(SummonContainer __instance, int maxSummonCount, float parameterRatio, SummonLifeController.DeathType deathType, float lifeTime)
	{
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		Log($"SUMMON_CALL path=Servant existing={SafeCount((__instance != null) ? __instance.ServantSummonUnits : null)} max={maxSummonCount} ratio={parameterRatio:0.###} death={deathType} life={lifeTime:0.###}", force: true);
	}

	private static void Pre_SummonMirror(SummonContainer __instance, int maxSummonCount, float parameterRatio, SummonLifeController.DeathType deathType, float lifeTime)
	{
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		Log($"SUMMON_CALL path=Mirror existing={SafeCount((__instance != null) ? __instance.MirrorSummonUnits : null)} max={maxSummonCount} ratio={parameterRatio:0.###} death={deathType} life={lifeTime:0.###}", force: true);
	}

	private static void Post_Condition(object __instance, bool __result)
	{
		if (__instance != null)
		{
			string name = __instance.GetType().Name;
			Log($"CONDITION type={name} result={__result} fcWindow={InFcWindow()}");
		}
	}

	private static bool InFcWindow()
	{
		return Time.realtimeSinceStartup <= _fcWindowUntil;
	}

	internal static bool IsFcWindowActiveForFix()
	{
		return InFcWindow();
	}

	private static int SafeCount(object list)
	{
		if (list == null)
		{
			return -1;
		}
		try
		{
			object obj = AccessTools.Property(list.GetType(), "Count")?.GetValue(list) ?? AccessTools.Method(list.GetType(), "get_Count", (Type[])null, (Type[])null)?.Invoke(list, null);
			return (obj == null) ? (-1) : Convert.ToInt32(obj);
		}
		catch
		{
			return -1;
		}
	}

	private static string DescribeParameter(object parameter)
	{
		if (parameter == null)
		{
			return "parameter=<null>";
		}
		try
		{
			Type type = parameter.GetType();
			List<string> list = new List<string>();
			string[] array = new string[5] { "Skill", "SkillLevel", "OwnerRegister", "SelfRegister", "SkillInformation" };
			foreach (string text in array)
			{
				object obj = AccessTools.Property(type, text)?.GetValue(parameter) ?? AccessTools.Field(type, text)?.GetValue(parameter) ?? AccessTools.Property(type, "_" + text + "_k__BackingField")?.GetValue(parameter);
				if (obj != null)
				{
					list.Add(text + "=" + DescribeValue(obj));
				}
			}
			return (list.Count == 0) ? ("parameterType=" + type.Name) : string.Join(" ", list);
		}
		catch (Exception ex)
		{
			return "parameterReadError=" + ex.Message;
		}
	}

	private static string DescribeValue(object value)
	{
		if (value == null)
		{
			return "<null>";
		}
		try
		{
			string text = AccessTools.Property(value.GetType(), "Name")?.GetValue(value)?.ToString();
			return string.IsNullOrEmpty(text) ? value.GetType().Name : (value.GetType().Name + "(" + text + ")");
		}
		catch
		{
			return value.GetType().Name;
		}
	}

	private static void Log(string message, bool force = false)
	{
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		if (!force)
		{
			if (LastLogAt.TryGetValue(message, out var value) && realtimeSinceStartup - value < 5f)
			{
				return;
			}
			LastLogAt[message] = realtimeSinceStartup;
		}
		Plugin.WarnBoth("[SylviaProbe] " + message);
	}
}
