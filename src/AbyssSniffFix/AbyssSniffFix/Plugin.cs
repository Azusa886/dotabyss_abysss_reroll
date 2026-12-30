using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace AbyssSniffFix;

[BepInPlugin("AbyssSniffFix", "AbyssSniffFix", "1.3.11")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource L;
    private static bool _hooked;
    private static bool _scanHooked;
    private static long _nextClickTicks;
    private static bool _settleCounted;
    private static long _lastSettleProbeLog;
    private static int _runLimit;
    private static string _runLimitInput = "0";
    private static bool _panelHooked;
    private static bool _run1Counted;
    private static long _lastRunBlockLog;

    public override void Load()
    {
        L = Log;
        try
        {
            var asm = FindAsm();
            if (asm != null) Hook(asm);
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            LoadRunState();
            L.LogInfo("[AbyssSniffFix] loaded");
        }
        catch (Exception ex)
        {
            L.LogError("[AbyssSniffFix] Load failed: " + ex);
        }
    }

    private static Assembly FindAsm()
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            try { if (a.GetName().Name == "AbyssSniff") return a; } catch { }
        }
        return null;
    }

    private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (args.LoadedAssembly.GetName().Name == "AbyssSniff") Hook(args.LoadedAssembly);
        }
        catch (Exception ex) { L?.LogError("[AbyssSniffFix] AssemblyLoad: " + ex); }
    }

    private static void Hook(Assembly asm)
    {
        var t = asm.GetType("AbyssSniff.Reroll.NetherBuffPicker");
        if (t != null && !_hooked)
        {
            var target = t.GetMethod("LoadCatalog", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (target != null)
            {
                var hm = new Harmony("AbyssSniffFix.translations");
                hm.Patch(target, postfix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(AfterLoadCatalog), BindingFlags.Public | BindingFlags.Static)));
                _hooked = true;
                L?.LogInfo("[AbyssSniffFix] LoadCatalog postfix installed");
            }
        }
        if (!_scanHooked)
        {
            var ap = asm.GetType("AbyssSniff.Reroll.AutoPlayer");
            if (ap != null)
            {
                var scan = ap.GetMethod("Scan", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (scan != null)
                {
                    var hm2 = new Harmony("AbyssSniffFix.netherentry");
                    hm2.Patch(scan, postfix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(AfterScan), BindingFlags.Public | BindingFlags.Static)));
                    _scanHooked = true;
                    L?.LogInfo("[AbyssSniffFix] AutoPlayer.Scan postfix installed (nether entry auto-click)");
                }
            }
        }
        if (!_panelHooked)
        {
            var rp = asm.GetType("AbyssSniff.Reroll.RerollPanel");
            if (rp != null)
            {
                var ongui = rp.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (ongui != null)
                {
                    var hm3 = new Harmony("AbyssSniffFix.runpanel");
                    hm3.Patch(ongui, postfix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(AfterPanelGUI), BindingFlags.Public | BindingFlags.Static)));
                    _panelHooked = true;
                    L?.LogInfo("[AbyssSniffFix] RerollPanel.OnGUI postfix installed (run limit input)");
                }
            }
        }
        AfterLoadCatalog();
    }

    private static string RunStateDir()
    {
        return Path.Combine(Paths.PluginPath, "AbyssSniff", "data");
    }

    private static void LoadRunState()
    {
        try
        {
            string dir = RunStateDir();
            string lp = Path.Combine(dir, "run_limit.txt");
            if (File.Exists(lp)) { int v; if (int.TryParse(File.ReadAllText(lp).Trim(), out v) && v >= 0) _runLimit = v; }
            _runLimitInput = _runLimit.ToString();
            SaveRunState(); // 重置后立即写回文件，保持显示/存档一致
        }
        catch { }
    }

    private static void SaveRunState()
    {
        try
        {
            string dir = RunStateDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "run_limit.txt"), _runLimit.ToString());
        }
        catch { }
    }

    // 控制面板（RerollPanel）追加「深淵刷取次數」输入框
    public static void AfterPanelGUI()
    {
        try
        {
            var asm = FindAsm(); if (asm == null) return;
            var rp = asm.GetType("AbyssSniff.Reroll.RerollPanel");
            if (rp == null) return;
            var visField = rp.GetField("Visible", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            bool visible = visField == null || (bool)visField.GetValue(null);
            if (!visible) return;
            float x = Screen.width - 216f - 8f;
            float y = 8f + 28f + 6 * 24f;
            var ef = asm.GetType("AbyssSniff.Reroll.ExplorationFilter");
            if (ef != null)
            {
                var po = ef.GetProperty("PanelOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                bool open = po != null && (bool)po.GetValue(null);
                int cats = 0;
                var ac = ef.GetProperty("AllCats", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (ac != null) { var arr = ac.GetValue(null) as Array; if (arr != null) cats = arr.Length; }
                int rowsCat = (cats + 2 + 4 - 1) / 4;
                float ex = open ? (46f + rowsCat * 22f + 15f + 2f) : 0f;
                y += 21f + ex;
            }
            y += 4f;
            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            GUI.DrawTexture(new Rect(x, y, 216f, 24f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var lbl = GUI.skin.label;
            var btn = GUI.skin.button;
            int oldLblSize = lbl.fontSize; var oldLblStyle = lbl.fontStyle; var oldLblColor = lbl.normal.textColor;
            int oldBtnSize = btn.fontSize; var oldBtnStyle = btn.fontStyle; var oldBtnColor = btn.normal.textColor;
            try
            {
                lbl.fontSize = 15; lbl.fontStyle = FontStyle.Bold; lbl.normal.textColor = Color.white;
                btn.fontSize = 15; btn.fontStyle = FontStyle.Bold; btn.normal.textColor = Color.white;
                GUI.Label(new Rect(x + 4f, y + 2f, 95f, 20f), "深淵刷取次數");
                if (GUI.Button(new Rect(x + 100f, y + 1f, 22f, 20f), "-"))
                {
                    if (_runLimit > 0) { _runLimit--; SaveRunState(); }
                }
                GUI.Label(new Rect(x + 124f, y + 2f, 26f, 20f), _runLimit.ToString());
                if (GUI.Button(new Rect(x + 152f, y + 1f, 22f, 20f), "+"))
                {
                    if (_runLimit < 999) { _runLimit++; SaveRunState(); }
                }
            }
            finally
            {
                lbl.fontSize = oldLblSize; lbl.fontStyle = oldLblStyle; lbl.normal.textColor = oldLblColor;
                btn.fontSize = oldBtnSize; btn.fontStyle = oldBtnStyle; btn.normal.textColor = oldBtnColor;
            }
        }
        catch { }
    }

    // 进入深渊交互界面（深淵TOP / 難易度選択 / 編成）后自动点下一步：
    //   編成画面: 出撃
    //   難易度選択: 确定/確定（仅当屏幕出现「難易度」文本）
    //   深淵TOP: 消費/消耗（Button_Start）
    public static void AfterScan()
    {
        try
        {
            long now = DateTime.UtcNow.Ticks;
            if (now < _nextClickTicks) return;
            var asm = FindAsm();
            if (asm == null) return;
            var ap = asm.GetType("AbyssSniff.Reroll.AutoPlayer");
            if (ap == null) return;
            var find = ap.GetMethod("FindButtonByLabelExact", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (find == null) return;

            // 探索報酬 / 深淵結算画面2：统计带回的道具一次，并点「下一步」离开结算
            object nextBtn = find.Invoke(null, new object[] { "下一步" });
            if (nextBtn == null) nextBtn = find.Invoke(null, new object[] { "次へ" });
            if (nextBtn != null)
            {
                if (!_settleCounted)
                {
                    if (DoSettlementStats()) _settleCounted = true;
                }
                if (ClickButton(nextBtn))
                {
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 3000;
                    L?.LogInfo("[AbyssSniffFix] abyss result: clicked '下一步'");
                }
                return;
            }
            _settleCounted = false;

            // 结算演出/報酬画面：全屏触摸区「确认后继续」/「確認して次へ」（AbyssMod 翻译后 AutoPlayer 的中心点击目标匹配不到）
            // 注意：放在「下一步」之后——画面2 同时有 FullScreenTouchArea 与 下一步，必须优先处理 下一步 才不会卡住
            object contTouch = find.Invoke(null, new object[] { "确认后继续" });
            if (contTouch == null) contTouch = find.Invoke(null, new object[] { "確認して次へ" });
            if (contTouch != null)
            {
                // 进入结算画面1 → 深淵刷取次數 -1 并立即保存/刷新面板显示
                if (!_run1Counted)
                {
                    _run1Counted = true;
                    if (_runLimit > 0) _runLimit--;
                    SaveRunState();
                    L?.LogInfo("[AbyssSniffFix] entered settlement screen 1 — 深淵刷取次數 remaining=" + _runLimit);
                }
                if (ClickButton(contTouch))
                {
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 3000;
                    L?.LogInfo("[AbyssSniffFix] abyss result: clicked '确认后继续'");
                }
                return;
            }
            _run1Counted = false;

            // 出撃確認ダイアログ（決定/OK）或其它 OK 弹窗在屏幕上时交给 AutoPlayer 原逻辑
            if (find.Invoke(null, new object[] { "決定" }) != null) return;
            if (find.Invoke(null, new object[] { "OK" }) != null) return;

            // 出撃後の二次確認：階層スキップチケット使用確認（スキップ/レアスキップ/行わない）
            // → 点「行わない」（不使用跳层券，正常从当前层开始）
            object noBtn = find.Invoke(null, new object[] { "行わない" });
            if (noBtn != null)
            {
                if (ClickButton(noBtn))
                {
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 3000;
                    L?.LogInfo("[AbyssSniffFix] abyss entry auto-click: '行わない' (skip-ticket popup)");
                }
                return;
            }

            // 三次確認：出撃確認ダイアログ（挑む/キャンセル）→ 点「挑む」
            object takeBtn = find.Invoke(null, new object[] { "挑む" });
            if (takeBtn != null)
            {
                if (ClickButton(takeBtn))
                {
                    // 挑む 之后游戏会发 /api/nether/start，等它完成并切到地图，期间别重复点
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 5000;
                    L?.LogInfo("[AbyssSniffFix] abyss entry auto-click: '挑む'");
                }
                return;
            }

            // 檢查點第三次確認：拠点に送るアイテム選択 → 点「送らない」（不送道具，继续推进）
            object noSend = find.Invoke(null, new object[] { "送らない" });
            if (noSend != null)
            {
                if (ClickButton(noSend))
                {
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 5000;
                    L?.LogInfo("[AbyssSniffFix] abyss entry auto-click: '送らない' (checkpoint item-send)");
                }
                return;
            }

            // 檢查點界面（每 10 層）：点「続行する」继续推进（随后会弹跳层券确认 → 行わない）
            object contBtn = find.Invoke(null, new object[] { "続行する" });
            if (contBtn != null)
            {
                if (ClickButton(contBtn))
                {
                    _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 5000;
                    L?.LogInfo("[AbyssSniffFix] abyss entry auto-click: '続行する' (checkpoint)");
                }
                return;
            }

            // 已在深渊地图内（有 撤退 / 返回当前位置 按钮）→ 不要再点背后的 消耗/消費/出撃
            if (find.Invoke(null, new object[] { "撤退" }) != null) return;
            if (find.Invoke(null, new object[] { "返回当前位置" }) != null) return;

            object b = find.Invoke(null, new object[] { "出撃" });
            string label = b != null ? "出撃" : null;
            if (b == null)
            {
                bool isDifficulty = false;
                var sht = ap.GetMethod("ScreenHasText", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                if (sht != null)
                {
                    try { isDifficulty = (bool)sht.Invoke(null, new object[] { new string[] { "難易度" } }); }
                    catch { isDifficulty = false; }
                }
                if (isDifficulty)
                {
                    // 普通深渊开始前先等主插件把「右侧最大楼层」选好，再点 确定/確定
                    if (HoldFloorConfirm()) return;
                    b = find.Invoke(null, new object[] { "确定" });
                    if (b != null) label = "确定";
                    if (b == null)
                    {
                        b = find.Invoke(null, new object[] { "確定" });
                        if (b != null) label = "確定";
                    }
                }
            }
            if (b == null)
            {
                b = find.Invoke(null, new object[] { "消費" });
                if (b != null) label = "消費";
                if (b == null)
                {
                    b = find.Invoke(null, new object[] { "消耗" });
                    if (b != null) label = "消耗";
                }
            }
            if (b == null) return;

            if (label == "消費" || label == "消耗")
            {
                if (_runLimit <= 0)
                {
                    long nowT = DateTime.UtcNow.Ticks;
                    if (nowT - _lastRunBlockLog > TimeSpan.TicksPerSecond * 10)
                    {
                        _lastRunBlockLog = nowT;
                        L?.LogInfo("[AbyssSniffFix] 深淵刷取次數 remaining=0 — skip entering abyss");
                    }
                    return;
                }
            }

            if (ClickButton(b))
            {
                _nextClickTicks = now + TimeSpan.TicksPerMillisecond * 5000;
                L?.LogInfo("[AbyssSniffFix] abyss entry auto-click: '" + label + "'");
            }
        }
        catch (Exception ex)
        {
            L?.LogWarning("[AbyssSniffFix] AfterScan: " + ex.Message);
        }
    }

    private static bool HoldFloorConfirm()
    {
        try
        {
            var asm = FindAsm();
            if (asm == null) return false;
            var t = asm.GetType("AbyssSniff.Reroll.NetherFloorAutoSelector");
            if (t == null) return false;
            var m = t.GetMethod("ShouldHoldConfirm", BindingFlags.Public | BindingFlags.Static);
            if (m == null) return false;
            return (bool)m.Invoke(null, null);
        }
        catch { return false; }
    }

    private static bool ClickButton(object b)
    {
        var prop = b.GetType().GetProperty("onClick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop == null) return false;
        var ev = prop.GetValue(b);
        if (ev == null) return false;
        var inv = ev.GetType().GetMethod("Invoke", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
        if (inv == null) inv = ev.GetType().GetMethod("Invoke");
        if (inv == null) return false;
        inv.Invoke(ev, null);
        return true;
    }

    private static Type FindLoadedType(string fullName)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            try { var ty = a.GetType(fullName, false); if (ty != null) return ty; } catch { }
        }
        return null;
    }

    private static object GetMember(object obj, string name)
    {
        if (obj == null) return null;
        try
        {
            var ty = obj.GetType();
            var pr = ty.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (pr != null) return pr.GetValue(obj);
            var fi = ty.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null) return fi.GetValue(obj);
        }
        catch { }
        return null;
    }

    // 读取 NetherResultViewModel.RewardThumbnailModels 统计 金色/红色 × 5阶/6阶 数量，写入 游戏根目录\深渊结算统计.txt
    private static bool DoSettlementStats()
    {
        try
        {
            var asm = FindAsm();
            if (asm == null) return false;
            var subType = FindLoadedType("Project.NetherTop.Result.SubViewController");
            if (subType == null) return false;
            var hp = asm.GetType("AbyssSniff.Patches.HookProfiler");
            MethodInfo sweep = null;
            if (hp != null)
            {
                foreach (var m in hp.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    if (m.Name == "Sweep") { sweep = m; break; }
                }
            }
            if (sweep == null) return false;
            var il2TypeCls = FindLoadedType("Il2CppInterop.Runtime.Il2CppType");
            MethodInfo ofGeneric = null;
            if (il2TypeCls != null)
            {
                foreach (var m in il2TypeCls.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name != "Of") continue;
                    if (m.IsGenericMethodDefinition && m.GetParameters().Length == 0) ofGeneric = m;
                }
            }
            if (ofGeneric == null) return false;
            object iType = ofGeneric.MakeGenericMethod(subType).Invoke(null, null);
            if (iType == null) return false;
            object arr = sweep.Invoke(null, new object[] { iType });
            if (arr == null) return false;
            object vm = null;
            int nSub = 0;
            string firstType = "-";
            var en = arr as IEnumerable;
            if (en != null)
            {
                foreach (var svc in en)
                {
                    if (svc == null) continue;
                    if (nSub == 0) { try { firstType = svc.GetType().FullName; } catch { } }
                    nSub++;
                    object casted = svc;
                    try
                    {
                        var tc = svc.GetType().GetMethod("TryCast", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (tc != null && tc.IsGenericMethodDefinition)
                        {
                            casted = tc.MakeGenericMethod(subType).Invoke(svc, null);
                        }
                    }
                    catch { }
                    if (casted == null) continue;
                    vm = GetMember(casted, "_netherResultViewModel");
                    if (vm != null) break;
                }
            }
            if (vm == null)
            {
                long nowP = DateTime.UtcNow.Ticks;
                if (nowP - _lastSettleProbeLog > TimeSpan.TicksPerSecond * 5)
                {
                    _lastSettleProbeLog = nowP;
                    L?.LogInfo("[AbyssSniffFix] settlement probe: subvc=" + nSub + " firstType=" + firstType + " vm=false");
                }
                return false;
            }
            object models = GetMember(vm, "RewardThumbnailModels");
            if (models == null) { L?.LogWarning("[AbyssSniffFix] settlement: RewardThumbnailModels null"); return false; }
            int gold5 = 0, red5 = 0, gold6 = 0, red6 = 0, total = 0;
            var detail = new StringBuilder();
            var menum = models as IEnumerable;
            if (menum != null)
            {
                foreach (var m in menum)
                {
                    if (m == null) continue;
                    total++;
                    var cm = GetMember(m, "ContentModel");
                    if (cm == null) { detail.Append("?"); continue; }
                    int rarity = -1;
                    var rv = GetMember(cm, "ContentRarity");
                    if (rv != null) { try { rarity = Convert.ToInt32(rv); } catch { } }
                    int rank = -1;
                    var eq = GetMember(cm, "EquipmentModel");
                    if (eq != null)
                    {
                        var rk = GetMember(eq, "Rank");
                        if (rk != null) { try { rank = Convert.ToInt32(rk); } catch { } }
                    }
                    int bagRarity = -1;
                    var sn = GetMember(m, "SourceNetherItemRarity");
                    if (sn != null)
                    {
                        try
                        {
                            var ptrProp = sn.GetType().GetProperty("Pointer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            if (ptrProp != null)
                            {
                                IntPtr objPtr = (IntPtr)ptrProp.GetValue(sn);
                                if (objPtr != IntPtr.Zero)
                                {
                                    var il2cpp = FindLoadedType("Il2CppInterop.Runtime.IL2CPP");
                                    var unbox = il2cpp == null ? null : il2cpp.GetMethod("il2cpp_object_unbox", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                                    if (unbox != null)
                                    {
                                        IntPtr data = (IntPtr)unbox.Invoke(null, new object[] { objPtr });
                                        if (data != IntPtr.Zero)
                                        {
                                            byte[] buf = new byte[16];
                                            Marshal.Copy(data, buf, 0, 16);
                                            bool has = buf[0] != 0;
                                            if (has)
                                            {
                                                int v = BitConverter.ToInt32(buf, 4);
                                                if (v < 0 || v > 5) { int v8 = BitConverter.ToInt32(buf, 8); if (v8 >= 0 && v8 <= 5) v = v8; }
                                                if (v < 0 || v > 5) { int v0 = BitConverter.ToInt32(buf, 0); if (v0 >= 0 && v0 <= 5) v = v0; }
                                                if (v >= 0 && v <= 5) bagRarity = v;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                    detail.Append(rarity + ":" + rank + "bag" + bagRarity + " ");
                    bool gold = rarity == 3;
                    bool red = rarity == 4;
                    if (gold && rank == 5) gold5++;
                    else if (red && rank == 5) red5++;
                    else if (gold && rank == 6) gold6++;
                    else if (red && rank == 6) red6++;
                }
            }
            L?.LogInfo("[AbyssSniffFix] settlement items total=" + total + " detail=[" + detail.ToString().Trim() + "]");
            string path = Path.Combine(Paths.PluginPath, "abyss.txt");
            var sb = new StringBuilder();
            if (!File.Exists(path) || new FileInfo(path).Length == 0) sb.AppendLine("深渊通过时间--金色 5阶数量  红色 5阶数量  金色 6阶数量  红色 6阶数量");
            sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "--" + gold5 + "  " + red5 + "  " + gold6 + "  " + red6);
            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
            L?.LogInfo("[AbyssSniffFix] settlement stats: 金5=" + gold5 + " 红5=" + red5 + " 金6=" + gold6 + " 红6=" + red6 + " -> " + path);
            SaveRunState();
            L?.LogInfo("[AbyssSniffFix] settlement stats done — 深淵刷取次數 remaining=" + _runLimit);
            return true;
        }
        catch (Exception ex)
        {
            L?.LogWarning("[AbyssSniffFix] settlement stats error: " + ex.Message);
            return false;
        }
    }

    public static void AfterLoadCatalog()
    {
        try
        {
            var asm = FindAsm();
            if (asm == null) return;
            var t = asm.GetType("AbyssSniff.Reroll.NetherBuffPicker");
            if (t == null) return;
            var catField = t.GetField("_catByName", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var infoField = t.GetField("_infoByName", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var catDict = catField == null ? null : catField.GetValue(null) as IDictionary;
            var infoDict = infoField == null ? null : infoField.GetValue(null) as IDictionary;
            if (catDict == null || infoDict == null) return;
            int added = 0;
            foreach (var dir in TranslationDirs())
            {
                if (!Directory.Exists(dir)) continue;
                string[] files;
                try { files = Directory.GetFiles(dir, "zh_*.json"); }
                catch { continue; }
                foreach (var path in files)
                {
                    try { added += ApplyFile(path, catDict, infoDict); }
                    catch (Exception ex) { L?.LogWarning("[AbyssSniffFix] skip " + Path.GetFileName(path) + ": " + ex.Message); }
                }
            }
            L?.LogInfo("[AbyssSniffFix] translated name aliases added: " + added);
        }
        catch (Exception ex) { L?.LogError("[AbyssSniffFix] aliases failed: " + ex); }
    }

    private static IEnumerable<string> TranslationDirs()
    {
        var roots = new List<string>();
        try { if (!string.IsNullOrEmpty(Paths.PluginPath)) roots.Add(Paths.PluginPath); } catch { }
        try
        {
            var asm = FindAsm();
            if (asm != null && !string.IsNullOrEmpty(asm.Location))
            {
                var p = Path.GetDirectoryName(Path.GetDirectoryName(asm.Location));
                if (!string.IsNullOrEmpty(p) && !roots.Contains(p)) roots.Add(p);
            }
        }
        catch { }
        foreach (var root in roots)
        {
            yield return Path.Combine(root, "AbyssMod", "cache", "translations", "static");
            yield return Path.Combine(root, "AbyssMod", "cache", "translations", "names");
        }
    }

    private static int ApplyFile(string path, IDictionary catDict, IDictionary infoDict)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return 0;
        if (!doc.RootElement.TryGetProperty("m_nether_codes", out var codes)) return 0;
        if (!codes.TryGetProperty("name", out var names) || names.ValueKind != JsonValueKind.Object) return 0;
        int added = 0;
        foreach (var kv in names.EnumerateObject())
        {
            string jp = kv.Name?.Trim();
            string cn = kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString()?.Trim() : null;
            if (string.IsNullOrEmpty(jp) || string.IsNullOrEmpty(cn)) continue;
            if (catDict.Contains(jp))
            {
                if (!catDict.Contains(cn)) { catDict[cn] = catDict[jp]; added++; }
            }
            if (infoDict.Contains(jp) && !infoDict.Contains(cn)) infoDict[cn] = infoDict[jp];
        }
        return added;
    }
}
