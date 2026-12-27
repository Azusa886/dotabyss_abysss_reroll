using AbyssSniff.Patches;

namespace AbyssSniff.Reroll;

public static class CharacterFixes
{
	private static RerollConfig _config;

	public static bool Enabled { get; private set; } = true;

	public static bool InstantTargetZEnabled
	{
		get
		{
			if (Enabled)
			{
				return _config?.instant_target_z_enabled ?? false;
			}
			return false;
		}
	}

	public static bool CrossZAttackEnabled
	{
		get
		{
			if (Enabled)
			{
				return _config?.cross_z_attack_enabled ?? false;
			}
			return false;
		}
	}

	public static void Initialize(RerollConfig config)
	{
		_config = config;
		Enabled = config?.character_fixes_enabled ?? true;
		LaveriaTeamKillFixPatch.OnCharacterFixesChanged(Enabled);
		Plugin.LogBoth("[CharacterFixes] F4 switch loaded: " + (Enabled ? "ON" : "OFF") + ".");
		Plugin.LogBoth($"[CrossZAttack] config enabled={CrossZAttackEnabled}; F4 master + cross_z_attack_enabled; Z snap retired.");
	}

	public static bool Toggle()
	{
		bool flag = (Enabled = !Enabled);
		if (_config != null)
		{
			_config.character_fixes_enabled = flag;
		}
		LaveriaTeamKillFixPatch.OnCharacterFixesChanged(flag);
		string error;
		bool num = RerollConfig.SaveCharacterFixesEnabled(flag, out error);
		string text = (flag ? "已開啟" : "已關閉");
		ToastOverlay.Show(num ? ("體驗優化：" + text + "（F4）") : ("體驗優化：" + text + "，config 儲存失敗"));
		if (num)
		{
			Plugin.WarnBoth($"[CharacterFixes] F4 -> {(flag ? "ON" : "OFF")}; saved character_fixes_enabled={flag}.");
		}
		else
		{
			Plugin.ErrorBoth("[CharacterFixes] F4 -> " + (flag ? "ON" : "OFF") + ", but config save failed: " + error);
		}
		return flag;
	}
}
