using System.Collections.Generic;

namespace AbyssSniff.Reroll;

public class NetherRule
{
	private int _003Cnether_type_003Ek__BackingField;

	public int floor_min { get; set; }

	public int floor_max { get; set; }

	public List<int> floor_types { get; set; } = new List<int>();

	public int pass_gold_count { get; set; }

	public int pass_red_count { get; set; }

	public List<int> pass_content_ids { get; set; } = new List<int>();

	public List<NetherDropRequirement> pass_requirements { get; set; } = new List<NetherDropRequirement>();

	public int reroll_attempt_cap { get; set; }

	public int? equip_content_type { get; set; } = 31;

	public string comment { get; set; }

	public int nether_type
	{
		get
		{
			return _003Cnether_type_003Ek__BackingField;
		}
		set
		{
			_003Cnether_type_003Ek__BackingField = value;
		}
	}
}
