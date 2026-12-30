using System;
using System.Reflection;
using AbyssSniff.Reroll;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project.Ingame;
using Project.Ingame.AI.BehaviorTree.Adventurer;
using UniRx;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Patches;

public static class TargetZSnapPatch
{
	private sealed class Trace
	{
		public UnitLocator Locator;

		public Vector3 Before;

		public float TargetZ;

		public string Name;
	}

	private const int TraceLimit = 100;

	private static int _traceCount;

	private static bool _errorLogged;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Expected O, but got Unknown
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Expected O, but got Unknown
		//IL_00dc: Expected O, but got Unknown
		Harmony val = new Harmony("com.abysssniff.targetzsnap");
		try
		{
			Type[] array = new Type[2]
			{
				typeof(LongRangeMoveAttackRangePositionActionBase),
				typeof(MeleeRangeMoveAttackRangePositionActionBase)
			};
			foreach (Type type in array)
			{
				MethodInfo methodInfo = AccessTools.Method(type, "ExecuteMove", new Type[2]
				{
					typeof(Vector3),
					typeof(Vector3)
				}, (Type[])null);
				if (methodInfo == null || methodInfo.DeclaringType != type || methodInfo.ReturnType != typeof(void))
				{
					throw new MissingMethodException(type.FullName, "ExecuteMove(Vector3, Vector3)");
				}
				val.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(TargetZSnapPatch), "BeforeMove", (Type[])null), new HarmonyMethod(typeof(TargetZSnapPatch), "AfterMove", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			Plugin.WarnBoth("[TargetZSnap] installed: player melee/ranged pursuit only; target-centre Z; native X/Y; F4 gated.");
		}
		catch (Exception ex)
		{
			val.UnpatchSelf();
			Plugin.ErrorBoth("[TargetZSnap] install failed; original movement retained: " + ex.Message);
		}
	}

	private static void BeforeMove(MoveAttackRangePositionActionBase __instance, ref Vector3 newTargetPosition, ref Vector3 currentPosition, out Trace __state)
	{
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Unknown result type (might be due to invalid IL or missing references)
		//IL_017c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_019d: Unknown result type (might be due to invalid IL or missing references)
		//IL_019f: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a7: Unknown result type (might be due to invalid IL or missing references)
		__state = null;
		if (!CharacterFixes.InstantTargetZEnabled || __instance == null)
		{
			return;
		}
		try
		{
			if (((Il2CppObjectBase)__instance).TryCast<PlayerLongRangeMoveAttackRangePositionAction>() == null && ((Il2CppObjectBase)__instance).TryCast<PlayerMeleeRangeMoveAttackRangePositionAction>() == null)
			{
				return;
			}
			ICharacterStatus status = ((AdventurerBTAction)__instance)._status;
			CharacterStatus val = ((status != null) ? ((Il2CppObjectBase)status).TryCast<CharacterStatus>() : null);
			UnitLocator locator = ((AdventurerBTAction)__instance)._locator;
			if (val == null || (int)val._Side_k__BackingField != 0)
			{
				return;
			}
			ReactiveProperty<bool> isDead_k__BackingField = val._IsDead_k__BackingField;
			if ((isDead_k__BackingField != null && isDead_k__BackingField.Value) || (Object)(object)locator == (Object)null || !((Component)locator).gameObject.activeInHierarchy || locator._IsFixingPos_k__BackingField)
			{
				return;
			}
			UnitTargetContainer unitTargetContainer = __instance._unitTargetContainer;
			UnitLocator val2 = Find<UnitLocator>((unitTargetContainer != null) ? unitTargetContainer._moveTarget : null);
			if ((Object)(object)val2 == (Object)null || !((Component)val2).gameObject.activeInHierarchy)
			{
				return;
			}
			IUnitBattleStatus status2 = val2._status;
			CharacterStatus obj = ((status2 != null) ? ((Il2CppObjectBase)status2).TryCast<CharacterStatus>() : null);
			if (obj != null && obj._IsDead_k__BackingField?.Value == true)
			{
				return;
			}
			Vector3 currentPosition_k__BackingField = locator._CurrentPosition_k__BackingField;
			if (currentPosition_k__BackingField.x != currentPosition.x || currentPosition_k__BackingField.y != currentPosition.y || currentPosition_k__BackingField.z != currentPosition.z)
			{
				return;
			}
			float z = val2.GetAttackPosition(locator._UnitDirection_k__BackingField).z;
			if (TryAlign(currentPosition, newTargetPosition, z, out var start, out var end))
			{
				Trace trace = ((_traceCount < 100) ? new Trace
				{
					Locator = locator,
					Before = currentPosition,
					TargetZ = z,
					Name = val.Name
				} : null);
				currentPosition = start;
				newTargetPosition = end;
				if (trace != null)
				{
					_traceCount++;
					__state = trace;
				}
			}
		}
		catch (Exception ex)
		{
			if (!_errorLogged)
			{
				_errorLogged = true;
				Plugin.ErrorBoth("[TargetZSnap] movement observation/apply failed: " + ex.Message);
			}
		}
	}

	internal static bool TryAlign(Vector3 current, Vector3 destination, float targetZ, out Vector3 start, out Vector3 end)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		start = current;
		end = destination;
		if (!Finite(current) || !Finite(destination) || !float.IsFinite(targetZ))
		{
			return false;
		}
		if (current.z == targetZ && destination.z == targetZ)
		{
			return false;
		}
		start.z = targetZ;
		end.z = targetZ;
		return true;
	}

	private static bool Finite(Vector3 p)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		if (float.IsFinite(p.x) && float.IsFinite(p.y))
		{
			return float.IsFinite(p.z);
		}
		return false;
	}

	private static T Find<T>(IComponentRegister<IUnitRegister> register) where T : Il2CppObjectBase
	{
		List<IRegisterBase> val = register?.Components;
		if (val == null)
		{
			return default(T);
		}
		for (int i = 0; i < val.Count; i++)
		{
			IRegisterBase obj = val[i];
			T val2 = ((obj != null) ? ((Il2CppObjectBase)obj).TryCast<T>() : default(T));
			if (val2 != null)
			{
				return val2;
			}
		}
		return default(T);
	}

	private static void AfterMove(Trace __state)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		if (__state == null)
		{
			return;
		}
		try
		{
			Vector3 currentPosition_k__BackingField = __state.Locator._CurrentPosition_k__BackingField;
			Plugin.LogBoth(FormattableString.Invariant($"[TargetZSnap] APPLIED name={__state.Name} z={__state.Before.z:R}->{currentPosition_k__BackingField.z:R} targetZ={__state.TargetZ:R} aligned={currentPosition_k__BackingField.z == __state.TargetZ} xStep={currentPosition_k__BackingField.x - __state.Before.x:R} yStep={currentPosition_k__BackingField.y - __state.Before.y:R}"));
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[TargetZSnap] readback failed: " + ex.Message);
		}
	}
}
