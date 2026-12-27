using System;
using UnityEngine;

namespace AbyssSniff.Reroll;

public static class RerollPanel
{
	public static bool Visible = true;

	private static readonly RerollToggles.Kind[] Rows = new RerollToggles.Kind[6]
	{
		RerollToggles.Kind.Master,
		RerollToggles.Kind.Nether,
		RerollToggles.Kind.Exploration,
		RerollToggles.Kind.Disaster,
		RerollToggles.Kind.CodePurpleFirst,
		RerollToggles.Kind.ForceChain
	};

	private const float MarginX = 8f;

	private const float MarginY = 8f;

	private const float W = 216f;

	private const float TitleH = 18f;

	private const float RowH = 22f;

	private const float Pad = 5f;

	private const float RowGap = 2f;

	private const float SecH = 17f;

	private const float ChipH = 20f;

	private const float ChipGap = 2f;

	private const float NoteH = 15f;

	private const float SecGap = 4f;

	private const int ChipCols = 4;

	private static readonly Color ColOn = new Color(0.13f, 0.55f, 0.25f, 0.95f);

	private static readonly Color ColOff = new Color(0.45f, 0.13f, 0.13f, 0.95f);

	private static readonly Color ColOnDim = new Color(0.13f, 0.55f, 0.25f, 0.35f);

	private static readonly Color ColOffDim = new Color(0.45f, 0.13f, 0.13f, 0.35f);

	private static readonly Color ColPanelBg = new Color(0f, 0f, 0f, 0.62f);

	private static readonly Color ColChipOn = new Color(0.16f, 0.42f, 0.68f, 0.95f);

	private static readonly Color ColChipOff = new Color(0.22f, 0.22f, 0.24f, 0.85f);

	private static readonly Color ColSecBg = new Color(0.1f, 0.1f, 0.12f, 0.8f);

	private static Texture2D _tex;

	private static GUIStyle _stTitle;

	private static GUIStyle _stName;

	private static GUIStyle _stState;

	private static GUIStyle _stHit;

	private static GUIStyle _stSec;

	private static GUIStyle _stChip;

	private static GUIStyle _stNote;

	private static bool _stylesReady;

	public static void Toggle()
	{
		Visible = !Visible;
		try
		{
			Plugin.WarnBoth("[Toggle] reroll 開關面板 " + (Visible ? "顯示" : "收合") + "（F6）");
		}
		catch
		{
		}
	}

