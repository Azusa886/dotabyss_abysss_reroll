using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AbyssSniffFix;

[BepInPlugin("AbyssSniffFix", "AbyssSniffFix", "1.0.0")]
public class Plugin : BasePlugin
{
	[CompilerGenerated]
	private static class _003C_003EO
	{
		public static AssemblyLoadEventHandler _003C0_003E__OnAssemblyLoad;
	}

	[CompilerGenerated]
	private sealed class _003CTranslationDirs_003Ed__7 : System.Collections.Generic.IEnumerable<string>, System.Collections.IEnumerable, System.Collections.Generic.IEnumerator<string>, System.IDisposable, System.Collections.IEnumerator
	{
		private int _003C_003E1__state;

		private string _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private List<string> _003Croots_003E5__1;

		private Assembly _003Casm_003E5__2;

		private string _003Cp_003E5__3;

		private Enumerator<string> _003C_003Es__4;

		private string _003Croot_003E5__5;

		string System.Collections.Generic.IEnumerator<string>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object System.Collections.IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CTranslationDirs_003Ed__7(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void System.IDisposable.Dispose()
		{
			//IL_003d: Unknown result type (might be due to invalid IL or missing references)
			int num = _003C_003E1__state;
			if (num == -3 || (uint)(num - 1) <= 1u)
			{
				try
				{
				}
				finally
				{
					_003C_003Em__Finally1();
				}
			}
			_003Croots_003E5__1 = null;
			_003Casm_003E5__2 = null;
			_003Cp_003E5__3 = null;
			_003C_003Es__4 = default(Enumerator<string>);
			_003Croot_003E5__5 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			//IL_0118: Unknown result type (might be due to invalid IL or missing references)
			//IL_011d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0203: Unknown result type (might be due to invalid IL or missing references)
			try
			{
				switch (_003C_003E1__state)
				{
				default:
					return false;
				case 0:
					_003C_003E1__state = -1;
					_003Croots_003E5__1 = new List<string>();
					try
					{
						if (!string.IsNullOrEmpty(Paths.PluginPath))
						{
							_003Croots_003E5__1.Add(Paths.PluginPath);
						}
					}
					catch
					{
					}
					try
					{
						_003Casm_003E5__2 = FindAsm();
						if (_003Casm_003E5__2 != (Assembly)null && !string.IsNullOrEmpty(_003Casm_003E5__2.Location))
						{
							_003Cp_003E5__3 = Path.GetDirectoryName(Path.GetDirectoryName(_003Casm_003E5__2.Location));
							if (!string.IsNullOrEmpty(_003Cp_003E5__3) && !_003Croots_003E5__1.Contains(_003Cp_003E5__3))
							{
								_003Croots_003E5__1.Add(_003Cp_003E5__3);
							}
							_003Cp_003E5__3 = null;
						}
						_003Casm_003E5__2 = null;
					}
					catch
					{
					}
					_003C_003Es__4 = _003Croots_003E5__1.GetEnumerator();
					_003C_003E1__state = -3;
					break;
				case 1:
					_003C_003E1__state = -3;
					_003C_003E2__current = Path.Combine(new string[5] { _003Croot_003E5__5, "AbyssMod", "cache", "translations", "names" });
					_003C_003E1__state = 2;
					return true;
				case 2:
					_003C_003E1__state = -3;
					_003Croot_003E5__5 = null;
					break;
				}
				if (_003C_003Es__4.MoveNext())
				{
					_003Croot_003E5__5 = _003C_003Es__4.Current;
					_003C_003E2__current = Path.Combine(new string[5] { _003Croot_003E5__5, "AbyssMod", "cache", "translations", "static" });
					_003C_003E1__state = 1;
					return true;
				}
				_003C_003Em__Finally1();
				_003C_003Es__4 = default(Enumerator<string>);
				return false;
			}
			catch
			{
				//try-fault
				((System.IDisposable)this).Dispose();
				throw;
			}
		}

		bool System.Collections.IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		private void _003C_003Em__Finally1()
		{
			_003C_003E1__state = -1;
			((System.IDisposable)_003C_003Es__4/*cast due to .constrained prefix*/).Dispose();
		}

		[DebuggerHidden]
		void System.Collections.IEnumerator.Reset()
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		System.Collections.Generic.IEnumerator<string> System.Collections.Generic.IEnumerable<string>.GetEnumerator()
		{
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				return this;
			}
			return new _003CTranslationDirs_003Ed__7(0);
		}

