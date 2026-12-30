using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AbyssSniff.Reroll;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project;
using Project.BattleSituations;
using Project.Ingame;
using Project.Ingame.Abilities;
using Project.Ingame.BattleTrigger;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class LaveriaTeamKillFixPatch
{
	private sealed class SituationSwap
	{
		public Il2CppSystem.Collections.Generic.List<BattleSituationBase> Situations;

		public int Index;

		public BattleSituationDestroyEnemy Vanilla;

		public BattleSituationDeadEnemy Fixed;
	}

	private const string HarmonyId = "com.abysssniff.laveriateamkillfix";

	private const long LaveriaCharacterMasterId = 1300015L;

	private const long BlazeEdgeKillEffectId = 20013L;

	private const long PicoCrestEffectId = 20003L;

	private const long PicoChargeEffectId = 20258L;

	private static Harmony _harmony;

	private static bool _replacementObserved;

	private static bool _activationCensusLogged;

	private static readonly System.Collections.Generic.List<SituationSwap> _activeSwaps = new System.Collections.Generic.List<SituationSwap>();

	public static void OnCharacterFixesChanged(bool enabled)
	{
		if (enabled)
		{
			return;
		}
		int num = 0;
		for (int num2 = _activeSwaps.Count - 1; num2 >= 0; num2--)
		{
			SituationSwap situationSwap = _activeSwaps[num2];
			try
			{
				if (situationSwap.Situations != null && situationSwap.Index >= 0 && situationSwap.Index < situationSwap.Situations.Count)
				{
					BattleSituationBase val = situationSwap.Situations[situationSwap.Index];
					if (val != null && situationSwap.Fixed != null && ((Il2CppObjectBase)val).Pointer == ((Il2CppObjectBase)situationSwap.Fixed).Pointer)
					{
						situationSwap.Situations[situationSwap.Index] = (BattleSituationBase)(object)situationSwap.Vanilla;
						num++;
					}
				}
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[LaveriaFix] restore failed open: " + ex.Message);
			}
		}
		_activeSwaps.Clear();
		_replacementObserved = false;
		_activationCensusLogged = false;
		Plugin.LogBoth($"[LaveriaFix] disabled; restored {num} situation swap(s).");
	}

	public static void Initialize()
	{
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Expected O, but got Unknown
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Unknown result type (might be due to invalid IL or missing references)
		//IL_0181: Expected O, but got Unknown
		//IL_0181: Expected O, but got Unknown
		//IL_0198: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Expected O, but got Unknown
		//IL_01be: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Expected O, but got Unknown
		try
		{
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(AbilityController)).FirstOrDefault((MethodInfo m) => m.Name == "AddAbility" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(AbilityEffectModel));
			MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(AbilityController)).FirstOrDefault((MethodInfo m) => m.Name == "CreateAbilityAsync" && m.GetParameters().Length == 5 && m.GetParameters()[0].ParameterType == typeof(IAbilityEffectData));
			MethodInfo methodInfo3 = AccessTools.GetDeclaredMethods(typeof(AbilityController)).FirstOrDefault((MethodInfo m) => m.Name == "ActivateAllAbilities" && m.GetParameters().Length == 0);
			if (methodInfo == null || methodInfo2 == null || methodInfo3 == null)
			{
				Plugin.ErrorBoth($"[LaveriaFix] install failed: addModel={methodInfo != null} createAbility={methodInfo2 != null} activateAll={methodInfo3 != null}");
			}
			else
			{
				_harmony = new Harmony("com.abysssniff.laveriateamkillfix");
				_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(LaveriaTeamKillFixPatch), "Pre_AddAbilityModel", (Type[])null), new HarmonyMethod(typeof(LaveriaTeamKillFixPatch), "Post_AddAbilityModel", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(LaveriaTeamKillFixPatch), "Pre_CreateAbility", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo3, (HarmonyMethod)null, new HarmonyMethod(typeof(LaveriaTeamKillFixPatch), "Post_ActivateAllAbilities", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				Plugin.WarnBoth($"[LaveriaFix] installed Pico-situation swap at model/create seams: character={1300015} effect={20013} DestroyEnemy->DeadEnemy; native Passion and 50% retained.");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaFix] install failed: " + ex);
		}
	}

	private static void Pre_AddAbilityModel(AbilityController __instance, AbilityEffectModel abilityEffectModel, IComponentRegister<IUnitRegister> owner)
	{
		if (!CharacterFixes.Enabled || (Object)(object)__instance == (Object)null || abilityEffectModel == null || abilityEffectModel.AbilityEffectId != 20013)
		{
			return;
		}
		try
		{
			IComponentRegister<IUnitRegister> register = owner ?? __instance._register;
			CharacterStatus obj = FindComponent<CharacterStatus>(register);
			if (obj != null)
			{
				CharacterModel model = obj.Model;
				if (((model != null) ? new long?(model.CharacterMasterId) : ((long?)null)) == 1300015)
				{
					IngameAbilityAssetDataStore abilityDataStore = __instance._abilityDataStore;
					IAbilityEffectData abilityEffectData = ((abilityDataStore != null) ? abilityDataStore.GetAbilityEffectData(abilityEffectModel.AbilityEffectId) : null);
					TryReplaceSituation(__instance, abilityEffectData, abilityEffectModel.Level, register, "AbilityEffectModel");
					return;
				}
			}
			Plugin.ErrorBoth($"[LaveriaFix] effect {20013} model had non-Laveria owner; " + "keeping vanilla condition.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaFix] model-seam swap failed open: " + ex);
		}
	}

	private static void Pre_CreateAbility(AbilityController __instance, IAbilityEffectData abilityEffectData, int level, IComponentRegister<IUnitRegister> register)
	{
		if (CharacterFixes.Enabled)
		{
			TryReplaceSituation(__instance, abilityEffectData, level, register, "CreateAbilityAsync");
		}
	}

	private static void Post_AddAbilityModel(AbilityEffectModel abilityEffectModel, IComponentRegister<IUnitRegister> owner, AbilityBase __result)
	{
		//IL_011b: Unknown result type (might be due to invalid IL or missing references)
		if (!CharacterFixes.Enabled || abilityEffectModel == null || abilityEffectModel.AbilityEffectId != 20013 || __result == null)
		{
			return;
		}
		try
		{
			CharacterStatus obj = FindComponent<CharacterStatus>(owner);
			if (obj != null)
			{
				CharacterModel model = obj.Model;
				if (((model != null) ? new long?(model.CharacterMasterId) : ((long?)null)) == 1300015)
				{
					Plugin.WarnBoth($"[LaveriaFix] ADD_RESULT effect={__result.AbilityEffectId} runtimeType={Il2CppTypeName(__result)} situations={DescribeSituationList(__result._situations, __result.Level)} target={Il2CppTypeName(__result._target)} source={__result.SourceInfo}");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaFix] add-result census failed: " + ex.Message);
		}
	}

	private static void TryReplaceSituation(AbilityController controller, IAbilityEffectData abilityEffectData, int level, IComponentRegister<IUnitRegister> register, string seam)
	{
		//IL_01ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0209: Unknown result type (might be due to invalid IL or missing references)
		//IL_0216: Unknown result type (might be due to invalid IL or missing references)
		//IL_0223: Unknown result type (might be due to invalid IL or missing references)
		//IL_0232: Expected O, but got Unknown
		if (!CharacterFixes.Enabled || (Object)(object)controller == (Object)null || abilityEffectData == null || abilityEffectData.ID != 20013)
		{
			return;
		}
		try
		{
			CharacterStatus val = FindComponent<CharacterStatus>(register ?? controller._register);
			if (val == null)
			{
				return;
			}
			CharacterModel model = val.Model;
			if (((model != null) ? new long?(model.CharacterMasterId) : ((long?)null)) != 1300015)
			{
				return;
			}
			if ((FindDeadEnemySituation(controller._abilityDataStore, 20003L) ?? FindDeadEnemySituation(controller._abilityDataStore, 20258L)) == null)
			{
				Plugin.ErrorBoth("[LaveriaFix] PICO_VERIFY_FAILED: effects 20003/20258 had no BattleSituationDeadEnemy; keeping vanilla Laveria condition. effect20003=" + DescribeSituations(controller._abilityDataStore, 20003L, level) + "; effect20258=" + DescribeSituations(controller._abilityDataStore, 20258L, level) + "; laveria20013=" + DescribeSituations(controller._abilityDataStore, 20013L, level));
				return;
			}
			Il2CppSystem.Collections.Generic.List<BattleSituationBase> situations = abilityEffectData.Situations;
			if (situations == null)
			{
				Plugin.ErrorBoth("[LaveriaFix] Laveria effect 20013 had no Situations; keeping vanilla.");
				return;
			}
			for (int i = 0; i < situations.Count; i++)
			{
				BattleSituationBase val2 = situations[i];
				if (((val2 != null) ? ((Il2CppObjectBase)val2).TryCast<BattleSituationDeadEnemy>() : null) != null)
				{
					_replacementObserved = true;
					Plugin.LogBoth($"[LaveriaFix] situation already DeadEnemy seam={seam} effect={abilityEffectData.ID} probability={val2.GetProbabilityPerMille(level, 0)}permille");
					return;
				}
				BattleSituationDestroyEnemy val3 = ((val2 != null) ? ((Il2CppObjectBase)val2).TryCast<BattleSituationDestroyEnemy>() : null);
				if (val3 != null)
				{
					BattleSituationDeadEnemy val4 = new BattleSituationDeadEnemy
					{
						_probabilityType = ((BattleSituationBase)val3)._probabilityType,
						_probabilityPerMille = ((BattleSituationBase)val3)._probabilityPerMille,
						_levelBasedProbability = ((BattleSituationBase)val3)._levelBasedProbability,
						_executeCountLimit = ((BattleSituationBase)val3)._executeCountLimit,
						_situationCost = ((BattleSituationBase)val3)._situationCost
					};
					int probabilityPerMille = ((BattleSituationBase)val3).GetProbabilityPerMille(level, 0);
					int probabilityPerMille2 = ((BattleSituationBase)val4).GetProbabilityPerMille(level, 0);
					situations[i] = (BattleSituationBase)(object)val4;
					_activeSwaps.Add(new SituationSwap
					{
						Situations = situations,
						Index = i,
						Vanilla = val3,
						Fixed = val4
					});
					_replacementObserved = true;
					Plugin.WarnBoth($"[LaveriaFix] PICO_SITUATION_VERIFIED sourceEffect={((FindDeadEnemySituation(controller._abilityDataStore, 20003L) != null) ? 20003 : 20258)}; REPLACED seam={seam} owner={val.Name} effect={abilityEffectData.ID} index={i} DestroyEnemy->DeadEnemy probability={probabilityPerMille}->{probabilityPerMille2}permille situations={situations.Count}");
					return;
				}
			}
			Plugin.ErrorBoth($"[LaveriaFix] effect {abilityEffectData.ID} had no BattleSituationDestroyEnemy; " + "keeping vanilla condition.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaFix] situation swap failed open: " + ex);
		}
	}

	private static void Post_ActivateAllAbilities(AbilityController __instance)
	{
		if (!CharacterFixes.Enabled || (Object)(object)__instance == (Object)null)
		{
			return;
		}
		try
		{
			CharacterStatus val = FindComponent<CharacterStatus>(__instance._register);
			if (val == null)
			{
				return;
			}
			CharacterModel model = val.Model;
			if (((model != null) ? new long?(model.CharacterMasterId) : ((long?)null)) != 1300015)
			{
				return;
			}
			if (!_activationCensusLogged)
			{
				_activationCensusLogged = true;
				string[] array = new string[__instance._activeAbilities?.Count ?? 0];
				for (int i = 0; i < array.Length; i++)
				{
					AbilityBase val2 = __instance._activeAbilities[i];
					string[] array2 = new string[((val2 == null) ? ((int?)null) : val2.ActivateTriggers?.Count).GetValueOrDefault()];
					for (int j = 0; j < array2.Length; j++)
					{
						array2[j] = Il2CppTypeName(val2.ActivateTriggers[j]);
					}
					array[i] = ((val2 == null) ? "null" : $"{val2.AbilityEffectId}:{Il2CppTypeName(val2)}:sit={DescribeSituationList(val2._situations, val2.Level)}:trg=[{string.Join(",", array2)}]");
				}
				Plugin.WarnBoth($"[LaveriaFix] ACTIVE_CENSUS owner={val.Name} count={array.Length} " + string.Join(" | ", array));
			}
			if (!_replacementObserved)
			{
				return;
			}
			AbilityBase val3 = null;
			for (int k = 0; k < (__instance._activeAbilities?.Count ?? 0); k++)
			{
				AbilityBase val4 = __instance._activeAbilities[k];
				if (val4 != null && val4.AbilityEffectId == 20013)
				{
					val3 = val4;
					break;
				}
			}
			bool flag = false;
			for (int l = 0; l < ((val3 == null) ? ((int?)null) : val3.ActivateTriggers?.Count).GetValueOrDefault(); l++)
			{
				bool num = flag;
				BattleTriggerBase obj = val3.ActivateTriggers[l];
				flag = num | (((obj != null) ? ((Il2CppObjectBase)obj).TryCast<BattleTriggerDeadEnemy>() : null) != null);
			}
			Plugin.WarnBoth($"[LaveriaFix] ACTIVATED owner={val.Name} effect={((val3 != null) ? val3.AbilityEffectId : (-1))} triggerCount={((val3 == null) ? ((int?)null) : val3.ActivateTriggers?.Count).GetValueOrDefault()} directDeadEnemyTrigger={flag}");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[LaveriaFix] activation verification failed open: " + ex.Message);
		}
	}

	private static BattleSituationDeadEnemy FindDeadEnemySituation(IngameAbilityAssetDataStore store, long effectId)
	{
		IAbilityEffectData obj = ((store != null) ? store.GetAbilityEffectData(effectId) : null);
		Il2CppSystem.Collections.Generic.List<BattleSituationBase> val = ((obj != null) ? obj.Situations : null);
		if (val == null)
		{
			return null;
		}
		for (int i = 0; i < val.Count; i++)
		{
			BattleSituationBase obj2 = val[i];
			BattleSituationDeadEnemy val2 = ((obj2 != null) ? ((Il2CppObjectBase)obj2).TryCast<BattleSituationDeadEnemy>() : null);
			if (val2 != null)
			{
				return val2;
			}
		}
		return null;
	}

	private static string DescribeSituations(IngameAbilityAssetDataStore store, long effectId, int level)
	{
		try
		{
			IAbilityEffectData obj = ((store != null) ? store.GetAbilityEffectData(effectId) : null);
			Il2CppSystem.Collections.Generic.List<BattleSituationBase> situations = ((obj != null) ? obj.Situations : null);
			if (obj == null)
			{
				return "<no-data>";
			}
			return DescribeSituationList(situations, level);
		}
		catch (Exception ex)
		{
			return "<error:" + ex.GetType().Name + ">";
		}
	}

	private static string DescribeEffectData(IngameAbilityAssetDataStore store, long effectId, int level)
	{
		try
		{
			IAbilityEffectData val = ((store != null) ? store.GetAbilityEffectData(effectId) : null);
			if (val == null)
			{
				return "<no-data>";
			}
			object abilityEffect = val.GetAbilityEffect(level, 0);
			return $"data={Il2CppTypeName(val)},effect={Il2CppTypeName(abilityEffect)},scope={Il2CppTypeName(val.Scope)},target={Il2CppTypeName(val.Target)},scopeSelf={val.IsScopeSelf()}";
		}
		catch (Exception ex)
		{
			return "<error:" + ex.GetType().Name + ">";
		}
	}

	private static string DescribeSituationList(Il2CppSystem.Collections.Generic.List<BattleSituationBase> situations, int level)
	{
		if (situations == null)
		{
			return "<null>";
		}
		if (situations.Count == 0)
		{
			return "<empty>";
		}
		string[] array = new string[situations.Count];
		for (int i = 0; i < situations.Count; i++)
		{
			BattleSituationBase val = situations[i];
			array[i] = $"{Il2CppTypeName(val)}@{((val != null) ? val.GetProbabilityPerMille(level, 0) : (-1))}";
		}
		return $"count={situations.Count}[{string.Join(",", array)}]";
	}

	private static string Il2CppTypeName(object value)
	{
		if (value == null)
		{
			return "null";
		}
		try
		{
			object obj = AccessTools.Method(value.GetType(), "GetIl2CppType", (Type[])null, (Type[])null)?.Invoke(value, null);
			string text = ((obj == null) ? null : AccessTools.Method(obj.GetType(), "get_Name", (Type[])null, (Type[])null))?.Invoke(obj, null)?.ToString();
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		return value.GetType().Name;
	}

	private static T FindComponent<T>(IComponentRegister<IUnitRegister> register) where T : Il2CppObjectBase
	{
		if (register?.Components == null)
		{
			return default(T);
		}
		for (int i = 0; i < register.Components.Count; i++)
		{
			IRegisterBase val = register.Components[i];
			if (val != null)
			{
				T val2 = ((Il2CppObjectBase)val).TryCast<T>();
				if (val2 != null)
				{
					return val2;
				}
			}
		}
		return default(T);
	}
}