	public static void OnGUI()
	{
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		//IL_017f: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0190: Unknown result type (might be due to invalid IL or missing references)
		//IL_0189: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0212: Unknown result type (might be due to invalid IL or missing references)
		//IL_0231: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			EnsureStyles();
			float num = (float)Screen.width - 216f - 8f;
			if (!Visible)
			{
				Rect val = new Rect((float)Screen.width - 44f - 8f, 8f, 44f, 18f);
				DrawRect(val, ColPanelBg);
				GUI.Label(val, "Reroll", _stState);
				if (GUI.Button(val, "", _stHit))
				{
					Toggle();
				}
				return;
			}
			int num2 = (ExplorationFilter.AllCats.Length + 2 + 4 - 1) / 4;
			float num3 = 21f + (ExplorationFilter.PanelOpen ? (46f + (float)num2 * 22f + 15f + 2f) : 0f);
			float num4 = 28f + (float)Rows.Length * 24f + num3;
			DrawRect(new Rect(num, 8f, 216f, num4), ColPanelBg);
			GUI.Label(new Rect(num + 5f, 12f, 206f, 18f), "自動化開關  F6", _stTitle);
			float num5 = 31f;
			float num6 = num + 5f;
			float num7 = 206f;
			bool master = RerollToggles.Master;
			RerollToggles.Kind[] rows = Rows;
			Rect val2 = default(Rect);
			foreach (RerollToggles.Kind kind in rows)
			{
				bool flag = RerollToggles.Get(kind);
				bool flag2 = !master && kind != RerollToggles.Kind.Master && kind != RerollToggles.Kind.CodePurpleFirst && kind != RerollToggles.Kind.ForceChain;
				((Rect)(ref val2))._002Ector(num6, num5, num7, 22f);
				DrawRect(val2, (!flag) ? (flag2 ? ColOffDim : ColOff) : (flag2 ? ColOnDim : ColOn));
				GUI.Label(new Rect(((Rect)(ref val2)).x + 6f, ((Rect)(ref val2)).y, ((Rect)(ref val2)).width - 46f, ((Rect)(ref val2)).height), RerollToggles.Label(kind), _stName);
				GUI.Label(new Rect(((Rect)(ref val2)).x + ((Rect)(ref val2)).width - 42f, ((Rect)(ref val2)).y, 36f, ((Rect)(ref val2)).height), flag ? "ON" : "OFF", _stState);
				if (GUI.Button(val2, "", _stHit))
				{
					RerollToggles.Toggle(kind);
				}
				num5 += 24f;
			}
			num5 += 4f;
			DrawExplorationFilter(num6, ref num5, num7);
		}
		catch
		{
		}
	}

	private static void DrawExplorationFilter(float x, ref float ry, float w)
	{
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Unknown result type (might be due to invalid IL or missing references)
		//IL_0188: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0207: Unknown result type (might be due to invalid IL or missing references)
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0327: Unknown result type (might be due to invalid IL or missing references)
		//IL_0367: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d0: Unknown result type (might be due to invalid IL or missing references)
		bool panelOpen = ExplorationFilter.PanelOpen;
		Rect val = default(Rect);
		((Rect)(ref val))._002Ector(x, ry, w, 17f);
		DrawRect(val, ColSecBg);
		GUI.Label(new Rect(((Rect)(ref val)).x + 4f, ((Rect)(ref val)).y, ((Rect)(ref val)).width - 8f, ((Rect)(ref val)).height), (panelOpen ? "▼ " : "▶ ") + "探索掉落篩選", _stSec);
		if (GUI.Button(val, "", _stHit))
		{
			ExplorationFilter.TogglePanel();
		}
		ry += 17f;
		if (!panelOpen)
		{
			return;
		}
		ry += 2f;
		float num = 46f;
		GUI.Label(new Rect(x + 2f, ry, num, 20f), "稀有度", _stSec);
		float num2 = (w - num - 2f) / 2f;
		DrawChip(new Rect(x + num, ry, num2, 20f), "≥3", ExplorationFilter.MinRarity <= 3, delegate
		{
			ExplorationFilter.SetMinRarity(3);
		});
		DrawChip(new Rect(x + num + num2 + 2f, ry, num2 - 2f, 20f), "≥4", ExplorationFilter.MinRarity >= 4, delegate
		{
			ExplorationFilter.SetMinRarity(4);
		});
		ry += 22f;
		GUI.Label(new Rect(x + 2f, ry, num, 20f), "ランク", _stSec);
		float num3 = (w - num - 4f) / 3f;
		DrawChip(new Rect(x + num, ry, num3, 20f), "不限", ExplorationFilter.MinRank <= 0, delegate
		{
			ExplorationFilter.SetMinRank(0);
		});
		DrawChip(new Rect(x + num + num3 + 2f, ry, num3, 20f), "≥4", ExplorationFilter.MinRank == 4, delegate
		{
			ExplorationFilter.SetMinRank(4);
		});
		DrawChip(new Rect(x + num + (num3 + 2f) * 2f, ry, num3 - 2f, 20f), "≥5", ExplorationFilter.MinRank >= 5, delegate
		{
			ExplorationFilter.SetMinRank(5);
		});
		ry += 22f;
		float cw = (w - 6f) / 4f;
		int num4 = 0;
		ExplorationFilter.Cat[] allCats = ExplorationFilter.AllCats;
		foreach (ExplorationFilter.Cat cat in allCats)
		{
			Rect r = ChipRect(x, ry, cw, num4);
			ExplorationFilter.Cat cat2 = cat;
			DrawChip(r, ExplorationFilter.Label(cat2), ExplorationFilter.IsOn(cat2), delegate
			{
				ExplorationFilter.ToggleType(cat2);
			});
			num4++;
		}
		DrawChip(ChipRect(x, ry, cw, num4), "衝擊銃", ExplorationFilter.HuntingRifleSelected, delegate
		{
			ExplorationFilter.ToggleHuntingRifle();
		});
		num4++;
		DrawChip(ChipRect(x, ry, cw, num4), "全部", !ExplorationFilter.AnyTargetSelected, delegate
		{
			ExplorationFilter.ClearTargets();
		});
		num4++;
		int num6 = (num4 + 4 - 1) / 4;
		ry += (float)num6 * 22f;
		GUI.Label(new Rect(x + 2f, ry, w - 4f, 15f), "稀有度≥" + ExplorationFilter.MinRarity + "\u3000" + ExplorationFilter.RankText() + "\u3000" + ExplorationFilter.TargetText(), _stNote);
		ry += 15f;
	}

	private static Rect ChipRect(float x, float ry, float cw, int i)
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		return new Rect(x + (float)(i % 4) * (cw + 2f), ry + (float)(i / 4) * 22f, cw, 20f);
	}

	private static void DrawChip(Rect r, string label, bool on, Action onClick)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		DrawRect(r, on ? ColChipOn : ColChipOff);
		GUI.Label(r, label, _stChip);
		if (GUI.Button(r, "", _stHit))
		{
			onClick();
		}
	}

	private static void DrawRect(Rect r, Color c)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		GUI.color = c;
		GUI.DrawTexture(r, (Texture)(object)_tex);
		GUI.color = Color.white;
	}

	private static void EnsureStyles()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Expected O, but got Unknown
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Expected O, but got Unknown
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Expected O, but got Unknown
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Expected O, but got Unknown
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0164: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0178: Expected O, but got Unknown
		//IL_0191: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a5: Expected O, but got Unknown
		if (!_stylesReady)
		{
			_tex = new Texture2D(1, 1, (TextureFormat)4, false);
			_tex.SetPixel(0, 0, Color.white);
			_tex.Apply();
			((Object)_tex).hideFlags = (HideFlags)61;
			_stTitle = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stTitle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
			_stName = new GUIStyle
			{
				fontSize = 13,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stName.normal.textColor = Color.white;
			_stState = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)5
			};
			_stState.normal.textColor = Color.white;
			_stSec = new GUIStyle
			{
				fontSize = 11,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stSec.normal.textColor = new Color(0.8f, 0.86f, 0.95f);
			_stChip = new GUIStyle
			{
				fontSize = 11,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)4
			};
			_stChip.normal.textColor = Color.white;
			_stNote = new GUIStyle
			{
				fontSize = 10,
				alignment = (TextAnchor)3
			};
			_stNote.normal.textColor = new Color(0.72f, 0.78f, 0.86f);
			_stHit = new GUIStyle();
			_stylesReady = true;
		}
	}
}
