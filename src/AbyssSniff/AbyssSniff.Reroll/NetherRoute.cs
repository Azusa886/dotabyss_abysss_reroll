using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace AbyssSniff.Reroll;

public static class NetherRoute
{
	public static bool OverlayEnabled = true;

	public static bool ConsoleEnabled = true;

	private static HashSet<int> _targetTypes = new HashSet<int> { 3 };

	private static HashSet<int> _secondaryTypes = new HashSet<int> { 1 };

	private const long ScoreScale = 100000L;

	private static Dictionary<long, int> _floorType = new Dictionary<long, int>();

	private static bool _masterLoaded;

	public static volatile string OverlayText = "";

	private static Dictionary<long, int> _grid = new Dictionary<long, int>();

	public static volatile int LastBattleType = -1;

	public static volatile int LastBattleLevel = -1;

	public static volatile int CurrentErosion = -1;

	public static volatile int NextStepLevel = -1;

	public static volatile int NextStepIndex = -1;

	public static volatile int NextStepType = -1;

	public static volatile (int level, int index)[] RoutePath = Array.Empty<(int, int)>();

	private static volatile Dictionary<long, long> _cellScore = new Dictionary<long, long>();

	public static volatile long[] OwnedCodeIds = Array.Empty<long>();

	public static volatile long[] ActiveCodeIds = Array.Empty<long>();

	public static int CurrentNetherType = 1;

	private static long GridKey(int level, int index)
	{
		return (long)level * 10000L + index;
	}

	public static long CellScore(int level, int index)
	{
		if (!_cellScore.TryGetValue(GridKey(level, index), out var value))
		{
			return long.MinValue;
		}
		return value;
	}

