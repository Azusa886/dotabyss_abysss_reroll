using System.IO;
using AbyssSniff.Patches;
using AbyssSniff.Reroll;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace AbyssSniff;

[BepInPlugin("AbyssSniff", "AbyssSniff", "1.6.4")]
public class Plugin : BasePlugin
{
	public static ManualLogSource Log;

	public static string LogDir;

	public static bool ConsoleLogEnabled = true;

	public static string PluginDir => Path.Combine(Paths.PluginPath, "AbyssSniff");

	public static string DataDir => Path.Combine(PluginDir, "data");

	public static bool FileLogEnabled => false;

	public static string DataPath(string fileName)
	{
		return Path.Combine(DataDir, fileName);
	}

	public override void Load()
	{
		Log = ((BasePlugin)this).Log;
		Directory.CreateDirectory(PluginDir);
		Directory.CreateDirectory(DataDir);
		LogDir = Path.Combine(DataDir, "dumps");
		Directory.CreateDirectory(LogDir);
		LogBoth("AbyssSniff v1.6.4 loaded — data: " + DataDir);
		InteropBindingAudit.Initialize();
		ApiSniffPatch.Initialize();
		NetherCheckpointPatch.Initialize();
		DefenceProbePatch.Initialize();
		DpsProbePatch.Initialize();
		AccessoryProbePatch.Initialize();
		AbnormalConditionFixPatch.Initialize();
		BuffBugFixPatch.Initialize();
		ReviveStartBuffRestorePatch.Initialize();
		AutoDefensiveTowerPatch.Initialize();
		CrossZAttackPatch.Initialize();
		LaveriaTeamKillFixPatch.Initialize();
		WarnBoth("[ContinuousFix] disabled: the official client now applies in-battle continuous-attack-rate buffs.");
		ExplorationMissionBadgeFixPatch.Initialize();
		ManaGemUnequipPatch.Initialize();
		DropAnalyzer.Initialize();
		UpdateNotifier.Initialize();
	}

	public static void LogBoth(string msg)
	{
		if (ConsoleLogEnabled)
		{
			Log.LogInfo((object)msg);
		}
	}

	public static void WarnBoth(string msg)
	{
		if (ConsoleLogEnabled)
		{
			Log.LogWarning((object)msg);
		}
	}

	public static void ErrorBoth(string msg)
	{
		Log.LogError((object)msg);
	}
}