		[DebuggerHidden]
		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
		{
			return (System.Collections.IEnumerator)((System.Collections.Generic.IEnumerable<string>)this).GetEnumerator();
		}
	}

	internal static ManualLogSource L;

	private static bool _hooked;

	public override void Load()
	{
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Expected O, but got Unknown
		L = ((BasePlugin)this).Log;
		try
		{
			Assembly val = FindAsm();
			if (val != (Assembly)null)
			{
				Hook(val);
			}
			AppDomain currentDomain = AppDomain.CurrentDomain;
			object obj = _003C_003EO._003C0_003E__OnAssemblyLoad;
			if (obj == null)
			{
				AssemblyLoadEventHandler val2 = OnAssemblyLoad;
				_003C_003EO._003C0_003E__OnAssemblyLoad = val2;
				obj = (object)val2;
			}
			currentDomain.AssemblyLoad += (AssemblyLoadEventHandler)obj;
			L.LogInfo((object)"[AbyssSniffFix] loaded");
		}
		catch (System.Exception ex)
		{
			L.LogError((object)("[AbyssSniffFix] Load failed: " + (object)ex));
		}
	}

	private static Assembly FindAsm()
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly val in assemblies)
		{
			try
			{
				if (val.GetName().Name == "AbyssSniff")
				{
					return val;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
	{
		try
		{
			if (args.LoadedAssembly.GetName().Name == "AbyssSniff")
			{
				Hook(args.LoadedAssembly);
			}
		}
		catch (System.Exception ex)
		{
			ManualLogSource l = L;
			if (l != null)
			{
				l.LogError((object)("[AbyssSniffFix] AssemblyLoad: " + (object)ex));
			}
		}
	}

	private static void Hook(Assembly asm)
	{
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Expected O, but got Unknown
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected O, but got Unknown
		System.Type type = asm.GetType("AbyssSniff.Reroll.NetherBuffPicker");
		if (type == (System.Type)null)
		{
			return;
		}
		if (!_hooked)
		{
			MethodInfo method = type.GetMethod("LoadCatalog", (BindingFlags)56);
			if (method != (MethodInfo)null)
			{
				Harmony val = new Harmony("AbyssSniffFix.translations");
				val.Patch((MethodBase)(object)method, (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin).GetMethod("AfterLoadCatalog", (BindingFlags)24)), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_hooked = true;
				ManualLogSource l = L;
				if (l != null)
				{
					l.LogInfo((object)"[AbyssSniffFix] LoadCatalog postfix installed");
				}
			}
		}
		AfterLoadCatalog();
	}

	public static void AfterLoadCatalog()
	{
		try
		{
			Assembly val = FindAsm();
			if (val == (Assembly)null)
			{
				return;
			}
			System.Type type = val.GetType("AbyssSniff.Reroll.NetherBuffPicker");
			if (type == (System.Type)null)
			{
				return;
			}
			FieldInfo field = type.GetField("_catByName", (BindingFlags)56);
			FieldInfo field2 = type.GetField("_infoByName", (BindingFlags)56);
			IDictionary val2 = (IDictionary)((field == (FieldInfo)null) ? null : /*isinst with value type is only supported in some contexts*/);
			IDictionary val3 = (IDictionary)((field2 == (FieldInfo)null) ? null : /*isinst with value type is only supported in some contexts*/);
			if (val2 == null || val3 == null)
			{
				return;
			}
			int num = 0;
			System.Collections.Generic.IEnumerator<string> enumerator = TranslationDirs().GetEnumerator();
			try
			{
				while (((System.Collections.IEnumerator)enumerator).MoveNext())
				{
					string current = enumerator.Current;
					if (!Directory.Exists(current))
					{
						continue;
					}
					string[] files;
					try
					{
						files = Directory.GetFiles(current, "zh_*.json");
					}
					catch
					{
						continue;
					}
					string[] array = files;
					foreach (string text in array)
					{
						try
						{
							num += ApplyFile(text, val2, val3);
						}
						catch (System.Exception ex)
						{
							ManualLogSource l = L;
							if (l != null)
							{
								l.LogWarning((object)("[AbyssSniffFix] skip " + Path.GetFileName(text) + ": " + ex.Message));
							}
						}
					}
				}
			}
			finally
			{
				((System.IDisposable)enumerator)?.Dispose();
			}
			ManualLogSource l2 = L;
			if (l2 != null)
			{
				l2.LogInfo((object)("[AbyssSniffFix] translated name aliases added: " + num));
			}
		}
		catch (System.Exception ex2)
		{
			ManualLogSource l3 = L;
			if (l3 != null)
			{
				l3.LogError((object)("[AbyssSniffFix] aliases failed: " + (object)ex2));
			}
		}
	}

	[IteratorStateMachine(typeof(_003CTranslationDirs_003Ed__7))]
	private static System.Collections.Generic.IEnumerable<string> TranslationDirs()
	{
		List<string> roots = new List<string>();
		try
		{
			if (!string.IsNullOrEmpty(Paths.PluginPath))
			{
				roots.Add(Paths.PluginPath);
			}
		}
		catch
		{
		}
		try
		{
			Assembly asm = FindAsm();
			if (asm != (Assembly)null && !string.IsNullOrEmpty(asm.Location))
			{
				string p = Path.GetDirectoryName(Path.GetDirectoryName(asm.Location));
				if (!string.IsNullOrEmpty(p) && !roots.Contains(p))
				{
					roots.Add(p);
				}
			}
		}
		catch
		{
		}
		Enumerator<string> enumerator = roots.GetEnumerator();
		try
		{
			while (enumerator.MoveNext())
			{
				string root = enumerator.Current;
				yield return Path.Combine(new string[5] { root, "AbyssMod", "cache", "translations", "static" });
				yield return Path.Combine(new string[5] { root, "AbyssMod", "cache", "translations", "names" });
			}
		}
		finally
		{
			((System.IDisposable)enumerator/*cast due to .constrained prefix*/).Dispose();
		}
	}

	private unsafe static int ApplyFile(string path, IDictionary catDict, IDictionary infoDict)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Invalid comparison between Unknown and I4
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Invalid comparison between Unknown and I4
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Invalid comparison between Unknown and I4
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Unknown result type (might be due to invalid IL or missing references)
		JsonDocument val = JsonDocument.Parse(ReadOnlyMemory<byte>.op_Implicit(File.ReadAllBytes(path)), default(JsonDocumentOptions));
		try
		{
			JsonElement val2 = val.RootElement;
			if ((int)((JsonElement)(ref val2)).ValueKind != 1)
			{
				return 0;
			}
			val2 = val.RootElement;
			JsonElement val3 = default(JsonElement);
			if (!((JsonElement)(ref val2)).TryGetProperty("m_nether_codes", ref val3))
			{
				return 0;
			}
			JsonElement val4 = default(JsonElement);
			if (!((JsonElement)(ref val3)).TryGetProperty("name", ref val4) || (int)((JsonElement)(ref val4)).ValueKind != 1)
			{
				return 0;
			}
			int num = 0;
			ObjectEnumerator val5 = ((JsonElement)(ref val4)).EnumerateObject();
			ObjectEnumerator enumerator = ((ObjectEnumerator)(ref val5)).GetEnumerator();
			try
			{
				while (((ObjectEnumerator)(ref enumerator)).MoveNext())
				{
					JsonProperty current = ((ObjectEnumerator)(ref enumerator)).Current;
					string text = ((JsonProperty)(ref current)).Name?.Trim();
					val2 = ((JsonProperty)(ref current)).Value;
					object obj;
					if ((int)((JsonElement)(ref val2)).ValueKind != 3)
					{
						obj = null;
					}
					else
					{
						val2 = ((JsonProperty)(ref current)).Value;
						obj = ((JsonElement)(ref val2)).GetString()?.Trim();
					}
					string text2 = (string)obj;
					if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(text2))
					{
						if (catDict.Contains((object)text) && !catDict.Contains((object)text2))
						{
							catDict[(object)text2] = catDict[(object)text];
							num++;
						}
						if (infoDict.Contains((object)text) && !infoDict.Contains((object)text2))
						{
							infoDict[(object)text2] = infoDict[(object)text];
						}
					}
				}
			}
			finally
			{
				((System.IDisposable)(*(ObjectEnumerator*)(&enumerator))/*cast due to .constrained prefix*/).Dispose();
			}
			return num;
		}
		finally
		{
			((System.IDisposable)val)?.Dispose();
		}
	}
}
