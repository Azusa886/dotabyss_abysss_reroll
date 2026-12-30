using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AbyssSniff.Reroll;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project;
using Project.Ingame;
using Project.Ingame.Abilities;
using Project.Ingame.BattleTrigger;
using Project.Master;
using Project.User;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class BuffBugFixPatch
{
	private enum TaggedSource
	{
		None,
		DarkStaff,
		ForestMantle,
		PassionPickaxe,
		Android
	}

	private sealed class AbilityTag
	{
		public TaggedSource Source;

		public long EnchantmentNo;

		public long EffectId;

		public int Level;
	}

	private sealed class AddBuffState
	{
		public bool ForestCandidate;

		public bool DarkStaffConditionCandidate;

		public bool TakenDamageUpCandidate;

		public IntPtr Pointer;

		public int UniqueId;

		public IntPtr ControllerPointer;

		public IntPtr ReceiverPointer;

		public int PerStackValue;

		public int Stack;

		public int TotalValue;

		public int TakenDamageBeforeCount;

		public int TakenDamageBeforeSum;

		public int TakenDamageIncomingValue;
	}

	private sealed class DarkStaffBuffState
	{
		public BuffController Controller;

		public IntPtr ControllerPointer;

		public IntPtr ReceiverPointer;

		public IntPtr BuffPointer;

		public int UniqueId;

		public int PerStackValue;
	}

	private sealed class ActiveExecution
	{
		public AbilityTag Tag;

		public BattleTriggerSituationService TriggerService;

		public IComponentRegister<IUnitRegister> Target;
	}

	private const string HarmonyId = "com.abysssniff.buffbugfix";

	private const long DarkStaffEnchantmentNo = 1018L;

	private const long ForestMantleEnchantmentNo = 1028L;

	private const long PassionPickaxeEnchantmentNo = 1311L;

	private const long DarkFrozenDamageEffectId = 11018L;

	private const long DarkAbnormalApplyEffectId = 13021L;

	private const long ForestAttackEffectId = 11028L;

	private const long PassionPickaxeEffectId = 13024L;

	private const long AndroidEffectId = 10093L;

	private const int DarkStaffPassionStackMax = 20;

	private static readonly Regex DescriptionPercentPattern = new Regex("(?<![\\d.])\\d+(?:\\.\\d+)?(?=%%?)", RegexOptions.CultureInvariant);

	private static readonly object Sync = new object();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, AbilityTag> AbilityDataTags = new System.Collections.Generic.Dictionary<IntPtr, AbilityTag>();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, AbilityTag> AbilityModelTags = new System.Collections.Generic.Dictionary<IntPtr, AbilityTag>();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, AbilityTag> AbilityTags = new System.Collections.Generic.Dictionary<IntPtr, AbilityTag>();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, int> ForestBuffs = new System.Collections.Generic.Dictionary<IntPtr, int>();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, DarkStaffBuffState> DarkStaffConditionBuffs = new System.Collections.Generic.Dictionary<IntPtr, DarkStaffBuffState>();

	private static readonly System.Collections.Generic.Dictionary<(IntPtr Controller, BuffSourceType Source), (int Max, int Sum)> TakenDamageAggregateStates = new System.Collections.Generic.Dictionary<(IntPtr, BuffSourceType), (int, int)>();

	private static Harmony _harmony;

	[ThreadStatic]
	private static ActiveExecution _activeExecution;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		//IL_0357: Unknown result type (might be due to invalid IL or missing references)
		//IL_0364: Expected O, but got Unknown
		//IL_037c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0389: Expected O, but got Unknown
		//IL_03a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ae: Expected O, but got Unknown
		//IL_03c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e7: Expected O, but got Unknown
		//IL_03e7: Expected O, but got Unknown
		//IL_03ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0414: Unknown result type (might be due to invalid IL or missing references)
		//IL_0421: Expected O, but got Unknown
		//IL_0421: Expected O, but got Unknown
		//IL_0439: Unknown result type (might be due to invalid IL or missing references)
		//IL_0447: Expected O, but got Unknown
		//IL_0460: Unknown result type (might be due to invalid IL or missing references)
		//IL_046d: Expected O, but got Unknown
		//IL_047e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0485: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.buffbugfix");
			MethodInfo methodInfo = FindEquipmentAbilityMap();
			MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(AbilityController)).FirstOrDefault((MethodInfo m) => m.Name == "AddAbility" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(Project.Ingame.Abilities.AbilityData));
			MethodInfo methodInfo3 = AccessTools.GetDeclaredMethods(typeof(AbilityController)).FirstOrDefault((MethodInfo m) => m.Name == "AddAbility" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(AbilityEffectModel));
			MethodInfo methodInfo4 = AccessTools.GetDeclaredMethods(typeof(AbilityBuffApply)).FirstOrDefault((MethodInfo m) => m.Name == "ExecuteInternal" && m.GetParameters().Length == 1);
			MethodInfo methodInfo5 = AccessTools.GetDeclaredMethods(typeof(BuffController)).FirstOrDefault((MethodInfo m) => m.Name == "AddBuff" && m.GetParameters().Length == 2);
			MethodInfo methodInfo6 = AccessTools.GetDeclaredMethods(typeof(BuffController)).FirstOrDefault((MethodInfo m) => m.Name == "IsEnableAdditionWithCheckCoexistence" && m.GetParameters().Length == 2);
			MethodInfo methodInfo7 = AccessTools.GetDeclaredMethods(typeof(BuffController)).FirstOrDefault((MethodInfo m) => m.Name == "MaxIfEnable" && m.GetParameters().Length == 2);
			MethodInfo methodInfo8 = AccessTools.Method(typeof(StackBuffBase), "SetStack", (Type[])null, (Type[])null);
			MethodInfo methodInfo9 = AccessTools.Method(typeof(StackBuffBase), "IncreaseStack", (Type[])null, (Type[])null);
			MethodInfo methodInfo10 = AccessTools.Method(typeof(StackBuffBase), "DecreaseStack", (Type[])null, (Type[])null);
			if (methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null || methodInfo5 == null || methodInfo6 == null || methodInfo7 == null || methodInfo8 == null || methodInfo9 == null || methodInfo10 == null)
			{
				Plugin.ErrorBoth($"[BuffFix] install failed: equipmentMap={methodInfo != null}, addAbilityData={methodInfo2 != null}, addAbilityModel={methodInfo3 != null}, executeBuff={methodInfo4 != null}, addBuff={methodInfo5 != null}, coexistence={methodInfo6 != null}, maxIfEnable={methodInfo7 != null}, stackHooks={methodInfo8 != null && methodInfo9 != null && methodInfo10 != null}");
			}
			else
			{
				_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(BuffBugFixPatch), "Post_MapEquipmentAbility", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo2, (HarmonyMethod)null, new HarmonyMethod(typeof(BuffBugFixPatch), "Post_AddAbilityData", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo3, (HarmonyMethod)null, new HarmonyMethod(typeof(BuffBugFixPatch), "Post_AddAbilityModel", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(typeof(BuffBugFixPatch), "Pre_ExecuteBuff", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, new HarmonyMethod(typeof(BuffBugFixPatch), "Final_ExecuteBuff", (Type[])null), (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo5, new HarmonyMethod(typeof(BuffBugFixPatch), "Pre_AddBuff", (Type[])null), new HarmonyMethod(typeof(BuffBugFixPatch), "Post_AddBuff", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo6, new HarmonyMethod(typeof(BuffBugFixPatch), "Pre_CheckCoexistence", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo7, (HarmonyMethod)null, new HarmonyMethod(typeof(BuffBugFixPatch), "Post_MaxIfEnable", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				HarmonyMethod val = new HarmonyMethod(typeof(BuffBugFixPatch), "Post_PassionStackChanged", (Type[])null);
				_harmony.Patch((MethodBase)methodInfo8, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo9, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo10, (HarmonyMethod)null, val, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				Plugin.WarnBoth("[BuffFix] installed: Noir/Stella additive time, dark staff Passion snapshot, Forest/Android coexistence, pickaxe Passion element gate, 被ダメージUP additive coexistence.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] install failed: " + ex);
		}
	}

	private static MethodInfo FindEquipmentAbilityMap()
	{
		Type[] nestedTypes = typeof(PlayerData).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
		for (int i = 0; i < nestedTypes.Length; i++)
		{
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(nestedTypes[i]).FirstOrDefault((MethodInfo m) => m.Name.Contains("GetEquipmentAbilitiesFromPartyCharacterData_b__15_1", StringComparison.Ordinal) && m.ReturnType == typeof(Project.Ingame.Abilities.AbilityData) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(IEquipmentEnchantmentData));
			if (methodInfo != null)
			{
				return methodInfo;
			}
		}
		return null;
	}

	private static void Post_MapEquipmentAbility(IEquipmentEnchantmentData data, Project.Ingame.Abilities.AbilityData __result)
	{
		if (data == null || __result == null)
		{
			return;
		}
		try
		{
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)__result);
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			IntPtr intPtr2 = NativePointer((Il2CppObjectBase)(object)__result.AbilityEffectModel);
			long enchantmentNo = data.EnchantmentNo;
			long mAbilityEffectId = data.MAbilityEffectId;
			int abilityEffectLevel = data.AbilityEffectLevel;
			TaggedSource taggedSource = enchantmentNo switch
			{
				1018L => TaggedSource.DarkStaff, 
				1028L => TaggedSource.ForestMantle, 
				1311L => TaggedSource.PassionPickaxe, 
				_ => TaggedSource.None, 
			};
			lock (Sync)
			{
				if (taggedSource == TaggedSource.None)
				{
					AbilityDataTags.Remove(intPtr);
					if (intPtr2 != IntPtr.Zero)
					{
						AbilityModelTags.Remove(intPtr2);
					}
				}
				else
				{
					AbilityDataTags[intPtr] = new AbilityTag
					{
						Source = taggedSource,
						EnchantmentNo = enchantmentNo,
						EffectId = mAbilityEffectId,
						Level = abilityEffectLevel
					};
					if (intPtr2 != IntPtr.Zero)
					{
						AbilityModelTags[intPtr2] = AbilityDataTags[intPtr];
					}
				}
			}
			if (taggedSource != TaggedSource.None)
			{
				Plugin.LogBoth($"[BuffFix] EQUIPMENT_MAP source={taggedSource} enchant={enchantmentNo} effect={mAbilityEffectId} level={abilityEffectLevel}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] equipment mapping failed open: " + ex.Message);
		}
	}

	private static void Post_AddAbilityData(Project.Ingame.Abilities.AbilityData abilityData, AbilityBase __result)
	{
		if (abilityData == null || __result == null)
		{
			return;
		}
		try
		{
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)abilityData);
			IntPtr intPtr2 = NativePointer((Il2CppObjectBase)(object)__result);
			if (!(intPtr == IntPtr.Zero) && !(intPtr2 == IntPtr.Zero))
			{
				AbilityTag value = null;
				lock (Sync)
				{
					AbilityDataTags.TryGetValue(intPtr, out value);
					AbilityDataTags.Remove(intPtr);
				}
				MapAbility(__result, intPtr2, value, "Project.Ingame.Abilities.AbilityData");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] ability mapping failed open: " + ex.Message);
		}
	}

	private static void Post_AddAbilityModel(AbilityEffectModel abilityEffectModel, AbilityBase __result)
	{
		if (abilityEffectModel == null || __result == null)
		{
			return;
		}
		try
		{
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)abilityEffectModel);
			IntPtr intPtr2 = NativePointer((Il2CppObjectBase)(object)__result);
			if (!(intPtr == IntPtr.Zero) && !(intPtr2 == IntPtr.Zero))
			{
				AbilityTag value = null;
				lock (Sync)
				{
					AbilityModelTags.TryGetValue(intPtr, out value);
					AbilityModelTags.Remove(intPtr);
				}
				MapAbility(__result, intPtr2, value, "AbilityEffectModel");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] ability-model mapping failed open: " + ex.Message);
		}
	}

	private static void MapAbility(AbilityBase ability, IntPtr abilityPointer, AbilityTag tag, string route)
	{
		long abilityEffectId = ability.AbilityEffectId;
		if (tag == null && abilityEffectId == 10093)
		{
			tag = new AbilityTag
			{
				Source = TaggedSource.Android,
				EnchantmentNo = 0L,
				EffectId = abilityEffectId,
				Level = ability.Level
			};
		}
		lock (Sync)
		{
			if (tag == null)
			{
				AbilityTags.Remove(abilityPointer);
				return;
			}
			if (abilityEffectId != tag.EffectId)
			{
				AbilityTags.Remove(abilityPointer);
				Plugin.ErrorBoth($"[BuffFix] ability identity mismatch; ignored route={route} source={tag.Source} mappedEffect={tag.EffectId} actualEffect={abilityEffectId}");
				return;
			}
			AbilityTags[abilityPointer] = tag;
		}
		Plugin.WarnBoth($"[BuffFix] ABILITY_MAP route={route} source={tag.Source} enchant={tag.EnchantmentNo} effect={tag.EffectId} level={tag.Level}");
	}

	private static bool Pre_ExecuteBuff(AbilityBuffApply __instance, IComponentRegister<IUnitRegister> target, ref ActiveExecution __state)
	{
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Invalid comparison between Unknown and I4
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Invalid comparison between Unknown and I4
		//IL_0150: Unknown result type (might be due to invalid IL or missing references)
		//IL_0114: Unknown result type (might be due to invalid IL or missing references)
		//IL_0117: Invalid comparison between Unknown and I4
		__state = _activeExecution;
		_activeExecution = null;
		if (__instance == null)
		{
			return true;
		}
		try
		{
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)__instance);
			if (intPtr == IntPtr.Zero)
			{
				return true;
			}
			AbilityTag value;
			lock (Sync)
			{
				AbilityTags.TryGetValue(intPtr, out value);
			}
			if (value != null)
			{
				if (value.Source == TaggedSource.PassionPickaxe && value.EnchantmentNo == 1311 && value.EffectId == 13024)
				{
					CharacterStatus val = FindCharacterStatus(target);
					if (val == null)
					{
						Plugin.ErrorBoth($"[BuffFix] PICKAXE_PASSION_BLOCK enchant={value.EnchantmentNo} effect={value.EffectId} reason=character-status-unavailable");
						return false;
					}
					Project.ElementType elementType = val.ElementType;
					bool flag = (int)elementType == 2 || (int)elementType == 3 || (int)elementType == 4;
					Plugin.WarnBoth($"[BuffFix] PICKAXE_PASSION_GATE target={val.Name} element={elementType} enchant={value.EnchantmentNo} effect={value.EffectId} result={(flag ? "allow" : "block")}");
					if (!flag)
					{
						return false;
					}
				}
				_activeExecution = new ActiveExecution
				{
					Tag = value,
					TriggerService = __instance._battleTriggerSituation,
					Target = target
				};
			}
		}
		catch (Exception ex)
		{
			_activeExecution = null;
			Plugin.ErrorBoth("[BuffFix] ability context failed open: " + ex.Message);
		}
		return true;
	}

	private static Exception Final_ExecuteBuff(Exception __exception, ActiveExecution __state)
	{
		_activeExecution = __state;
		return __exception;
	}

	private static void Pre_AddBuff(BuffController __instance, BuffBase buff, ref IReadOnlyBattleTrigger disableTrigger, ref AddBuffState __state)
	{
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Invalid comparison between Unknown and I4
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Invalid comparison between Unknown and I4
		//IL_01aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)__instance == (Object)null || buff == null)
		{
			return;
		}
		try
		{
			ActiveExecution activeExecution = _activeExecution;
			AbilityTag abilityTag = activeExecution?.Tag;
			if (CharacterFixes.Enabled && (int)buff.BuffType == 170)
			{
				AddRemainingDuration(__instance, buff, disableTrigger);
			}
			if (CharacterFixes.Enabled && (int)buff.BuffType == 51)
			{
				if (__state == null)
				{
					__state = new AddBuffState();
				}
				__state.TakenDamageUpCandidate = true;
				__state.Pointer = NativePointer((Il2CppObjectBase)(object)buff);
				__state.UniqueId = SafeUniqueId(buff);
				__state.TakenDamageBeforeCount = CountEnabledBuffs(__instance, (BuffType)51);
				__state.TakenDamageBeforeSum = SumEnabledBuffValues(__instance, (BuffType)51);
				__state.TakenDamageIncomingValue = SafeBuffValue(buff);
			}
			if (abilityTag != null && abilityTag.Source == TaggedSource.DarkStaff && abilityTag.EffectId == 13021)
			{
				if (TryPrepareDarkStaffCondition(__instance, buff, out var state, out var failure))
				{
					__state = state;
					ReplaceWithBattleFinishTrigger(activeExecution, buff, ref disableTrigger, abilityTag);
				}
				else
				{
					Plugin.ErrorBoth($"[BuffFix] DARK_SNAPSHOT skipped effect={abilityTag.EffectId} runtimeType={((object)buff).GetType().Name} reason={failure}; keeping original trigger.");
				}
			}
			else if (abilityTag != null && abilityTag.Source == TaggedSource.DarkStaff && abilityTag.EffectId == 11018)
			{
				ReplaceWithBattleFinishTrigger(activeExecution, buff, ref disableTrigger, abilityTag);
			}
			if (abilityTag != null && abilityTag.Source == TaggedSource.ForestMantle && abilityTag.EffectId == 11028 && IsAttackUp(buff.BuffType))
			{
				if (__state == null)
				{
					__state = new AddBuffState();
				}
				__state.ForestCandidate = true;
				__state.Pointer = NativePointer((Il2CppObjectBase)(object)buff);
				__state.UniqueId = SafeUniqueId(buff);
				Plugin.LogBoth($"[BuffFix] FOREST_ADD type={buff.BuffType} value={SafeBuffValue(buff)} cumulative={SafeCumulative(buff)} limit={SafeLimit(buff)}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] AddBuff prefix failed open: " + ex.Message);
		}
	}

	private static void Post_AddBuff(BuffController __instance, BuffBase buff, AddBuffState __state)
	{
		//IL_02c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_022a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0363: Unknown result type (might be due to invalid IL or missing references)
		if (__state == null || (Object)(object)__instance == (Object)null || buff == null)
		{
			return;
		}
		try
		{
			bool flag = ContainsBuff(__instance, __state.Pointer, __state.UniqueId);
			if (__state.TakenDamageUpCandidate)
			{
				int num = CountEnabledBuffs(__instance, (BuffType)51);
				int num2 = SumEnabledBuffValues(__instance, (BuffType)51);
				int num3 = SafeSumIfEnable(__instance, (BuffType)51, (BuffSourceType)63);
				int num4 = __state.TakenDamageBeforeCount + 1;
				int num5 = __state.TakenDamageBeforeSum + __state.TakenDamageIncomingValue;
				bool flag2 = flag && num == num4 && num2 == num5 && num3 == num2;
				string msg = $"[BuffFix] TAKEN_DAMAGE_VERIFY present={flag} count={__state.TakenDamageBeforeCount}->{num} incoming={FormatPermille(__state.TakenDamageIncomingValue)} manual={FormatPermille(num2)} engine={FormatPermille(num3)} expected={FormatPermille(num5)} verified={flag2}";
				if (flag2)
				{
					Plugin.WarnBoth(msg);
				}
				else
				{
					Plugin.ErrorBoth(msg);
				}
			}
			if (__state.DarkStaffConditionCandidate)
			{
				if (flag)
				{
					lock (Sync)
					{
						DarkStaffConditionBuffs[__state.ControllerPointer] = new DarkStaffBuffState
						{
							Controller = __instance,
							ControllerPointer = __state.ControllerPointer,
							ReceiverPointer = __state.ReceiverPointer,
							BuffPointer = __state.Pointer,
							UniqueId = __state.UniqueId,
							PerStackValue = __state.PerStackValue
						};
					}
					Plugin.WarnBoth($"[BuffFix] DARK_TRACKED type={buff.BuffType} id={__state.UniqueId} passion={__state.Stack}/{20} value={__state.TotalValue}");
				}
				else
				{
					Plugin.ErrorBoth($"[BuffFix] DARK_NOT_ADDED type={buff.BuffType} id={__state.UniqueId}; snapshot not tracked.");
				}
			}
			if (!__state.ForestCandidate)
			{
				return;
			}
			if (flag)
			{
				lock (Sync)
				{
					ForestBuffs[__state.Pointer] = __state.UniqueId;
				}
				Plugin.WarnBoth($"[BuffFix] FOREST_TRACKED type={buff.BuffType} id={__state.UniqueId}; Android may coexist.");
			}
			else
			{
				Plugin.ErrorBoth($"[BuffFix] FOREST_NOT_ADDED type={buff.BuffType} id={__state.UniqueId}; coexistence needs live inspection.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] Forest tracking failed open: " + ex.Message);
		}
	}

	private static bool TryPrepareDarkStaffCondition(BuffController controller, BuffBase buff, out AddBuffState state, out string failure)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Invalid comparison between Unknown and I4
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		state = null;
		failure = null;
		if ((int)buff.BuffType != 1001)
		{
			failure = $"unexpected-buff-type:{buff.BuffType}";
			return false;
		}
		int num = SafeBuffValue(buff);
		if (num <= 0)
		{
			failure = $"invalid-per-stack:{num}";
			return false;
		}
		if (!TryGetPassionStack(controller, out var stack))
		{
			failure = "passion-stack-unavailable";
			return false;
		}
		int num2 = Math.Clamp(stack, 0, 20);
		BuffAbnormalProbability val = ((Il2CppObjectBase)buff).TryCast<BuffAbnormalProbability>();
		if (((val != null) ? val._probability : null) == null)
		{
			failure = "not-BuffAbnormalProbability";
			return false;
		}
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)controller);
		IntPtr intPtr2 = NativePointer((Il2CppObjectBase)(object)buff.Receiver);
		if (intPtr == IntPtr.Zero || intPtr2 == IntPtr.Zero)
		{
			failure = $"invalid-pointer:controller={intPtr},receiver={intPtr2}";
			return false;
		}
		RemoveTrackedDarkStaffCondition(intPtr);
		int num3 = checked(num * num2);
		val._probability.Value = num3;
		UpdateDarkStaffDescription(val, num3);
		state = new AddBuffState
		{
			DarkStaffConditionCandidate = true,
			Pointer = NativePointer((Il2CppObjectBase)(object)buff),
			UniqueId = SafeUniqueId(buff),
			ControllerPointer = intPtr,
			ReceiverPointer = intPtr2,
			PerStackValue = num,
			Stack = num2,
			TotalValue = num3
		};
		Plugin.WarnBoth($"[BuffFix] DARK_SNAPSHOT passion={stack}->{num2}/{20} perStack={num} total={num3} replacedPrevious=True");
		return true;
	}

	private static void Post_PassionStackChanged(StackBuffBase __instance)
	{
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Invalid comparison between Unknown and I4
		if (__instance == null || (int)((BuffBase)__instance).BuffType != 10000001)
		{
			return;
		}
		try
		{
			IntPtr receiverPointer = NativePointer((Il2CppObjectBase)(object)((BuffBase)__instance).Receiver);
			int value = __instance.Stack?.Value ?? 0;
			int num = Math.Clamp(value, 0, 20);
			DarkStaffBuffState[] array;
			lock (Sync)
			{
				array = DarkStaffConditionBuffs.Values.Where((DarkStaffBuffState s) => s.ReceiverPointer == receiverPointer).ToArray();
			}
			DarkStaffBuffState[] array2 = array;
			foreach (DarkStaffBuffState darkStaffBuffState in array2)
			{
				BuffBase val = FindBuff(darkStaffBuffState.Controller, darkStaffBuffState.BuffPointer, darkStaffBuffState.UniqueId);
				if (val == null)
				{
					lock (Sync)
					{
						DarkStaffConditionBuffs.Remove(darkStaffBuffState.ControllerPointer);
					}
					continue;
				}
				if (num == 0)
				{
					val.DisableBuff();
					lock (Sync)
					{
						DarkStaffConditionBuffs.Remove(darkStaffBuffState.ControllerPointer);
					}
					Plugin.WarnBoth("[BuffFix] DARK_SYNC passion=0 value=0 removed=True");
					continue;
				}
				BuffAbnormalProbability val2 = ((Il2CppObjectBase)val).TryCast<BuffAbnormalProbability>();
				if (((val2 != null) ? val2._probability : null) == null)
				{
					Plugin.ErrorBoth("[BuffFix] DARK_SYNC skipped runtimeType=" + ((object)val).GetType().Name + " reason=not-BuffAbnormalProbability");
					continue;
				}
				int num3 = SafeBuffValue(val);
				int num4 = checked(darkStaffBuffState.PerStackValue * num);
				val2._probability.Value = num4;
				UpdateDarkStaffDescription(val2, num4);
				if (num3 != num4)
				{
					Plugin.WarnBoth($"[BuffFix] DARK_SYNC passion={value}->{num}/{20} value={num3}->{num4}");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] Passion stack sync failed open: " + ex.Message);
		}
	}

	private static bool Pre_CheckCoexistence(BuffController __instance, BuffBase buff, ref bool __result)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Invalid comparison between Unknown and I4
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0183: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)__instance == (Object)null || buff == null)
		{
			return true;
		}
		try
		{
			if (CharacterFixes.Enabled && (int)buff.BuffType == 51)
			{
				__result = true;
				Plugin.WarnBoth($"[BuffFix] COEXIST allow=被ダメージUP value={FormatPermille(SafeBuffValue(buff))} existingCount={CountEnabledBuffs(__instance, (BuffType)51)} existingSum={FormatPermille(SumEnabledBuffValues(__instance, (BuffType)51))}");
				return false;
			}
			AbilityTag abilityTag = _activeExecution?.Tag;
			if (abilityTag != null && abilityTag.Source == TaggedSource.ForestMantle && abilityTag.EffectId == 11028 && IsAttackUp(buff.BuffType))
			{
				__result = true;
				Plugin.WarnBoth($"[BuffFix] COEXIST allow=ForestIncoming type={buff.BuffType} value={SafeBuffValue(buff)} limit={SafeLimit(buff)}");
				return false;
			}
			if (abilityTag != null && abilityTag.Source == TaggedSource.Android && abilityTag.EffectId == 10093 && IsAttackUp(buff.BuffType) && HasTrackedForest(__instance))
			{
				__result = true;
				Plugin.WarnBoth($"[BuffFix] COEXIST allow=AndroidIncoming type={buff.BuffType} value={SafeBuffValue(buff)} limit={SafeLimit(buff)}");
				return false;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] coexistence guard failed open: " + ex.Message);
		}
		return true;
	}

	private static void Post_MaxIfEnable(BuffController __instance, BuffType queryBuffType, BuffSourceType sourceFilter, ref int __result)
	{
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Invalid comparison between Unknown and I4
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)__instance == (Object)null || !CharacterFixes.Enabled || (int)queryBuffType != 51)
		{
			return;
		}
		try
		{
			int num = __result;
			int num2 = (__result = __instance.SumIfEnable(queryBuffType, sourceFilter));
			if (num != num2 && ShouldLogTakenDamageAggregate(__instance, sourceFilter, num, num2))
			{
				Plugin.WarnBoth($"[BuffFix] TAKEN_DAMAGE_AGGREGATE route=Max->Sum source={sourceFilter} max={FormatPermille(num)} sum={FormatPermille(num2)}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BuffFix] 被ダメージUP Max->Sum failed open: " + ex.Message);
		}
	}

	private static void AddRemainingDuration(BuffController controller, BuffBase incomingBuff, IReadOnlyBattleTrigger incomingTrigger)
	{
		//IL_0114: Unknown result type (might be due to invalid IL or missing references)
		BattleTriggerTimer val = AsTimer((Il2CppObjectBase)(object)incomingTrigger);
		if (val == null)
		{
			Plugin.ErrorBoth("[BuffFix] ADD_TIME skipped: incoming type 170 trigger is not BattleTriggerTimer.");
			return;
		}
		BuffBase val2 = FindLongestBuff(controller, (BuffType)170);
		if (val2 == null)
		{
			return;
		}
		BattleTriggerTimer val3 = AsTimer((Il2CppObjectBase)(object)val2.DisableTrigger);
		if (val3 == null)
		{
			Plugin.ErrorBoth("[BuffFix] ADD_TIME skipped: existing type 170 trigger is not BattleTriggerTimer.");
			return;
		}
		float num = SafeRemaining(val3);
		float num2 = SafeDuration(val);
		if (num <= 0f || num2 <= 0f)
		{
			Plugin.ErrorBoth($"[BuffFix] ADD_TIME skipped: invalid timer old={num:0.###} incoming={num2:0.###}.");
			return;
		}
		float value = (val._duration = num + num2);
		val._elapsedTime = 0f;
		if (val._remainingTimer != null)
		{
			val._remainingTimer.Value = value;
		}
		if (val._progress != null)
		{
			val._progress.Value = 0f;
		}
		Plugin.WarnBoth($"[BuffFix] ADD_TIME type={incomingBuff.BuffType} old={num:0.###}s incoming={num2:0.###}s total={value:0.###}s");
	}

	private static BuffBase FindLongestBuff(BuffController controller, BuffType type)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		BuffBase longest = null;
		float longestRemaining = -1f;
		FindLongestInGroups(controller.NormalBuffGroups, type, ref longest, ref longestRemaining);
		FindLongestInGroups(controller.CumulativeBuffGroups, type, ref longest, ref longestRemaining);
		return longest;
	}

	private static void FindLongestInGroups(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, BuffType type, ref BuffBase longest, ref float longestRemaining)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		if (groups == null)
		{
			return;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (val == null || val.BuffType != type || val.Buffs == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				BuffBase val2 = val.Buffs[j];
				if (val2 != null)
				{
					float num = SafeRemaining(AsTimer((Il2CppObjectBase)(object)val2.DisableTrigger));
					if (!(num <= longestRemaining))
					{
						longest = val2;
						longestRemaining = num;
					}
				}
			}
		}
	}

	private static void ReplaceWithBattleFinishTrigger(ActiveExecution execution, BuffBase buff, ref IReadOnlyBattleTrigger disableTrigger, AbilityTag active)
	{
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		BattleTriggerBase val = AsTriggerBase((Il2CppObjectBase)(object)disableTrigger);
		BattleTriggerBase val2 = CreateBattleFinishTrigger(execution, buff);
		IReadOnlyBattleTrigger val3 = ((val2 != null) ? ((Il2CppObjectBase)val2).TryCast<IReadOnlyBattleTrigger>() : null);
		if (val3 == null)
		{
			throw new InvalidOperationException("could not create a BattleFinish disable trigger");
		}
		disableTrigger = val3;
		if (val != null && NativePointer((Il2CppObjectBase)(object)val) != NativePointer((Il2CppObjectBase)(object)val2))
		{
			val.ReturnPool();
		}
		Plugin.WarnBoth($"[BuffFix] PERMANENT source=DarkStaff enchant={active.EnchantmentNo} effect={active.EffectId} type={buff.BuffType} trigger=BattleFinish replaced={((object)val)?.GetType().Name ?? "null"}");
	}

	private static bool TryGetPassionStack(BuffController controller, out int stack)
	{
		stack = 0;
		CrestBuffBase val = default(CrestBuffBase);
		if ((Object)(object)controller == (Object)null || !controller.TryGetCrestBuff((ManaType)2, out val) || val == null)
		{
			return false;
		}
		stack = ((StackBuffBase)val).Stack?.Value ?? 0;
		return true;
	}

	private static void UpdateDarkStaffDescription(BuffAbnormalProbability buff, int totalPermille)
	{
		string text = ((buff != null) ? buff._description : null);
		if (!string.IsNullOrEmpty(text))
		{
			string text2 = ((decimal)totalPermille / 10m).ToString("0.#", CultureInfo.InvariantCulture);
			string text3 = DescriptionPercentPattern.Replace(text, text2, 1);
			if (!string.Equals(text, text3, StringComparison.Ordinal))
			{
				buff._description = text3;
				Plugin.WarnBoth($"[BuffFix] DARK_DESCRIPTION total={totalPermille} percent={text2} text={text3}");
			}
		}
	}

	private static void RemoveTrackedDarkStaffCondition(IntPtr controllerPointer)
	{
		DarkStaffBuffState value;
		lock (Sync)
		{
			if (!DarkStaffConditionBuffs.TryGetValue(controllerPointer, out value))
			{
				return;
			}
			DarkStaffConditionBuffs.Remove(controllerPointer);
		}
		BuffBase val = FindBuff(value.Controller, value.BuffPointer, value.UniqueId);
		if (val != null)
		{
			val.DisableBuff();
			bool value2 = !ContainsBuff(value.Controller, value.BuffPointer, value.UniqueId);
			Plugin.WarnBoth($"[BuffFix] DARK_REPLACE oldId={value.UniqueId} disabled=True removed={value2}");
		}
	}

	private static BuffBase FindBuff(BuffController controller, IntPtr pointer, int uniqueId)
	{
		return FindBuff((controller != null) ? controller.NormalBuffGroups : null, pointer, uniqueId) ?? FindBuff((controller != null) ? controller.CumulativeBuffGroups : null, pointer, uniqueId);
	}

	private static BuffBase FindBuff(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, IntPtr pointer, int uniqueId)
	{
		if (groups == null)
		{
			return null;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (((val != null) ? val.Buffs : null) == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				BuffBase val2 = val.Buffs[j];
				if (val2 != null && NativePointer((Il2CppObjectBase)(object)val2) == pointer && SafeUniqueId(val2) == uniqueId)
				{
					return val2;
				}
			}
		}
		return null;
	}

	private static bool HasTrackedForest(BuffController controller)
	{
		System.Collections.Generic.Dictionary<IntPtr, int> liveBuffs = new System.Collections.Generic.Dictionary<IntPtr, int>();
		CollectBuffIdentities(controller.NormalBuffGroups, liveBuffs);
		CollectBuffIdentities(controller.CumulativeBuffGroups, liveBuffs);
		lock (Sync)
		{
			int value;
			IntPtr[] array = (from pair in ForestBuffs
				where !liveBuffs.TryGetValue(pair.Key, out value) || value != pair.Value
				select pair.Key).ToArray();
			foreach (IntPtr key in array)
			{
				ForestBuffs.Remove(key);
			}
			return ForestBuffs.Any((System.Collections.Generic.KeyValuePair<IntPtr, int> pair) => liveBuffs.TryGetValue(pair.Key, out value) && value == pair.Value);
		}
	}

	private static bool ContainsBuff(BuffController controller, IntPtr pointer, int uniqueId)
	{
		if (!ContainsBuff(controller.NormalBuffGroups, pointer, uniqueId))
		{
			return ContainsBuff(controller.CumulativeBuffGroups, pointer, uniqueId);
		}
		return true;
	}

	private static bool ContainsBuff(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, IntPtr pointer, int uniqueId)
	{
		if (groups == null)
		{
			return false;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (((val != null) ? val.Buffs : null) == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				BuffBase val2 = val.Buffs[j];
				if (val2 != null && !(NativePointer((Il2CppObjectBase)(object)val2) != pointer))
				{
					return SafeUniqueId(val2) == uniqueId;
				}
			}
		}
		return false;
	}

	private static void CollectBuffIdentities(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, System.Collections.Generic.Dictionary<IntPtr, int> identities)
	{
		if (groups == null)
		{
			return;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (((val != null) ? val.Buffs : null) == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				BuffBase val2 = val.Buffs[j];
				IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)val2);
				if (intPtr != IntPtr.Zero)
				{
					identities[intPtr] = SafeUniqueId(val2);
				}
			}
		}
	}

	private static bool IsDarkStaffEffect(long effectId)
	{
		if (effectId != 11018)
		{
			return effectId == 13021;
		}
		return true;
	}

	private static bool IsAttackUp(BuffType type)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0003: Invalid comparison between Unknown and I4
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		if ((int)type != 10)
		{
			return (int)type == 14;
		}
		return true;
	}

	private static int CountEnabledBuffs(BuffController controller, BuffType type)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		int count = 0;
		CountEnabledBuffsInGroups((controller != null) ? controller.NormalBuffGroups : null, type, ref count);
		CountEnabledBuffsInGroups((controller != null) ? controller.CumulativeBuffGroups : null, type, ref count);
		return count;
	}

	private static void CountEnabledBuffsInGroups(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, BuffType type, ref int count)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		if (groups == null)
		{
			return;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (val == null || val.BuffType != type || val.Buffs == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				if (SafeIsEnable(val.Buffs[j]))
				{
					count++;
				}
			}
		}
	}

	private static int SumEnabledBuffValues(BuffController controller, BuffType type)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		long total = 0L;
		SumEnabledBuffValuesInGroups((controller != null) ? controller.NormalBuffGroups : null, type, ref total);
		SumEnabledBuffValuesInGroups((controller != null) ? controller.CumulativeBuffGroups : null, type, ref total);
		return (int)Math.Clamp(total, -2147483648L, 2147483647L);
	}

	private static void SumEnabledBuffValuesInGroups(Il2CppSystem.Collections.Generic.List<BuffGroup> groups, BuffType type, ref long total)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		if (groups == null)
		{
			return;
		}
		for (int i = 0; i < groups.Count; i++)
		{
			BuffGroup val = groups[i];
			if (val == null || val.BuffType != type || val.Buffs == null)
			{
				continue;
			}
			for (int j = 0; j < val.Buffs.Count; j++)
			{
				BuffBase buff = val.Buffs[j];
				if (SafeIsEnable(buff))
				{
					int num = SafeBuffValue(buff);
					if (num != int.MinValue)
					{
						total += num;
					}
				}
			}
		}
	}

	private static int SafeSumIfEnable(BuffController controller, BuffType type, BuffSourceType sourceFilter)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return (controller != null) ? controller.SumIfEnable(type, sourceFilter) : int.MinValue;
		}
		catch
		{
			return int.MinValue;
		}
	}

	private static bool ShouldLogTakenDamageAggregate(BuffController controller, BuffSourceType sourceFilter, int max, int sum)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)controller);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		(IntPtr, BuffSourceType) key = (intPtr, sourceFilter);
		(int, int) tuple = (max, sum);
		lock (Sync)
		{
			if (TakenDamageAggregateStates.TryGetValue(key, out (int, int) value))
			{
				(int, int) tuple2 = value;
				(int, int) tuple3 = tuple;
				if (tuple2.Item1 == tuple3.Item1 && tuple2.Item2 == tuple3.Item2)
				{
					return false;
				}
			}
			if (TakenDamageAggregateStates.Count >= 256)
			{
				TakenDamageAggregateStates.Clear();
			}
			TakenDamageAggregateStates[key] = tuple;
			return true;
		}
	}

	private static bool SafeIsEnable(BuffBase buff)
	{
		try
		{
			return buff != null && buff.IsEnable;
		}
		catch
		{
			return false;
		}
	}

	private static string FormatPermille(int value)
	{
		if (value == int.MinValue)
		{
			return "unavailable";
		}
		decimal num = (decimal)value / 10m;
		return $"{value}permille({num.ToString("0.#", CultureInfo.InvariantCulture)}%)";
	}

	private static BattleTriggerBase CreateBattleFinishTrigger(ActiveExecution execution, BuffBase buff)
	{
		BattleTriggerSituationService val = execution?.TriggerService;
		if (val == null)
		{
			return null;
		}
		IComponentRegister<IUnitRegister> val2 = ((buff != null) ? buff.Receiver : null) ?? execution.Target ?? ((buff != null) ? buff.Executor : null);
		if (val2 == null)
		{
			return null;
		}
		return val.GetBattleTrigger((BattleSituation)3, 0, val2);
	}

	private static BattleTriggerBase AsTriggerBase(Il2CppObjectBase trigger)
	{
		try
		{
			return (trigger != null) ? trigger.TryCast<BattleTriggerBase>() : null;
		}
		catch
		{
			return null;
		}
	}

	private static BattleTriggerTimer AsTimer(Il2CppObjectBase trigger)
	{
		try
		{
			return (trigger != null) ? trigger.TryCast<BattleTriggerTimer>() : null;
		}
		catch
		{
			return null;
		}
	}

	private static float SafeRemaining(BattleTriggerTimer timer)
	{
		try
		{
			return ((timer == null) ? ((float?)null) : timer._remainingTimer?.Value) ?? (-1f);
		}
		catch
		{
			return -1f;
		}
	}

	private static float SafeDuration(BattleTriggerTimer timer)
	{
		try
		{
			if (timer == null)
			{
				return -1f;
			}
			float duration = timer._duration;
			return (duration > 0f) ? duration : SafeRemaining(timer);
		}
		catch
		{
			return -1f;
		}
	}

	private static int SafeUniqueId(BuffBase buff)
	{
		try
		{
			return (buff != null) ? buff.UniqueId : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static int SafeLimit(BuffBase buff)
	{
		try
		{
			return (buff != null) ? buff.Limit : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static bool SafeCumulative(BuffBase buff)
	{
		try
		{
			return buff != null && buff.IsCumulative;
		}
		catch
		{
			return false;
		}
	}

	private static int SafeBuffValue(BuffBase buff)
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return (buff != null) ? buff.GetBuffValue(buff.BuffType) : int.MinValue;
		}
		catch
		{
			return int.MinValue;
		}
	}

	private static CharacterStatus FindCharacterStatus(IComponentRegister<IUnitRegister> register)
	{
		if (register?.Components == null)
		{
			return null;
		}
		for (int i = 0; i < register.Components.Count; i++)
		{
			IRegisterBase val = register.Components[i];
			if (val != null)
			{
				CharacterStatus val2 = ((Il2CppObjectBase)val).TryCast<CharacterStatus>();
				if (val2 != null)
				{
					return val2;
				}
			}
		}
		return null;
	}

	private static IntPtr NativePointer(Il2CppObjectBase value)
	{
		if (value == null || value.WasCollected)
		{
			return IntPtr.Zero;
		}
		return value.Pointer;
	}
}
