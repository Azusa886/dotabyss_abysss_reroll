using System;
using AbyssSniff.Patches;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Project;
using Project.Master;
using Project.Nether.Party.FloorLevelSelect;
using Project.Outgame.UIParts;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssSniff.Reroll;

public static class NetherFloorAutoSelector
{
	private const float SelectTimeoutSec = 5f;

	private static float _screenSince = -1f;

	private static bool _done;

	private static bool _gaveUp;

	private static float _lastAction;

	private static float _lastScroll;

	private static float _lastConfirmClick;

	private static bool _confirmClicked;

	private static float _lastLog;

	private static int _attempts;

	private static bool _loggedScreen;

	public static bool ShouldHoldConfirm()
	{
		if (!RerollToggles.Master || _gaveUp || _screenSince < 0f)
		{
			return false;
		}
		SubViewController subViewController = FindScreen();
		return subViewController != null && subViewController._netherType == NetherType.Nether1;
	}

	public static void Tick()
	{
		try
		{
			if (!RerollToggles.Master)
			{
				if (_screenSince >= 0f)
				{
					_screenSince = -1f;
					_done = false;
					_gaveUp = false;
					_confirmClicked = false;
					_attempts = 0;
					_loggedScreen = false;
				}
				return;
			}
			SubViewController subViewController = FindScreen();
			if (subViewController == null)
			{
				if (_screenSince >= 0f)
				{
					_screenSince = -1f;
					_done = false;
					_gaveUp = false;
					_confirmClicked = false;
					_attempts = 0;
					_loggedScreen = false;
				}
				return;
			}
			if (subViewController._netherType != NetherType.Nether1)
			{
				return;
			}
			if (_screenSince < 0f)
			{
				_screenSince = Time.time;
				_done = false;
				_gaveUp = false;
				_confirmClicked = false;
				_attempts = 0;
				_loggedScreen = false;
				_lastAction = 0f;
				_lastScroll = 0f;
				_lastConfirmClick = 0f;
			}
			if (_gaveUp)
			{
				return;
			}
			if (Time.time - _screenSince > SelectTimeoutSec)
			{
				_gaveUp = true;
				Plugin.WarnBoth($"[FloorSelect] auto-select timed out after {SelectTimeoutSec:0.0}s (selected={SafeSelected(subViewController)}, done={_done}) — letting confirm proceed.");
				return;
			}
			if (_done)
			{
				if (!_confirmClicked && Time.time - _lastAction >= 0.5f)
				{
					_lastAction = Time.time;
					TryClickConfirm(subViewController, "retry");
				}
				return;
			}
			if (Time.time - _lastAction < 0.25f)
			{
				return;
			}
			_lastAction = Time.time;
			_attempts++;
			NetherFloorLevelLabelSelectableViewListViewController list = subViewController._checkPointFloorLevelLabelSelectableViewListViewController;
			Il2CppStructArray<int> checkPointFloors = subViewController._checkPointFloorLevels;
			Il2CppStructArray<int> labelFloors = ((list != null) ? list._floorLevels : null);
			int labelCount = ArrLen(labelFloors);
			int targetIndex = -1;
			int targetFloor = -1;
			for (int i = 0; i < labelCount; i++)
			{
				int num = ArrGet(labelFloors, i);
				if (num > targetFloor)
				{
					targetFloor = num;
					targetIndex = i;
				}
			}
			int num2 = ArrLen(checkPointFloors);
			int maxCheckPoint = -1;
			for (int j = 0; j < num2; j++)
			{
				int num3 = ArrGet(checkPointFloors, j);
				if (num3 > maxCheckPoint)
				{
					maxCheckPoint = num3;
				}
			}
			if (maxCheckPoint > targetFloor)
			{
				targetFloor = maxCheckPoint;
				targetIndex = -1;
				for (int k = 0; k < labelCount; k++)
				{
					if (ArrGet(labelFloors, k) == targetFloor)
					{
						targetIndex = k;
						break;
					}
				}
				if (targetIndex < 0 && labelCount > 0)
				{
					targetIndex = labelCount - 1;
				}
			}
			if (targetFloor < 0)
			{
				return;
			}
			if (!_loggedScreen)
			{
				_loggedScreen = true;
				Plugin.LogBoth($"[FloorSelect] NORMAL Nether floor-select screen: floorLevels=[{JoinArr(labelFloors)}] checkPointFloorLevels=[{JoinArr(checkPointFloors)}] targetFloor={targetFloor} targetIndex={targetIndex} selected={SafeSelected(subViewController)} cpMode={SafeIsSelected(subViewController._checkPointSelectableView)}");
			}
			int num4 = SafeSelected(subViewController);
			bool flag = SafeIsSelected(subViewController._checkPointSelectableView);
			int num5 = -1;
			try
			{
				if (list != null && list.CurrentLabelIndexRP != null)
				{
					num5 = list.CurrentLabelIndexRP.Value;
				}
			}
			catch
			{
			}
			bool flag2 = num5 == targetIndex;
			if (flag && (num4 == targetFloor || (num4 < 0 && flag2)))
			{
				_done = true;
				Plugin.LogBoth($"[FloorSelect] max floor selected: {targetFloor}F (index={targetIndex}, rp={num5}, selected={num4}); auto-select done — clicking confirm.");
				TryClickConfirm(subViewController, "selected");
				return;
			}
			if (!flag)
			{
				TrySwitchToCheckPointMode(subViewController);
				if (SafeIsSelected(subViewController._checkPointSelectableView) && SafeSelected(subViewController) == targetFloor)
				{
					_done = true;
					Plugin.LogBoth($"[FloorSelect] max floor {targetFloor}F selected after switching to checkpoint mode — clicking confirm.");
					TryClickConfirm(subViewController, "after-checkpoint-mode");
				}
				return;
			}
			if (TryClickFloorLabel(list, targetIndex))
			{
				return;
			}
			try
			{
				if (list != null && list.CurrentLabelIndexRP != null && list.CurrentLabelIndexRP.Value != targetIndex)
				{
					list.CurrentLabelIndexRP.Value = targetIndex;
					Plugin.LogBoth($"[FloorSelect] set CurrentLabelIndexRP -> {targetIndex} ({targetFloor}F)");
					return;
				}
			}
			catch (Exception ex)
			{
				LogThrottled("[FloorSelect] set RP failed: " + ex.Message);
			}
			if (targetIndex >= 0 && Time.time - _lastScroll > 1.2f)
			{
				_lastScroll = Time.time;
				try
				{
					if (list != null)
					{
						list.JumpToDataIndexAsync(targetIndex, 0f, 0f, EnhancedUI.EnhancedScroller.EnhancedScroller.TweenType.immediate, 0f);
						LogThrottled($"[FloorSelect] scrolled floor label list to index {targetIndex} ({targetFloor}F).");
					}
				}
				catch (Exception ex2)
				{
					LogThrottled("[FloorSelect] scroll failed: " + ex2.Message);
				}
			}
		}
		catch (Exception ex3)
		{
			LogThrottled("[FloorSelect] tick error: " + ex3.Message);
		}
	}

