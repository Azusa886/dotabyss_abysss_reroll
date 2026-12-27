using System;
using System.IO;

namespace AbyssSniff.Reroll;

public static class RerollToggles
{
	public enum Kind
	{
		Master,
		Nether,
		Exploration,
		Disaster,
		CodePurpleFirst,
		ForceChain
	}

	public static readonly string StatePath = Plugin.DataPath("reroll_toggles.txt");

	private static volatile bool _master = true;

	private static volatile bool _nether = true;

	private static volatile bool _exploration = true;

	private static volatile bool _disaster = true;

	private static volatile bool _codePurpleFirst;

	private static volatile bool _forceChain;

	public static bool Master => _master;

	public static bool Nether => _nether;

	public static bool Exploration => _exploration;

	public static bool Disaster => _disaster;

	public static bool CodePurpleFirst => _codePurpleFirst;

	public static bool ForceChain => _forceChain;

	public static void Initialize(bool configEnabled, bool forceChainDefault = false)
	{
		_master = configEnabled;
		_forceChain = forceChainDefault;
		Load();
		Plugin.LogBoth($"[Toggle] 開關 — 總:{S(_master)} 深淵:{S(_nether)} 探索:{S(_exploration)} 災厄:{S(_disaster)} Code紫優先:{S(_codePurpleFirst)} 水晶:{S(_forceChain)}" + "（右上角面板點擊切換，F6 收合；狀態存 " + StatePath + "）");
	}

	public static bool Get(Kind k)
	{
		return k switch
		{
			Kind.Nether => _nether, 
			Kind.Exploration => _exploration, 
			Kind.Disaster => _disaster, 
			Kind.CodePurpleFirst => _codePurpleFirst, 
			Kind.ForceChain => _forceChain, 
			_ => _master, 
		};
	}

	public static string Label(Kind k)
	{
		return k switch
		{
			Kind.Nether => "深淵", 
			Kind.Exploration => "探索", 
			Kind.Disaster => "災厄", 
			Kind.CodePurpleFirst => "Code 紫優先", 
			Kind.ForceChain => "水晶", 
			_ => "總開關", 
		};
	}

	public static void Toggle(Kind k)
	{
		bool flag = !Get(k);
		switch (k)
		{
		case Kind.Nether:
			_nether = flag;
			break;
		case Kind.Exploration:
			_exploration = flag;
			break;
		case Kind.Disaster:
			_disaster = flag;
			break;
		case Kind.CodePurpleFirst:
			_codePurpleFirst = flag;
			break;
		case Kind.ForceChain:
			_forceChain = flag;
			break;
		default:
			_master = flag;
			break;
		}
		string value = k switch
		{
			Kind.CodePurpleFirst => flag ? $"（浸食 <{NetherBuffPicker.PurpleFirstErosionLimit} 時採 紫 > 紅 = 黃 > 藍；達門檻後自動回五藍策略）" : "（下一次 Code 選擇起恢復侵蝕減免策略）", 
			Kind.ForceChain => flag ? "（戰鬥中魔力/人數達標就自動放水晶；不受總開關影響）" : "（不再自動放水晶）", 
			_ => flag ? "" : ((k == Kind.Master) ? "（不 reroll、不自動點擊、不選 アビスコード、不自動尋路；**「水晶」列不受影響**）" : "（該類型只判定+log，不會撤退/全滅/回廣場；自動點擊/選卡/尋路仍照跑）"), 
		};
		Plugin.WarnBoth($"[Toggle] {Label(k)} → {S(flag)}{value}");
		Save();
	}

	private static string S(bool b)
	{
		if (!b)
		{
			return "OFF";
		}
		return "ON";
	}

	private static void Load()
	{
		try
		{
			if (!File.Exists(StatePath))
			{
				return;
			}
			string[] array = File.ReadAllLines(StatePath);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 0 || text.StartsWith("#"))
				{
					continue;
				}
				int num = text.IndexOf('=');
				if (num > 0)
				{
					string text2 = text.Substring(0, num).Trim().ToLowerInvariant();
					string text3 = text.Substring(num + 1).Trim().ToLowerInvariant();
					int num2;
					switch (text3)
					{
					default:
						num2 = ((!(text3 == "no")) ? 1 : 0);
						break;
					case "0":
					case "false":
					case "off":
						num2 = 0;
						break;
					}
					bool flag = (byte)num2 != 0;
					switch (text2)
					{
					case "master":
						_master = flag;
						break;
					case "nether":
						_nether = flag;
						break;
					case "exploration":
						_exploration = flag;
						break;
					case "disaster":
						_disaster = flag;
						break;
					case "codepurplefirst":
						_codePurpleFirst = flag;
						break;
					case "forcechain":
						_forceChain = flag;
						break;
					}
				}
			}
			Plugin.LogBoth("[Toggle] 讀取 " + StatePath + " — 沿用上次的開關狀態（覆蓋 config.enabled）。");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Toggle] 讀取 " + StatePath + " 失敗：" + ex.Message);
		}
	}

	private static void Save()
	{
		try
		{
			File.WriteAllText(StatePath, "# AbyssSniff reroll 開關（右上角面板寫入；1=ON 0=OFF）\r\n" + $"master={_master}\r\n" + $"nether={_nether}\r\n" + $"exploration={_exploration}\r\n" + $"disaster={_disaster}\r\n" + $"codepurplefirst={_codePurpleFirst}\r\n" + $"forcechain={_forceChain}\r\n");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Toggle] 寫入 " + StatePath + " 失敗：" + ex.Message);
		}
	}
}