	public static bool HasActiveCode(long id)
	{
		long[] activeCodeIds = ActiveCodeIds;
		if (activeCodeIds == null)
		{
			return false;
		}
		long[] array = activeCodeIds;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] == id)
			{
				return true;
			}
		}
		return false;
	}

	public static int CountOwnedByCategory(int category)
	{
		long[] ownedCodeIds = OwnedCodeIds;
		if (ownedCodeIds == null || ownedCodeIds.Length == 0)
		{
			return 0;
		}
		HashSet<long> hashSet = new HashSet<long>();
		int num = 0;
		long[] array = ownedCodeIds;
		foreach (long num2 in array)
		{
			if (NetherBuffPicker.CategoryOfId(num2) == category && hashSet.Add(num2))
			{
				num++;
			}
		}
		return num;
	}

	public static void NoteStartBattle(int level, int index)
	{
		LastBattleLevel = level;
		LastBattleType = (_grid.TryGetValue(GridKey(level, index), out var value) ? value : (-1));
		Plugin.LogBoth($"[Nether] start-battle floor L{level} idx{index} → type {LastBattleType} ({TypeName(LastBattleType)}).");
	}

	public static void Configure(bool overlay, bool console, IEnumerable<int> targetTypes, IEnumerable<int> secondaryTypes = null)
	{
		OverlayEnabled = overlay;
		ConsoleEnabled = console;
		if (targetTypes != null)
		{
			HashSet<int> hashSet = new HashSet<int>(targetTypes);
			if (hashSet.Count > 0)
			{
				_targetTypes = hashSet;
			}
		}
		if (secondaryTypes != null)
		{
			HashSet<int> hashSet2 = new HashSet<int>(secondaryTypes);
			if (hashSet2.Count > 0)
			{
				_secondaryTypes = hashSet2;
			}
		}
		if (OverlayEnabled)
		{
			NetherOverlay.Ensure();
		}
	}

	public static void LoadMasterTypes()
	{
		if (_masterLoaded)
		{
			return;
		}
		_masterLoaded = true;
		try
		{
			string text = Path.Combine(Application.persistentDataPath, "DownloadCache");
			if (!Directory.Exists(text))
			{
				Plugin.WarnBoth("[Nether] DownloadCache not found: " + text);
				return;
			}
			string text2 = null;
			long num = 0L;
			string[] files = Directory.GetFiles(text, "*.dat");
			foreach (string text3 in files)
			{
				long length = new FileInfo(text3).Length;
				if (length >= 1000000)
				{
					byte[] array = new byte[1];
					using (FileStream fileStream = File.OpenRead(text3))
					{
						fileStream.Read(array, 0, 1);
					}
					if ((array[0] == 222 || array[0] == 223) && length > num)
					{
						text2 = text3;
						num = length;
					}
				}
			}
			if (text2 == null)
			{
				Plugin.WarnBoth("[Nether] No master .dat found in DownloadCache.");
				return;
			}
			List<List<object>> list = new MsgpackReader(File.ReadAllBytes(text2)).ExtractTableRows("m_nether_map_floors");
			if (list == null)
			{
				Plugin.WarnBoth("[Nether] m_nether_map_floors not in master.");
				return;
			}
			foreach (List<object> item in list)
			{
				if (item.Count > 10 && item[0] is long key && item[10] is long num2)
				{
					_floorType[key] = (int)num2;
				}
			}
			Plugin.LogBoth($"[Nether] Master floor-types loaded: {_floorType.Count} floors from {Path.GetFileName(text2)}.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Nether] LoadMasterTypes failed: " + ex.Message);
		}
	}

	public static bool LooksLikeNetherMap(byte[] data)
	{
		return IndexOf(data, "t_nether_map_floors") >= 0;
	}

	public static void OnResponse(byte[] data)
	{
		try
		{
			if (_floorType.Count == 0)
			{
				LoadMasterTypes();
			}
			if (!(Nav(new MsgpackReader(data).Read() as Dictionary<string, object>, "contents") is Dictionary<string, object> dictionary))
			{
				return;
			}
			object value;
			List<object> list = (dictionary.TryGetValue("t_nether_map_floors", out value) ? (value as List<object>) : null);
			if (list == null || list.Count == 0)
			{
				return;
			}
			List<NetherFloor> list2 = new List<NetherFloor>(list.Count);
			foreach (object item3 in list)
			{
				if (!(item3 is Dictionary<string, object> dictionary2))
				{
					continue;
				}
				NetherFloor netherFloor = new NetherFloor
				{
					Id = AsLong(dictionary2, "id"),
					TemplateId = AsLong(dictionary2, "m_nether_map_floor_id"),
					Level = (int)AsLong(dictionary2, "floor_level"),
					Index = (int)AsLong(dictionary2, "floor_index"),
					Hidden = (AsLong(dictionary2, "is_hidden") != 0)
				};
				if (dictionary2.TryGetValue("m_nether_map_floor_prev_ids", out var value2) && value2 is List<object> list3)
				{
					foreach (object item4 in list3)
					{
						if (item4 is long item)
						{
							netherFloor.PrevTemplateIds.Add(item);
						}
					}
				}
				netherFloor.Type = (_floorType.TryGetValue(netherFloor.TemplateId, out var value3) ? value3 : (-1));
				netherFloor.IsTarget = _targetTypes.Contains(netherFloor.Type);
				netherFloor.IsSecondary = _secondaryTypes.Contains(netherFloor.Type);
				list2.Add(netherFloor);
			}
			Dictionary<long, int> dictionary3 = new Dictionary<long, int>(list2.Count);
			foreach (NetherFloor item5 in list2)
			{
				dictionary3[GridKey(item5.Level, item5.Index)] = item5.Type;
			}
			_grid = dictionary3;
			int curLevel = -1;
			int curIndex = -1;
			int strongSoFar = -1;
			int num = -1;
			int maxLevel = 150;
			if (Nav(dictionary, "records", "t_nethers", "up") is List<object> { Count: >0 } list4 && list4[0] is Dictionary<string, object> dictionary4)
			{
				curLevel = (int)AsLong(dictionary4, "floor_level");
				curIndex = (int)AsLong(dictionary4, "floor_index");
				strongSoFar = (int)AsLong(dictionary4, "strong_enemy_count");
				if (dictionary4.TryGetValue("erosion_point", out var value4) && value4 is long num2)
				{
					num = (int)num2;
				}
				CurrentErosion = num;
				long num3 = AsLong(dictionary4, "max_floor_level");
				if (num3 > 0)
				{
					maxLevel = (int)num3;
				}
				int num4 = (int)AsLong(dictionary4, "m_nether_id");
				if (num4 > 0)
				{
					CurrentNetherType = num4;
				}
				if (dictionary4.TryGetValue("m_nether_code_ids", out var value5) && value5 is List<object> list5)
				{
					List<long> list6 = new List<long>(list5.Count);
					foreach (object item6 in list5)
					{
						if (item6 is long item2)
						{
							list6.Add(item2);
						}
					}
					ActiveCodeIds = list6.ToArray();
				}
			}
			if (dictionary.TryGetValue("t_nether_codes", out var value6) && value6 is List<object> list7)
			{
				List<long> list8 = new List<long>();
				HashSet<long> hashSet = new HashSet<long>();
				foreach (object item7 in list7)
				{
					if (item7 is Dictionary<string, object> m && AsLong(m, "amount") >= 1)
					{
						long num5 = AsLong(m, "m_nether_code_id");
						if (num5 != 0L && hashSet.Add(num5))
						{
							list8.Add(num5);
						}
					}
				}
				OwnedCodeIds = list8.ToArray();
			}
			Solve(list2, curLevel, curIndex, strongSoFar, num, maxLevel);
		}
		catch (Exception value7)
		{
			Plugin.ErrorBoth($"[Nether] OnResponse failed: {value7}");
		}
	}

	private static void Solve(List<NetherFloor> floors, int curLevel, int curIndex, int strongSoFar, int erosion, int maxLevel)
	{
		floors.Sort((NetherFloor a, NetherFloor b) => (a.Level == b.Level) ? (a.Index - b.Index) : (a.Level - b.Level));
		Dictionary<int, List<NetherFloor>> dictionary = new Dictionary<int, List<NetherFloor>>();
		foreach (NetherFloor floor in floors)
		{
			if (!dictionary.TryGetValue(floor.Level, out var value))
			{
				value = (dictionary[floor.Level] = new List<NetherFloor>());
			}
			value.Add(floor);
		}
		foreach (NetherFloor floor2 in floors)
		{
			foreach (long prevTemplateId in floor2.PrevTemplateIds)
			{
				NetherFloor netherFloor = null;
				foreach (NetherFloor floor3 in floors)
				{
					if (floor3.TemplateId == prevTemplateId && floor3.Level < floor2.Level && (netherFloor == null || floor3.Level > netherFloor.Level))
					{
						netherFloor = floor3;
					}
				}
				if (netherFloor != null)
				{
					floor2.Prev.Add(netherFloor);
				}
			}
		}
		NetherFloor netherFloor2 = null;
		if (curLevel >= 0 && dictionary.TryGetValue(curLevel, out var value2))
		{
			foreach (NetherFloor item in value2)
			{
				if (item.Index == curIndex)
				{
					netherFloor2 = item;
					break;
				}
			}
		}
		if (netherFloor2 == null)
		{
			foreach (NetherFloor floor4 in floors)
			{
				if (floor4.Prev.Count == 0)
				{
					netherFloor2 = floor4;
					break;
				}
			}
		}
		if (netherFloor2 == null)
		{
			OverlayText = "[Nether] route: no start node.";
			return;
		}
		netherFloor2.Best = 0L;
		foreach (NetherFloor floor5 in floors)
		{
			if (floor5.Level <= netherFloor2.Level)
			{
				continue;
			}
			long num = long.MinValue;
			NetherFloor netherFloor3 = null;
			foreach (NetherFloor item2 in floor5.Prev)
			{
				if (item2.Best != long.MinValue && item2.Best > num)
				{
					num = item2.Best;
					netherFloor3 = item2;
				}
			}
			if (netherFloor3 != null)
			{
				floor5.Best = num + (floor5.IsTarget ? 100000 : 0) + (floor5.IsSecondary ? 1 : 0);
				floor5.From = netherFloor3;
			}
		}
		NetherFloor netherFloor4 = null;
		foreach (NetherFloor floor6 in floors)
		{
			if (floor6.Best != long.MinValue && floor6.From != null && (netherFloor4 == null || floor6.Level > netherFloor4.Level || (floor6.Level == netherFloor4.Level && floor6.Best > netherFloor4.Best)))
			{
				netherFloor4 = floor6;
			}
		}
		List<NetherFloor> list2 = new List<NetherFloor>();
		NetherFloor netherFloor5 = netherFloor4;
		while (netherFloor5 != null && netherFloor5 != netherFloor2)
		{
			list2.Add(netherFloor5);
			netherFloor5 = netherFloor5.From;
		}
		list2.Reverse();
		if (list2.Count > 0)
		{
			NextStepLevel = list2[0].Level;
			NextStepIndex = list2[0].Index;
			NextStepType = list2[0].Type;
		}
		else
		{
			NextStepLevel = -1;
			NextStepIndex = -1;
			NextStepType = -1;
		}
		(int, int)[] array = new(int, int)[list2.Count];
		for (int num2 = 0; num2 < list2.Count; num2++)
		{
			array[num2] = (list2[num2].Level, list2[num2].Index);
		}
		RoutePath = array;
		Dictionary<NetherFloor, List<NetherFloor>> dictionary2 = new Dictionary<NetherFloor, List<NetherFloor>>();
		foreach (NetherFloor floor7 in floors)
		{
			foreach (NetherFloor item3 in floor7.Prev)
			{
				if (!dictionary2.TryGetValue(item3, out var value3))
				{
					value3 = (dictionary2[item3] = new List<NetherFloor>());
				}
				value3.Add(floor7);
			}
		}
		Dictionary<NetherFloor, long> dictionary3 = new Dictionary<NetherFloor, long>(floors.Count);
		Dictionary<long, long> dictionary4 = new Dictionary<long, long>(floors.Count);
		for (int num3 = floors.Count - 1; num3 >= 0; num3--)
		{
			NetherFloor netherFloor6 = floors[num3];
			long num4 = 0L;
			if (dictionary2.TryGetValue(netherFloor6, out var value4))
			{
				foreach (NetherFloor item4 in value4)
				{
					if (dictionary3.TryGetValue(item4, out var value5) && value5 > num4)
					{
						num4 = value5;
					}
				}
			}
			long value6 = (dictionary3[netherFloor6] = num4 + (netherFloor6.IsTarget ? 100000 : 0) + (netherFloor6.IsSecondary ? 1 : 0));
			dictionary4[GridKey(netherFloor6.Level, netherFloor6.Index)] = value6;
		}
		_cellScore = dictionary4;
		BuildText(netherFloor2, list2, strongSoFar, erosion, maxLevel);
	}

	private static void BuildText(NetherFloor start, List<NetherFloor> path, int strongSoFar, int erosion, int maxLevel)
	{
		int num = 0;
		int num2 = 0;
		foreach (NetherFloor item in path)
		{
			if (item.IsTarget)
			{
				num++;
			}
			if (item.IsSecondary)
			{
				num2++;
			}
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("深淵 · 最多強敵路線\n");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
		handler.AppendLiteral("現在 L");
		handler.AppendFormatted(start.Level);
		stringBuilder3.Append(ref handler);
		if (strongSoFar >= 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder2);
			handler.AppendLiteral("\u3000已破強敵 ");
			handler.AppendFormatted(strongSoFar);
			stringBuilder4.Append(ref handler);
		}
		if (erosion >= 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
			handler.AppendLiteral("\u3000浸食 ");
			handler.AppendFormatted(erosion);
			stringBuilder5.Append(ref handler);
		}
		stringBuilder.Append('\n');
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 3, stringBuilder2);
		handler.AppendLiteral("剩餘可吃強敵：");
		handler.AppendFormatted(num);
		handler.AppendLiteral("\u3000戰鬥：");
		handler.AppendFormatted(num2);
		handler.AppendLiteral("（到 L");
		handler.AppendFormatted(maxLevel);
		handler.AppendLiteral("）\n");
		stringBuilder6.Append(ref handler);
		if (path.Count > 0)
		{
			NetherFloor netherFloor = path[0];
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 3, stringBuilder2);
			handler.AppendLiteral("下一步 → L");
			handler.AppendFormatted(netherFloor.Level);
			handler.AppendLiteral(" 第");
			handler.AppendFormatted(netherFloor.Index);
			handler.AppendLiteral("格 [");
			handler.AppendFormatted(TypeName(netherFloor.Type));
			handler.AppendLiteral("]\n");
			stringBuilder7.Append(ref handler);
		}
		stringBuilder.Append("路線 ");
		int num3 = 0;
		foreach (NetherFloor item2 in path)
		{
			if (num3++ >= 14)
			{
				stringBuilder.Append("…");
				break;
			}
			stringBuilder.Append(item2.IsTarget ? $"★{item2.Level}:{item2.Index} " : $"{item2.Level}:{item2.Index} ");
		}
		OverlayText = stringBuilder.ToString();
		if (!ConsoleEnabled)
		{
			return;
		}
		StringBuilder stringBuilder8 = new StringBuilder("[Nether] optimal route (max 強敵):\n");
		stringBuilder2 = stringBuilder8;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 4, stringBuilder2);
		handler.AppendLiteral("  current L");
		handler.AppendFormatted(start.Level);
		handler.AppendLiteral(" idx");
		handler.AppendFormatted(start.Index);
		handler.AppendLiteral(", strong_so_far=");
		handler.AppendFormatted(strongSoFar);
		handler.AppendLiteral(", erosion=");
		handler.AppendFormatted(erosion);
		handler.AppendLiteral("\n");
		stringBuilder9.Append(ref handler);
		stringBuilder2 = stringBuilder8;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder2);
		handler.AppendLiteral("  remaining target floors=");
		handler.AppendFormatted(num);
		handler.AppendLiteral("\n  ");
		stringBuilder10.Append(ref handler);
		foreach (NetherFloor item3 in path)
		{
			stringBuilder2 = stringBuilder8;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(5, 3, stringBuilder2);
			handler.AppendLiteral("L");
			handler.AppendFormatted(item3.Level);
			handler.AppendLiteral(":");
			handler.AppendFormatted(item3.Index);
			handler.AppendFormatted(item3.IsTarget ? ("[" + TypeName(item3.Type) + "]") : "");
			handler.AppendLiteral(" > ");
			stringBuilder11.Append(ref handler);
		}
		Plugin.LogBoth(stringBuilder8.ToString());
	}

	public static string TypeName(int t)
	{
		return t switch
		{
			1 => "戦闘", 
			2 => "ボス", 
			3 => "強敵", 
			_ => $"型{t}", 
		};
	}

	private static object Nav(object o, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (o is Dictionary<string, object> dictionary && dictionary.TryGetValue(key, out var value))
			{
				o = value;
				continue;
			}
			return null;
		}
		return o;
	}

	private static long AsLong(Dictionary<string, object> m, string k)
	{
		if (m != null && m.TryGetValue(k, out var value) && value is long)
		{
			return (long)value;
		}
		return 0L;
	}

	private static int IndexOf(byte[] hay, string needleStr)
	{
		byte[] bytes = Encoding.ASCII.GetBytes(needleStr);
		for (int i = 0; i <= hay.Length - bytes.Length; i++)
		{
			bool flag = true;
			for (int j = 0; j < bytes.Length; j++)
			{
				if (hay[i + j] != bytes[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return i;
			}
		}
		return -1;
	}

	public static bool HasErosionDownCode()
	{
		if (!HasActiveCode(30024L))
		{
			return HasActiveCode(130024L);
		}
		return true;
	}
}