	private static bool TryClickConfirm(SubViewController sub, string reason)
	{
		try
		{
			AppButton appButton = sub._confirmButton;
			if (appButton == null)
			{
				LogThrottled("[FloorSelect] confirm button is null — cannot confirm.");
				return false;
			}
			if (Time.time - _lastConfirmClick < 0.8f)
			{
				return false;
			}
			bool flag = false;
			try
			{
				flag = appButton.interactable;
			}
			catch
			{
				flag = true;
			}
			if (!flag)
			{
				LogThrottled("[FloorSelect] confirm button not interactable yet — waiting.");
				return false;
			}
			_lastConfirmClick = Time.time;
			appButton.onClick.Invoke();
			_confirmClicked = true;
			Plugin.LogBoth($"[FloorSelect] clicked confirm (_confirmButton, {reason}) — max floor selected, confirm submitted.");
			return true;
		}
		catch (Exception ex)
		{
			LogThrottled("[FloorSelect] confirm click failed: " + ex.Message);
			return false;
		}
	}

	private static SubViewController FindScreen()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> val = HookProfiler.Sweep(Il2CppType.Of<SubViewController>());
			if (val == null)
			{
				return null;
			}
			int num = ((Il2CppArrayBase<UnityEngine.Object>)(object)val).Length;
			for (int i = 0; i < num; i++)
			{
				SubViewController subViewController = null;
				try
				{
					subViewController = ((Il2CppObjectBase)((Il2CppArrayBase<UnityEngine.Object>)(object)val)[i]).TryCast<SubViewController>();
				}
				catch
				{
					continue;
				}
				if (subViewController != null && subViewController.gameObject != null && subViewController.gameObject.activeInHierarchy)
				{
					return subViewController;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void TrySwitchToCheckPointMode(SubViewController sub)
	{
		try
		{
			SelectableView checkPointSelectableView = sub._checkPointSelectableView;
			if (checkPointSelectableView != null)
			{
				Button button = null;
				try
				{
					button = checkPointSelectableView.gameObject.GetComponentInChildren<Button>(true);
				}
				catch
				{
				}
				if (button == null)
				{
					try
					{
						button = checkPointSelectableView.gameObject.GetComponent<Button>();
					}
					catch
					{
					}
				}
				if (button != null)
				{
					button.onClick.Invoke();
					Plugin.LogBoth("[FloorSelect] clicked checkpoint-mode selectable button.");
					return;
				}
			}
		}
		catch (Exception ex)
		{
			LogThrottled("[FloorSelect] checkpoint-mode click failed: " + ex.Message);
		}
		try
		{
			try
			{
				if (sub._checkPointSelectableView != null)
				{
					sub._checkPointSelectableView.IsSelected = true;
				}
				if (sub._startingPointSelectableView != null)
				{
					sub._startingPointSelectableView.IsSelected = false;
				}
			}
			catch
			{
			}
			sub.UpdateSelectionState(isStartingPointSelected: false);
			Plugin.LogBoth("[FloorSelect] forced checkpoint mode via UpdateSelectionState(false).");
		}
		catch (Exception ex2)
		{
			LogThrottled("[FloorSelect] forced checkpoint mode failed: " + ex2.Message);
		}
	}

	private static bool TryClickFloorLabel(NetherFloorLevelLabelSelectableViewListViewController list, int targetIndex)
	{
		try
		{
			if (list == null)
			{
				return false;
			}
			var contentViewList = list.ContentViewList;
			if (contentViewList == null)
			{
				return false;
			}
			int count = contentViewList.Count;
			for (int i = 0; i < count; i++)
			{
				var scrollContentView = contentViewList[i];
				if (scrollContentView == null || scrollContentView.Index != targetIndex)
				{
					continue;
				}
				SelectableView content = scrollContentView.Content;
				if (content == null)
				{
					continue;
				}
				NetherFloorLevelLabelView view = null;
				try
				{
					view = content.GetView<NetherFloorLevelLabelView>();
				}
				catch
				{
				}
				if (view == null)
				{
					try
					{
						view = content.GetComponent<NetherFloorLevelLabelView>();
					}
					catch
					{
					}
				}
				if (view == null && content._viewObject != null)
				{
					try
					{
						view = content._viewObject.GetComponent<NetherFloorLevelLabelView>();
					}
					catch
					{
					}
				}
				if (view == null)
				{
					continue;
				}
				AppButton appButton = ((view.Button != null) ? view.Button : view._button);
				if (appButton == null)
				{
					continue;
				}
				appButton.onClick.Invoke();
				Plugin.LogBoth($"[FloorSelect] clicked floor label content index={targetIndex} ({view.name}).");
				return true;
			}
		}
		catch (Exception ex)
		{
			LogThrottled("[FloorSelect] label click failed: " + ex.Message);
		}
		return false;
	}

	private static int SafeSelected(SubViewController sub)
	{
		try
		{
			return sub.GetSelectedFloorLevel();
		}
		catch
		{
			return -1;
		}
	}

	private static bool SafeIsSelected(SelectableView sel)
	{
		try
		{
			return sel != null && sel.IsSelected;
		}
		catch
		{
			return false;
		}
	}

	private static int ArrLen(Il2CppStructArray<int> arr)
	{
		if (arr == null)
		{
			return 0;
		}
		return ((Il2CppArrayBase<int>)(object)arr).Length;
	}

	private static int ArrGet(Il2CppStructArray<int> arr, int i)
	{
		return ((Il2CppArrayBase<int>)(object)arr)[i];
	}

	private static string JoinArr(Il2CppStructArray<int> arr)
	{
		int num = ArrLen(arr);
		if (num == 0)
		{
			return "";
		}
		string text = "";
		for (int i = 0; i < num; i++)
		{
			if (i > 0)
			{
				text += ",";
			}
			text += ArrGet(arr, i);
		}
		return text;
	}

	private static void LogThrottled(string msg)
	{
		if (Time.time - _lastLog >= 2f)
		{
			_lastLog = Time.time;
			Plugin.WarnBoth(msg);
		}
	}
}
