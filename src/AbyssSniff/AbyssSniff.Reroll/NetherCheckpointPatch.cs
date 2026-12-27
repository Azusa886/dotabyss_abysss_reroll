using HarmonyLib;
using Project.Master;

namespace AbyssSniff.Reroll;

public static class NetherCheckpointPatch
{
	private const string HarmonyId = "com.abysssniff.nethercheckpoint";

	private const int NativeCheckpointFloor = 10;

	private const int MaxSupportedCheckpointFloor = 150;

	private static Harmony _harmony;

	private static int _requestFloor = 10;

	public static void Initialize()
	{
	}

	public static void Configure(int requestFloor)
	{
		_requestFloor = ((requestFloor >= 10 && requestFloor <= 150 && requestFloor % 10 == 0) ? requestFloor : 10);
		Plugin.LogBoth($"[Checkpoint] config: nativeFloor={10} requestFloor={_requestFloor} enabled={_requestFloor != 10}");
	}

	private static void Pre_RequestNetherStart(NetherType netherType, int partyNo, int useTicket, ref int startFloorLevel, int difficultyLevel)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Invalid comparison between Unknown and I4
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Expected I4, but got Unknown
		int num = startFloorLevel;
		int num2 = 150;
		if ((int)netherType == 2)
		{
			num2 = 30;
		}
		bool flag = ((num == 10 && _requestFloor != 10 && _requestFloor <= num2) ? true : false);
		if (flag)
		{
			startFloorLevel = _requestFloor;
		}
		Plugin.WarnBoth($"[Checkpoint] START_REQUEST type={(int)netherType} party={partyNo} useTicket={useTicket} requestedFloor={num} sentFloor={startFloorLevel} rewritten={flag} cap={num2}");
	}
}
