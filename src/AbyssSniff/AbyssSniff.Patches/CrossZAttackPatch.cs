using System;
using System.Linq;
using System.Reflection;
using AbyssSniff.Reroll;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project.Ingame;
using Project.Ingame.AI.BehaviorTree.Common;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class CrossZAttackPatch
{
	[ThreadStatic]
	private static bool _playerHitSelection;

	private static int _rangeTraces;

	private static int _hitTraces;

	private static int _selectionTraces;

	private static bool _errorLogged;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Expected O, but got Unknown
		Harmony val = new Harmony("com.abysssniff.crosszattack");
		try
		{
			Patch(val, typeof(CharacterActionRule), "NeedMoveAttackRangePosition", 8, "BeforeRange");
			Patch(val, typeof(CharacterActionRule), "NeedMoveAttackRangePositionWithZControl", 10, "BeforeZControl");
			Patch(val, typeof(CharacterActionRule), "IsInsideAttackArea", 5, "BeforeRange");
			Patch(val, typeof(CharacterActionRule), "IsInsideAttackArea", 6, "BeforeRange");
			Patch(val, typeof(CheckAttackRangeAction), "IsInsideAttackArea", 3, "BeforeTreeRange");
			Patch(val, typeof(SkillEffectHitTarget), "GetHittableCharaList", 2, "EnterHitSelection", "LeaveHitSelection", "AfterHitSelection");
			Patch(val, typeof(SkillExtensions), "IsSkillCollidedWithChara", 3, "BeforeCollision", null, "AfterCollision");
			Plugin.WarnBoth("[CrossZAttack] installed: player range + hit collision ignore Z; no position writes; F4 gated; snap removed.");
		}
		catch (Exception ex)
		{
			val.UnpatchSelf();
			Plugin.ErrorBoth("[CrossZAttack] install failed; original rules retained: " + ex);
		}
	}

	private static void Patch(Harmony harmony, Type type, string name, int count, string prefix, string finalizer = null, string postfix = null)
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Expected O, but got Unknown
		MethodInfo methodInfo = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single((MethodInfo m) => m.Name == name && m.GetParameters().Length == count);
		harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(CrossZAttackPatch), prefix, (Type[])null), (postfix == null) ? ((HarmonyMethod)null) : new HarmonyMethod(typeof(CrossZAttackPatch), postfix, (Type[])null), (HarmonyMethod)null, (finalizer == null) ? ((HarmonyMethod)null) : new HarmonyMethod(typeof(CrossZAttackPatch), finalizer, (Type[])null), (HarmonyMethod)null);
	}

	private static void BeforeRange(Vector3 selfPosition, ref Vector3 __2, IComponentRegister<IUnitRegister> attacker)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		if (IsPlayer(attacker) && ProjectZ(selfPosition, ref __2) && _rangeTraces++ < 30)
		{
			Plugin.LogBoth("[CrossZAttack] RANGE projected target Z for player; native X range retained.");
		}
	}

	private static void BeforeZControl(Vector3 selfPosition, ref Vector3 targetAttackPosition, IComponentRegister<IUnitRegister> attacker, ref Vector3 setPosition)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		if (IsPlayer(attacker))
		{
			if (ProjectZ(selfPosition, ref targetAttackPosition) && _rangeTraces++ < 30)
			{
				Plugin.LogBoth("[CrossZAttack] PURSUIT ignores target Z; native X range retained.");
			}
			ProjectZ(selfPosition, ref setPosition);
		}
	}

	private static void BeforeTreeRange(CheckAttackRangeAction __instance, Vector3 selfPosition, ref Vector3 targetPosition)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		if (IsPlayerStatus((__instance != null) ? __instance._status : null))
		{
			ProjectZ(selfPosition, ref targetPosition);
		}
	}

	internal static bool ProjectZ(Vector3 origin, ref Vector3 target)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		if (!float.IsFinite(origin.z) || !float.IsFinite(target.z))
		{
			return false;
		}
		bool result = target.z != origin.z;
		target.z = origin.z;
		return result;
	}

	private static void EnterHitSelection(SkillEffectHitTarget.SelectionData selectionData, out bool __state)
	{
		__state = _playerHitSelection;
		_playerHitSelection = selectionData != null && !selectionData.isOwnerEnemy && IsPlayer(selectionData.ownerRegister);
	}

	private static Exception LeaveHitSelection(Exception __exception, bool __state)
	{
		_playerHitSelection = __state;
		return __exception;
	}

	private static void AfterHitSelection(List<IComponentRegister<IUnitRegister>> __result)
	{
		if (_playerHitSelection && _selectionTraces++ < 30)
		{
			Plugin.LogBoth($"[CrossZAttack] HIT_SELECTION candidates={__result?.Count ?? 0}");
		}
	}

	private static void BeforeCollision(ref Vector3 skillHitBox, out bool __state)
	{
		__state = _playerHitSelection && CharacterFixes.CrossZAttackEnabled;
		if (__state)
		{
			skillHitBox.z = 0f;
		}
	}

	private static void AfterCollision(bool __state, bool __result)
	{
		if (__state && _hitTraces++ < 60)
		{
			Plugin.LogBoth($"[CrossZAttack] HIT_COLLISION ignoreZ=true result={__result}; native X/Y retained.");
		}
	}

	private static bool IsPlayer(IComponentRegister<IUnitRegister> register)
	{
		if (!CharacterFixes.CrossZAttackEnabled || register == null)
		{
			return false;
		}
		try
		{
			List<IRegisterBase> components = register.Components;
			if (components == null)
			{
				return false;
			}
			for (int i = 0; i < components.Count; i++)
			{
				IRegisterBase obj = components[i];
				UnitLocator val = ((obj != null) ? ((Il2CppObjectBase)obj).TryCast<UnitLocator>() : null);
				if ((Object)(object)val != (Object)null)
				{
					return IsPlayerStatus(val._status);
				}
			}
		}
		catch (Exception ex)
		{
			if (!_errorLogged)
			{
				_errorLogged = true;
				Plugin.ErrorBoth("[CrossZAttack] owner check failed: " + ex.Message);
			}
		}
		return false;
	}

	private static bool IsPlayerStatus(IUnitBattleStatus status)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Invalid comparison between Unknown and I4
		if (!CharacterFixes.CrossZAttackEnabled)
		{
			return false;
		}
		CharacterStatus val = ((status != null) ? ((Il2CppObjectBase)status).TryCast<CharacterStatus>() : null);
		if (val != null)
		{
			return (int)val._Side_k__BackingField == 0;
		}
		return false;
	}
}
