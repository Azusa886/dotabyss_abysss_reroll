using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Project.Ingame;
using UnityEngine;

namespace AbyssSniff.Reroll;

public static class BattleDeathWatcher
{
	private const string HarmonyId = "com.abysssniff.battledeathwatch";

	private struct PendingCheck
	{
		public CharacterStatus Status;

		public float Deadline;
	}

	private static Harmony _harmony;

	private static Type _damageAttrType;

	private static MethodInfo _mTarget;

	private static bool _installed;

	private static readonly Dictionary<IntPtr, PendingCheck> _pending = new Dictionary<IntPtr, PendingCheck>();

	private static bool _deathTriggered;

	private static int _diagLogs;

	public static bool Triggered => _deathTriggered;

	public static void Initialize()
	{
		try
		{
			if (_installed)
			{
				return;
			}
			_damageAttrType = FindType("Project.Ingame.DamageAttribute");
			Type type = FindType("Project.Ingame.UnitHpStatus");
			Type type2 = FindType("Project.Ingame.CharacterStatus");
			if (_damageAttrType == null || type == null || type2 == null)
			{
				Plugin.ErrorBoth($"[DeathWatch] install failed — DamageAttribute={_damageAttrType != null} UnitHpStatus={type != null} CharacterStatus={type2 != null}");
				return;
			}
			_mTarget = AccessTools.Method(_damageAttrType, "get_Target", (Type[])null, (Type[])null);
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo m) => m.Name == "Damage" && m.GetParameters().Length == 1);
			if (_mTarget == null || methodInfo == null)
			{
				Plugin.ErrorBoth($"[DeathWatch] install failed — get_Target={_mTarget != null} UnitHpStatus.Damage={methodInfo != null}");
				return;
			}
			_harmony = new Harmony("com.abysssniff.battledeathwatch");
			_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(BattleDeathWatcher), "Post_Damage", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			_installed = true;
			Plugin.LogBoth("[DeathWatch] installed: in either Nether mode, an allied character death during battle triggers the same reroll action as a no-match reroll.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[DeathWatch] install failed: " + ex);
		}
	}

	private static Type FindType(string fullName)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		for (int i = 0; i < assemblies.Length; i++)
		{
			Type type = assemblies[i].GetType(fullName);
			if (type != null)
			{
				return type;
			}
		}
		return null;
	}

	public static void ResetForNewBattle()
	{
		_deathTriggered = false;
		_pending.Clear();
	}

	private static bool ShouldWatch()
	{
		try
		{
			if (!RerollToggles.Master || !RerollToggles.Nether)
			{
				return false;
			}
			int lastQuestType = DropAnalyzer.LastQuestType;
			return lastQuestType == 110 || lastQuestType == 111;
		}
		catch
		{
			return false;
		}
	}

	private static void Post_Damage(object __instance, object[] __args)
	{
		try
		{
			if (!ShouldWatch() || __args == null || __args.Length == 0 || __args[0] == null || _mTarget == null)
			{
				return;
			}
			object obj = _mTarget.Invoke(__args[0], null);
			CharacterStatus characterStatus = FindCharacterStatus(obj);
			if (characterStatus == null)
			{
				return;
			}
			if (characterStatus.Side != CharacterSide.Player || characterStatus.InstanceType != UnitInstanceType.OriginalUnit)
			{
				return;
			}
			if (IsDead(characterStatus))
			{
				TriggerDeath(characterStatus, "damage");
				return;
			}
			if (_diagLogs < 5)
			{
				_diagLogs++;
				Plugin.LogBoth($"[DeathWatch] ally damaged: {SafeName(characterStatus)} (still alive) — queued for follow-up death check.");
			}
			QueuePending(characterStatus);
		}
		catch (Exception ex)
		{
			if (_diagLogs < 5)
			{
				_diagLogs++;
				Plugin.ErrorBoth("[DeathWatch] post-damage check failed open: " + ex.Message);
			}
		}
	}

	public static void Tick()
	{
		if (_pending.Count == 0)
		{
			return;
		}
		if (!ShouldWatch())
		{
			_pending.Clear();
			return;
		}
		float time = Time.time;
		List<IntPtr> list = null;
		foreach (KeyValuePair<IntPtr, PendingCheck> item in _pending)
		{
			PendingCheck value = item.Value;
			if (value.Status == null || time > value.Deadline)
			{
				(list ?? (list = new List<IntPtr>())).Add(item.Key);
				continue;
			}
			if (IsDead(value.Status))
			{
				TriggerDeath(value.Status, "damage-followup");
				return;
			}
		}
		if (list != null)
		{
			foreach (IntPtr item2 in list)
			{
				_pending.Remove(item2);
			}
		}
	}

	private static void QueuePending(CharacterStatus status)
	{
		try
		{
			IntPtr key = ((Il2CppObjectBase)status).Pointer;
			if (!_pending.ContainsKey(key))
			{
				_pending[key] = new PendingCheck
				{
					Status = status,
					Deadline = Time.time + 1.5f
				};
			}
		}
		catch
		{
		}
	}

	private static void TriggerDeath(CharacterStatus status, string reason)
	{
		if (_deathTriggered)
		{
			return;
		}
		_deathTriggered = true;
		_pending.Clear();
		string text = SafeName(status);
		Plugin.WarnBoth($"[DeathWatch] NETHER ally character died: {text} ({reason}) — triggering reroll (same action as no-match reroll).");
		DropAnalyzer.OnNetherCharacterDied(text);
	}

	private static bool IsDead(CharacterStatus status)
	{
		try
		{
			if (status == null)
			{
				return false;
			}
			if (status.IsDead != null && status.IsDead.Value)
			{
				return true;
			}
			if (status.IsDeadEnd != null && status.IsDeadEnd.Value)
			{
				return true;
			}
			BattleHp normalHp = status.NormalHp;
			return normalHp != null && normalHp.IsDead != null && normalHp.IsDead.Value;
		}
		catch
		{
			return false;
		}
	}

	private static CharacterStatus FindCharacterStatus(object register)
	{
		try
		{
			if (register == null)
			{
				return null;
			}
			MethodInfo method = register.GetType().GetMethod("get_Components");
			if (method == null)
			{
				return null;
			}
			object obj = method.Invoke(register, null);
			if (obj == null)
			{
				return null;
			}
			Type type = obj.GetType();
			MethodInfo method2 = type.GetMethod("get_Count");
			MethodInfo method3 = type.GetMethod("get_Item");
			if (method2 == null || method3 == null)
			{
				return null;
			}
			int num = (int)method2.Invoke(obj, null);
			for (int i = 0; i < num; i++)
			{
				object c = method3.Invoke(obj, new object[1] { i });
				CharacterStatus characterStatus = TryCastStatus(c);
				if (characterStatus != null)
				{
					return characterStatus;
				}
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private static CharacterStatus TryCastStatus(object c)
	{
		try
		{
			if (c == null)
			{
				return null;
			}
			Il2CppObjectBase val = c as Il2CppObjectBase;
			if (val != null)
			{
				return val.TryCast<CharacterStatus>();
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private static string SafeName(CharacterStatus status)
	{
		try
		{
			return status.Name ?? "?";
		}
		catch
		{
			return "?";
		}
	}
}
