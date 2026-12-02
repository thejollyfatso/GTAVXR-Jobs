using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

public class HuntJob : Job
{
	private enum Kind
	{
		Static,
		Walker,
		Driver
	}

	private enum Aware
	{
		Alerted,
		Ready,
		Unaware
	}

	private enum Bonus
	{
		Clean,
		Accident,
		Quick
	}

	private enum Phase
	{
		Idle,
		Hunt,
		Meet
	}

	private class MeetSpot
	{
		public string Name;

		public Vector3 P;

		public float Heading;
	}

	private const string S = "headhunter";

	private readonly float pay;

	private readonly float targetMin;

	private readonly float targetMax;

	private readonly float readyM;

	private readonly float unawareM;

	private readonly float searchR;

	private readonly float meetMin;

	private readonly int limitMs;

	private readonly int fightChance;

	private readonly int wAlerted;

	private readonly int wReady;

	private readonly int wUnaware;

	private readonly int wStatic;

	private readonly int wWalker;

	private readonly int wDriver;

	private readonly int pingMs;

	private readonly int spookChance;

	private readonly int ringCooldownMs;

	private readonly int wrongKillPenalty;

	private readonly int backupChance;

	private readonly int[] bonusWeight = new int[3];

	private readonly int[] bonusPay = new int[3];

	private static readonly int WEAPON_PISTOL = Util.Joaat("weapon_pistol");

	private static readonly int HATES_PLAYER = Util.Joaat("HATES_PLAYER");

	private static readonly int TASK_COMBAT = Util.Joaat("SCRIPT_TASK_COMBAT");

	private static readonly int TASK_FLEE = Util.Joaat("SCRIPT_TASK_SMART_FLEE_PED");

	private static readonly int TASK_WANDER_AREA = Util.Joaat("SCRIPT_TASK_WANDER_IN_AREA");

	private static readonly int RUN_OVER = Util.Joaat("weapon_run_over_by_car");

	private static readonly int RAMMED = Util.Joaat("weapon_rammed_by_car");

	private static readonly string[] TargetModels = new string[20]
	{
		"a_m_y_business_01", "a_f_y_business_01", "a_m_m_business_01", "a_m_y_hipster_01", "a_f_y_hipster_01", "a_m_y_downtown_01", "a_m_y_genstreet_01", "a_f_y_genhot_01", "a_m_m_bevhills_01", "a_f_m_bevhills_01",
		"a_m_o_genstreet_01", "a_f_o_genstreet_01", "a_m_o_soucent_01", "a_f_o_soucent_01", "a_m_m_tourist_01", "a_f_y_tourist_01", "a_m_y_vinewood_01", "a_f_y_vinewood_01", "a_m_m_socenlat_01", "a_f_m_downtown_01"
	};

	private static readonly string[] Idles = new string[5] { "WORLD_HUMAN_SMOKING", "WORLD_HUMAN_STAND_MOBILE", "WORLD_HUMAN_AA_COFFEE", "WORLD_HUMAN_DRINKING", "WORLD_HUMAN_TOURIST_MAP" };

	private static readonly string[] IdleText = new string[5] { "smoking", "on the phone", "holding a coffee", "having a drink", "looking at a map" };

	private static readonly string[] CarModels = new string[16]
	{
		"sultan", "asea", "premier", "tailgater", "fugitive", "intruder", "stanier", "washington", "primo", "emperor",
		"blista", "issi2", "oracle", "felon", "schafter2", "buffalo"
	};

	private static readonly string[] ColourNames = new string[7] { "red", "blue", "white", "black", "yellow", "green", "orange" };

	private static readonly int[,] ColourRgb = new int[7, 3]
	{
		{ 190, 20, 20 },
		{ 25, 55, 190 },
		{ 240, 240, 240 },
		{ 12, 12, 12 },
		{ 235, 200, 20 },
		{ 30, 140, 50 },
		{ 235, 110, 20 }
	};

	private const string CaseModel = "prop_ld_case_01";

	private const int BONE_L_HAND = 18905;

	private const string Ringtone = "PHONE_GENERIC_RING_01";

	private Phase phase;

	private Kind kind;

	private Aware aware;

	private Bonus bonus;

	private bool fighter;

	private bool male;

	private bool hasCrew;

	private int target;

	private int car;

	private int briefcase;

	private Vector3 spot;

	private bool frozen;

	private bool snapped;

	private bool reacted;

	private int idleIndex = -1;

	private int idleTriedAt;

	private int idleVerified;

	private int deadline;

	private int startTime;

	private int startHealth;

	private int nextRetask;

	private bool warned3;

	private bool warned1;

	private Blip circle;

	private Blip centreBlip;

	private Blip targetBlip;

	private Vector3 centre;

	private int nextPing;

	private string pendingDesc;

	private int ringReadyAt;

	private int ringStopAt = -1;

	private int answerEnd = -1;

	private readonly List<int> counted = new List<int>();

	private int wrongKills;

	private int nextScan;

	private static readonly string[][] CrewThemes = new string[3][]
	{
		new string[2] { "s_m_m_highsec_01", "s_m_m_highsec_02" },
		new string[2] { "s_m_m_armoured_01", "s_m_m_armoured_02" },
		new string[3] { "s_m_y_blackops_01", "s_m_y_blackops_02", "s_m_y_blackops_03" }
	};

	private static readonly string[] CrewThemeNames = new string[3] { "suits", "security", "contractors" };

	private const int MaxBackup = 8;

	private readonly int backupMin;

	private readonly int backupMax;

	private readonly int backupBonus;

	private readonly int backupWarnChance;

	private readonly int[] crew = new int[8];

	private readonly bool[] crewFrozen = new bool[8];

	private int crewCount;

	private int crewRetask;

	private int crewTheme;

	private bool crewCame;

	private bool crewWarn;

	private readonly List<MeetSpot> meetSpots = new List<MeetSpot>();

	private MeetSpot meet;

	private int associate;

	private int meetCar;

	private int payout;

	private int nextHeatMsg;

	private bool assocFrozen;

	private bool meetCarFrozen;

	private Blip meetBlip;

	private int leavingAssoc;

	private int leavingCar;

	private int leavingUntil;

	private const string EnvelopeModel = "prop_cash_envelope_01";

	private const int BONE_R_HAND = 57005;

	private const float HandoffMetres = 1.5f;

	private int envelope;

	private int handoffStart = -1;

	private int heldEnvelope;

	private int heldUntil;

	private bool handoffAnim;

	private bool envelopeGiven;

	private int carColour;

	private string carName = string.Empty;

	public override bool Active => phase != Phase.Idle;

	public HuntJob()
	{
		ContactName = JobSettings.Str("headhunter", "ContactName", "Madrazo Cleanup Service");
		ContactIndex = Math.Max(0, (int)JobSettings.Num("headhunter", "ContactIndex", 43f));
		RequestKey = JobSettings.Key("headhunter", "RequestKey");
		pay = JobSettings.Num("headhunter", "Pay", 1000f);
		limitMs = (int)(JobSettings.Num("headhunter", "TimeLimitSeconds", 360f) * 1000f);
		targetMin = JobSettings.Num("headhunter", "TargetMin", 400f);
		targetMax = Math.Max(targetMin + 100f, JobSettings.Num("headhunter", "TargetMax", 1200f));
		fightChance = (int)JobSettings.Num("headhunter", "FightChance", 50f);
		wAlerted = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightAlerted", 2f));
		wReady = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightReady", 1f));
		wUnaware = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightUnaware", 1f));
		readyM = JobSettings.Num("headhunter", "ReadyMetres", 15f);
		unawareM = JobSettings.Num("headhunter", "UnawareMetres", 1f);
		backupChance = (int)JobSettings.Num("headhunter", "BackupChance", 35f);
		backupMin = Math.Max(0, Math.Min(8, (int)JobSettings.Num("headhunter", "BackupMin", 2f)));
		backupMax = Math.Max(backupMin, Math.Min(8, (int)JobSettings.Num("headhunter", "BackupMax", 5f)));
		backupBonus = (int)JobSettings.Num("headhunter", "BackupBonus", 500f);
		backupWarnChance = (int)JobSettings.Num("headhunter", "BackupWarnChance", 50f);
		wStatic = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightStatic", 1f));
		wWalker = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightWalker", 1f));
		wDriver = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightDriver", 1f));
		searchR = Math.Max(15f, JobSettings.Num("headhunter", "SearchRadius", 50f));
		pingMs = Math.Max(5000, (int)(JobSettings.Num("headhunter", "PingSeconds", 40f) * 1000f));
		spookChance = (int)JobSettings.Num("headhunter", "RingSpookChance", 30f);
		ringCooldownMs = (int)(JobSettings.Num("headhunter", "RingCooldownSeconds", 60f) * 1000f);
		wrongKillPenalty = (int)JobSettings.Num("headhunter", "WrongKillPenalty", 250f);
		bonusWeight[0] = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightBonusClean", 1f));
		bonusWeight[1] = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightBonusAccident", 1f));
		bonusWeight[2] = Math.Max(0, (int)JobSettings.Num("headhunter", "WeightBonusQuick", 1f));
		bonusPay[0] = (int)JobSettings.Num("headhunter", "BonusClean", 300f);
		bonusPay[1] = (int)JobSettings.Num("headhunter", "BonusAccident", 500f);
		bonusPay[2] = (int)JobSettings.Num("headhunter", "BonusQuick", 250f);
		meetMin = JobSettings.Num("headhunter", "MeetMin", 500f);
		LoadMeetSpots();
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[hunt] " + s);
	}

	private void LoadMeetSpots()
	{
		string path = Path.Combine(JobSettings.Dir ?? string.Empty, "RydeMe_meetspots.txt");
		string[] array;
		try
		{
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "; Madrazo Cleanup Service meeting spots. One per line: meet, name, x, y, z, heading\r\n; These are the 50 GTA Online Street Dealer spots, copied from Rockstar's own fm_street_dealer script\r\n; (decompiled game scripts). Online-only map changes could leave a spot odd in story mode:\r\n; delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nmeet, Dealer spot 1, 550.90, -1774.52, 28.31, 246.4\r\nmeet, Dealer spot 2, -154.92, 6434.43, 30.92, 223.8\r\nmeet, Dealer spot 3, 400.98, 2635.37, 43.50, 299.4\r\nmeet, Dealer spot 4, 1533.85, 3796.84, 33.46, 292.8\r\nmeet, Dealer spot 5, -1666.64, -1080.02, 12.15, 319.2\r\nmeet, Dealer spot 6, -1560.61, -413.32, 37.10, 144.8\r\nmeet, Dealer spot 7, 819.29, -2988.86, 5.02, 355.4\r\nmeet, Dealer spot 8, 1001.70, -2162.45, 29.57, 262.0\r\nmeet, Dealer spot 9, 1388.97, -1506.08, 57.04, 299.8\r\nmeet, Dealer spot 10, -3054.57, 556.71, 0.66, 89.8\r\nmeet, Dealer spot 11, -72.89, 80.72, 70.62, 339.4\r\nmeet, Dealer spot 12, 198.67, -167.07, 55.32, 339.4\r\nmeet, Dealer spot 13, 814.64, -280.11, 65.46, 12.6\r\nmeet, Dealer spot 14, -237.00, -256.51, 38.12, 12.6\r\nmeet, Dealer spot 15, -493.65, -720.73, 22.92, 178.0\r\nmeet, Dealer spot 16, 156.16, 6656.52, 30.59, 49.2\r\nmeet, Dealer spot 17, 1986.31, 3786.75, 31.28, 121.8\r\nmeet, Dealer spot 18, -685.56, 5762.87, 16.51, 65.8\r\nmeet, Dealer spot 19, 1707.70, 4924.31, 41.08, 320.8\r\nmeet, Dealer spot 20, 1195.31, 2630.47, 36.81, 9.6\r\nmeet, Dealer spot 21, 167.02, 2228.92, 89.79, 51.6\r\nmeet, Dealer spot 22, 2724.01, 1483.07, 23.50, 76.4\r\nmeet, Dealer spot 23, 1594.93, 6452.82, 24.32, 242.8\r\nmeet, Dealer spot 24, -2177.40, 4275.94, 48.12, 236.0\r\nmeet, Dealer spot 25, -2521.25, 2311.79, 32.22, 271.6\r\nmeet, Dealer spot 26, -3162.87, 1115.64, 19.85, 163.4\r\nmeet, Dealer spot 27, -1145.03, -2048.47, 12.22, 302.8\r\nmeet, Dealer spot 28, -1304.32, -1318.85, 3.88, 19.0\r\nmeet, Dealer spot 29, -946.73, 322.08, 70.36, 89.6\r\nmeet, Dealer spot 30, -895.11, -776.62, 14.91, 88.0\r\nmeet, Dealer spot 31, -250.61, -1527.62, 30.56, 225.4\r\nmeet, Dealer spot 32, -601.64, -1026.49, 21.55, 90.0\r\nmeet, Dealer spot 33, 2712.99, 4324.12, 44.85, 236.6\r\nmeet, Dealer spot 34, 726.77, 4169.10, 39.71, 357.4\r\nmeet, Dealer spot 35, 178.33, 3086.26, 42.07, 1.2\r\nmeet, Dealer spot 36, 2351.59, 2524.25, 46.69, 317.2\r\nmeet, Dealer spot 37, 388.99, 799.69, 186.68, 269.6\r\nmeet, Dealer spot 38, 2587.98, 433.68, 107.61, 176.4\r\nmeet, Dealer spot 39, 830.29, -1052.78, 27.67, 185.0\r\nmeet, Dealer spot 40, -759.66, -208.40, 36.27, 121.8\r\nmeet, Dealer spot 41, -43.72, -2015.22, 17.02, 107.6\r\nmeet, Dealer spot 42, 124.02, -1039.88, 28.21, 160.2\r\nmeet, Dealer spot 43, 479.05, -597.55, 27.50, 86.3\r\nmeet, Dealer spot 44, 959.67, 3619.04, 31.67, 89.6\r\nmeet, Dealer spot 45, 2375.90, 3162.99, 47.21, 129.0\r\nmeet, Dealer spot 46, -1505.69, 1526.56, 114.26, 76.4\r\nmeet, Dealer spot 47, 645.74, 242.17, 101.15, 153.8\r\nmeet, Dealer spot 48, 1173.14, -388.29, 70.59, 175.0\r\nmeet, Dealer spot 49, -1801.85, 172.49, 67.77, 248.6\r\nmeet, Dealer spot 50, 3729.26, 4524.87, 21.48, 83.6\r\n");
			}
			array = File.ReadAllLines(path);
		}
		catch (Exception)
		{
			array = "; Madrazo Cleanup Service meeting spots. One per line: meet, name, x, y, z, heading\r\n; These are the 50 GTA Online Street Dealer spots, copied from Rockstar's own fm_street_dealer script\r\n; (decompiled game scripts). Online-only map changes could leave a spot odd in story mode:\r\n; delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nmeet, Dealer spot 1, 550.90, -1774.52, 28.31, 246.4\r\nmeet, Dealer spot 2, -154.92, 6434.43, 30.92, 223.8\r\nmeet, Dealer spot 3, 400.98, 2635.37, 43.50, 299.4\r\nmeet, Dealer spot 4, 1533.85, 3796.84, 33.46, 292.8\r\nmeet, Dealer spot 5, -1666.64, -1080.02, 12.15, 319.2\r\nmeet, Dealer spot 6, -1560.61, -413.32, 37.10, 144.8\r\nmeet, Dealer spot 7, 819.29, -2988.86, 5.02, 355.4\r\nmeet, Dealer spot 8, 1001.70, -2162.45, 29.57, 262.0\r\nmeet, Dealer spot 9, 1388.97, -1506.08, 57.04, 299.8\r\nmeet, Dealer spot 10, -3054.57, 556.71, 0.66, 89.8\r\nmeet, Dealer spot 11, -72.89, 80.72, 70.62, 339.4\r\nmeet, Dealer spot 12, 198.67, -167.07, 55.32, 339.4\r\nmeet, Dealer spot 13, 814.64, -280.11, 65.46, 12.6\r\nmeet, Dealer spot 14, -237.00, -256.51, 38.12, 12.6\r\nmeet, Dealer spot 15, -493.65, -720.73, 22.92, 178.0\r\nmeet, Dealer spot 16, 156.16, 6656.52, 30.59, 49.2\r\nmeet, Dealer spot 17, 1986.31, 3786.75, 31.28, 121.8\r\nmeet, Dealer spot 18, -685.56, 5762.87, 16.51, 65.8\r\nmeet, Dealer spot 19, 1707.70, 4924.31, 41.08, 320.8\r\nmeet, Dealer spot 20, 1195.31, 2630.47, 36.81, 9.6\r\nmeet, Dealer spot 21, 167.02, 2228.92, 89.79, 51.6\r\nmeet, Dealer spot 22, 2724.01, 1483.07, 23.50, 76.4\r\nmeet, Dealer spot 23, 1594.93, 6452.82, 24.32, 242.8\r\nmeet, Dealer spot 24, -2177.40, 4275.94, 48.12, 236.0\r\nmeet, Dealer spot 25, -2521.25, 2311.79, 32.22, 271.6\r\nmeet, Dealer spot 26, -3162.87, 1115.64, 19.85, 163.4\r\nmeet, Dealer spot 27, -1145.03, -2048.47, 12.22, 302.8\r\nmeet, Dealer spot 28, -1304.32, -1318.85, 3.88, 19.0\r\nmeet, Dealer spot 29, -946.73, 322.08, 70.36, 89.6\r\nmeet, Dealer spot 30, -895.11, -776.62, 14.91, 88.0\r\nmeet, Dealer spot 31, -250.61, -1527.62, 30.56, 225.4\r\nmeet, Dealer spot 32, -601.64, -1026.49, 21.55, 90.0\r\nmeet, Dealer spot 33, 2712.99, 4324.12, 44.85, 236.6\r\nmeet, Dealer spot 34, 726.77, 4169.10, 39.71, 357.4\r\nmeet, Dealer spot 35, 178.33, 3086.26, 42.07, 1.2\r\nmeet, Dealer spot 36, 2351.59, 2524.25, 46.69, 317.2\r\nmeet, Dealer spot 37, 388.99, 799.69, 186.68, 269.6\r\nmeet, Dealer spot 38, 2587.98, 433.68, 107.61, 176.4\r\nmeet, Dealer spot 39, 830.29, -1052.78, 27.67, 185.0\r\nmeet, Dealer spot 40, -759.66, -208.40, 36.27, 121.8\r\nmeet, Dealer spot 41, -43.72, -2015.22, 17.02, 107.6\r\nmeet, Dealer spot 42, 124.02, -1039.88, 28.21, 160.2\r\nmeet, Dealer spot 43, 479.05, -597.55, 27.50, 86.3\r\nmeet, Dealer spot 44, 959.67, 3619.04, 31.67, 89.6\r\nmeet, Dealer spot 45, 2375.90, 3162.99, 47.21, 129.0\r\nmeet, Dealer spot 46, -1505.69, 1526.56, 114.26, 76.4\r\nmeet, Dealer spot 47, 645.74, 242.17, 101.15, 153.8\r\nmeet, Dealer spot 48, 1173.14, -388.29, 70.59, 175.0\r\nmeet, Dealer spot 49, -1801.85, 172.49, 67.77, 248.6\r\nmeet, Dealer spot 50, 3729.26, 4524.87, 21.48, 83.6\r\n".Split('\n');
		}
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		NumberStyles style = NumberStyles.Float;
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length == 0 || text[0] == ';')
			{
				continue;
			}
			string[] array2 = text.Split(',');
			if (array2.Length < 5)
			{
				continue;
			}
			float result = 0f;
			if (float.TryParse(array2[2].Trim(), style, invariantCulture, out var result2) && float.TryParse(array2[3].Trim(), style, invariantCulture, out var result3) && float.TryParse(array2[4].Trim(), style, invariantCulture, out var result4))
			{
				if (array2.Length > 5)
				{
					float.TryParse(array2[5].Trim(), style, invariantCulture, out result);
				}
				meetSpots.Add(new MeetSpot
				{
					Name = array2[1].Trim(),
					P = new Vector3(result2, result3, result4),
					Heading = result
				});
			}
		}
		Log("meeting spots: " + meetSpots.Count);
	}

	public override string Request()
	{
		if (phase == Phase.Meet)
		{
			Fail("Contract cancelled. No pay.");
			return null;
		}
		if (phase == Phase.Hunt)
		{
			Fail("Contract cancelled.");
			return null;
		}
		if (Util.OnMission())
		{
			return "No contracts during a mission.";
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (character == null || !character.Exists() || player.IsDead)
		{
			return "Unavailable.";
		}
		if (player.WantedLevel > 0)
		{
			return "Lose the cops first, then call back.";
		}
		if (meetSpots.Count == 0)
		{
			return "No meeting spots (RydeMe_meetspots.txt is empty).";
		}
		if (!Util.FindRoadSpot(character.Position, targetMin, targetMax, out var node, out var heading))
		{
			return "No contracts nearby right now. Try again in a bit.";
		}
		kind = RollKind();
		float num = heading * (float)Math.PI / 180f;
		Vector3 vector = new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f);
		string modelName;
		if (kind == Kind.Driver)
		{
			spot = node;
			if (!SpawnDriver(node, heading, out modelName))
			{
				return "No contracts nearby right now. Try again in a bit.";
			}
		}
		else
		{
			spot = node + vector * 4f;
			target = SpawnTargetPed(spot, heading + 90f, out modelName);
			if (target == 0)
			{
				return "No contracts nearby right now. Try again in a bit.";
			}
		}
		frozen = true;
		snapped = (reacted = false);
		warned3 = (warned1 = false);
		fighter = Util.Rng.Next(100) < fightChance;
		aware = RollAware();
		hasCrew = Util.Rng.Next(100) < backupChance;
		crewTheme = Util.Rng.Next(CrewThemes.Length);
		crewWarn = hasCrew && Util.Rng.Next(100) < backupWarnChance;
		bonus = RollBonus();
		startTime = Game.GameTime;
		deadline = startTime + limitMs;
		startHealth = 0;
		idleIndex = ((kind != Kind.Static) ? (-1) : Util.Rng.Next(Idles.Length));
		idleVerified = 0;
		ringReadyAt = 0;
		ringStopAt = (answerEnd = -1);
		counted.Clear();
		wrongKills = 0;
		crewCount = 0;
		crewCame = false;
		male = Function.Call<bool>(Hash.IS_PED_MALE, target);
		string text = Describe(modelName);
		double num2 = Util.Rng.NextDouble() * Math.PI * 2.0;
		float num3 = (float)Util.Rng.NextDouble() * searchR * 0.7f;
		centre = new Vector3(spot.X + (float)Math.Cos(num2) * num3, spot.Y + (float)Math.Sin(num2) * num3, spot.Z);
		DrawSearch();
		nextPing = Game.GameTime + pingMs;
		phase = Phase.Hunt;
		string text2 = Util.StreetName(centre);
		Log(string.Concat("contract: ", kind, " ", modelName, ", ", (!fighter) ? "flee" : "fight", ", ", aware, (!hasCrew) ? string.Empty : (", crew (" + CrewThemeNames[crewTheme] + ((!crewWarn) ? ", surprise" : ", warned") + ")"), ", bonus ", bonus, ", at ", Util.Fmt(spot), " ", text2, " | ", text));
		pendingDesc = text;
		return "Target in the marked area" + ((text2.Length <= 0) ? string.Empty : (" near " + text2)) + ". You have " + Clock(limitMs) + ". Pay $" + (int)Math.Round(pay) + ". " + BonusText() + ((!crewWarn) ? string.Empty : " Expect company.");
	}

	private Kind RollKind()
	{
		int num = wStatic + wWalker + wDriver;
		if (num <= 0)
		{
			return Kind.Static;
		}
		int num2 = Util.Rng.Next(num);
		return (num2 >= wStatic) ? ((num2 < wStatic + wWalker) ? Kind.Walker : Kind.Driver) : Kind.Static;
	}

	private Aware RollAware()
	{
		int num = wAlerted + wReady + wUnaware;
		if (num <= 0)
		{
			return Aware.Alerted;
		}
		int num2 = Util.Rng.Next(num);
		return (num2 >= wAlerted) ? ((num2 < wAlerted + wReady) ? Aware.Ready : Aware.Unaware) : Aware.Alerted;
	}

	private Bonus RollBonus()
	{
		int val = bonusWeight[0] + bonusWeight[1] + bonusWeight[2];
		int num = Util.Rng.Next(Math.Max(1, val));
		for (int i = 0; i < 3; i++)
		{
			if (num < bonusWeight[i])
			{
				return (Bonus)i;
			}
			num -= bonusWeight[i];
		}
		return Bonus.Clean;
	}

	private string BonusText()
	{
		int num = bonusPay[(int)bonus];
		if (bonus == Bonus.Clean)
		{
			return "Bonus +$" + num + " if they never see it coming.";
		}
		if (bonus == Bonus.Accident)
		{
			return "Bonus +$" + num + " if it looks like an accident (hit by a car).";
		}
		return "Bonus +$" + num + " if it's done in " + Clock(limitMs / 2) + ".";
	}

	private static string Clock(int ms)
	{
		int num = Math.Max(0, (ms + 999) / 1000);
		return num / 60 + ":" + (num % 60).ToString("00");
	}

	private static bool LoadModel(int model, int ms)
	{
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, model))
		{
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, model);
		int num = Game.GameTime + ms;
		while (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, model))
		{
			if (Game.GameTime > num)
			{
				return false;
			}
			Script.Wait(0);
		}
		return true;
	}

	private static int PickModel(string[] names, out string chosen)
	{
		chosen = string.Empty;
		for (int i = 0; i < 8; i++)
		{
			string text = names[Util.Rng.Next(names.Length)];
			int num = Util.Joaat(text);
			if (Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num))
			{
				chosen = text;
				return num;
			}
		}
		return 0;
	}

	private static void PrepPed(int ped)
	{
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, ped, 0, false);
	}

	private int SpawnTargetPed(Vector3 p, float heading, out string modelName)
	{
		int num = PickModel(TargetModels, out modelName);
		if (num == 0 || !LoadModel(num, 3000))
		{
			return 0;
		}
		int num2 = Function.Call<int>(Hash.CREATE_PED, 4, num, p.X, p.Y, p.Z + 0.5f, heading, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num2 == 0)
		{
			return 0;
		}
		PrepPed(num2);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num2, true);
		return num2;
	}

	private bool SpawnDriver(Vector3 node, float heading, out string modelName)
	{
		modelName = string.Empty;
		string chosen;
		int num = PickModel(CarModels, out chosen);
		if (num == 0 || !LoadModel(num, 3000))
		{
			return false;
		}
		car = Function.Call<int>(Hash.CREATE_VEHICLE, num, node.X, node.Y, node.Z + 0.5f, heading, false, true, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (car == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, car, true, true);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, car, true);
		carColour = Util.Rng.Next(ColourNames.Length);
		int num2 = ColourRgb[carColour, 0];
		int num3 = ColourRgb[carColour, 1];
		int num4 = ColourRgb[carColour, 2];
		Function.Call(Hash.SET_VEHICLE_CUSTOM_PRIMARY_COLOUR, car, num2, num3, num4);
		Function.Call(Hash.SET_VEHICLE_CUSTOM_SECONDARY_COLOUR, car, num2, num3, num4);
		carName = string.Empty;
		try
		{
			string text = Function.Call<string>(Hash.GET_DISPLAY_NAME_FROM_VEHICLE_MODEL, num);
			if (!string.IsNullOrEmpty(text) && Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, text))
			{
				string text2 = Function.Call<string>(Hash.GET_FILENAME_FOR_AUDIO_CONVERSATION, text);
				if (!string.IsNullOrEmpty(text2) && text2 != "NULL")
				{
					carName = text2;
				}
			}
		}
		catch (Exception)
		{
		}
		int num5 = PickModel(TargetModels, out modelName);
		if (num5 == 0 || !LoadModel(num5, 3000))
		{
			Util.DeleteEntity(car);
			car = 0;
			return false;
		}
		target = Function.Call<int>(Hash.CREATE_PED_INSIDE_VEHICLE, car, 4, num5, -1, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num5);
		if (target == 0)
		{
			Util.DeleteEntity(car);
			car = 0;
			return false;
		}
		PrepPed(target);
		modelName = modelName + " in " + chosen;
		return true;
	}

	private string Describe(string modelName)
	{
		List<string> list = new List<string>();
		list.Add("A " + ((modelName.Length <= 4) ? 'm' : modelName[4]) switch
		{
			'y' => "young ", 
			'o' => "older ", 
			_ => string.Empty, 
		} + ((!male) ? "woman" : "man"));
		int num = Util.Rng.Next(3);
		if (num < 2)
		{
			int num2 = ((num == 0) ? 1 : 0);
			Function.Call(Hash.CLEAR_ALL_PED_PROPS, target, 1);
			int num3 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, target, num2);
			if (num3 > 0)
			{
				int num4 = Util.Rng.Next(num3);
				Function.Call(Hash.SET_PED_PROP_INDEX, target, num2, num4, 0, true, 1);
				if (Function.Call<int>(Hash.GET_PED_PROP_INDEX, target, num2, 1) == num4)
				{
					list.Add((num2 != 1) ? "wearing headwear" : "wearing glasses");
				}
			}
		}
		if (kind == Kind.Walker && Util.Rng.Next(2) == 0 && AttachBriefcase())
		{
			list.Add("carrying a briefcase");
		}
		if (kind == Kind.Driver)
		{
			list.Add("driving a " + ColourNames[carColour] + " " + ((carName.Length <= 0) ? "car" : carName));
		}
		return string.Join(", ", list.ToArray()) + ".";
	}

	private bool AttachBriefcase()
	{
		int num = Util.Joaat("prop_ld_case_01");
		if (!LoadModel(num, 2000))
		{
			return false;
		}
		Vector3 vector = Util.Pos(target);
		briefcase = Function.Call<int>(Hash.CREATE_OBJECT, num, vector.X, vector.Y, vector.Z + 0.5f, false, false, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (briefcase == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, briefcase, true, true);
		int num2 = Function.Call<int>(Hash.GET_PED_BONE_INDEX, target, 18905);
		Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, briefcase, target, num2, 0.12f, 0f, 0f, 0f, 280f, 53f, true, true, false, true, 1, true, false);
		if (Function.Call<bool>(Hash.IS_ENTITY_ATTACHED_TO_ENTITY, briefcase, target))
		{
			return true;
		}
		Util.DeleteEntity(briefcase);
		briefcase = 0;
		return false;
	}

	private void DrawSearch()
	{
		RemoveSearch();
		try
		{
			circle = World.CreateBlip(centre, searchR);
			Function.Call(Hash.SET_BLIP_COLOUR, circle.Handle, 1);
			circle.Alpha = 110;
		}
		catch (Exception)
		{
			circle = null;
		}
		centreBlip = Util.SetBlip(null, centre, "Search area", 1);
	}

	private void RemoveSearch()
	{
		try
		{
			if (circle != null)
			{
				circle.Delete();
			}
		}
		catch (Exception)
		{
		}
		circle = null;
		Util.RemoveBlip(centreBlip);
		centreBlip = null;
	}

	private void Reveal()
	{
		RemoveSearch();
		if (targetBlip != null)
		{
			return;
		}
		try
		{
			targetBlip = Entity.FromHandle(target).AddBlip();
			Function.Call(Hash.SET_BLIP_COLOUR, targetBlip.Handle, 1);
			Function.Call(Hash.SET_BLIP_ROUTE, targetBlip.Handle, true);
			Function.Call(Hash.SET_BLIP_ROUTE_COLOUR, targetBlip.Handle, 1);
			targetBlip.Name = "Target";
		}
		catch (Exception)
		{
		}
	}

	public override void Update(int now)
	{
		if (phase == Phase.Idle)
		{
			return;
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (phase == Phase.Meet)
		{
			UpdateMeet(now, player, character);
			return;
		}
		if (character == null || !character.Exists() || player.IsDead)
		{
			Fail(null);
			return;
		}
		if (Util.OnMission())
		{
			Fail("Contract cancelled: you're busy.");
			return;
		}
		if (!Util.Exists(target))
		{
			Fail("The target got away.");
			return;
		}
		if (pendingDesc != null)
		{
			Msg("Description", pendingDesc);
			pendingDesc = null;
		}
		if (Util.Dead(target))
		{
			Killed(now);
			return;
		}
		StepCrew(now, character.Position);
		int num = deadline - now;
		if (num <= 0)
		{
			Fail("Time's up. The target got away.");
			return;
		}
		if (!warned3 && num <= 180000)
		{
			warned3 = true;
			if (limitMs > 180000)
			{
				Msg("3 minutes left", "Find the target.");
			}
		}
		if (!warned1 && num <= 60000)
		{
			warned1 = true;
			Msg("1 minute left", "Finish the job.");
		}
		Vector3 position = character.Position;
		Vector3 vector = Util.Pos(target);
		float num2 = Util.Dist2(position, vector);
		StepRing(now);
		if (now >= nextScan)
		{
			nextScan = now + 600;
			ScanWrongKills(position);
			if (phase != Phase.Hunt)
			{
				return;
			}
		}
		if (!reacted && kind != Kind.Static && now >= nextPing)
		{
			nextPing = now + pingMs;
			double num3 = Util.Rng.NextDouble() * Math.PI * 2.0;
			float num4 = (float)Util.Rng.NextDouble() * searchR * 0.7f;
			centre = new Vector3(vector.X + (float)Math.Cos(num3) * num4, vector.Y + (float)Math.Sin(num3) * num4, vector.Z);
			DrawSearch();
			string text = Util.StreetName(vector);
			Msg("Last seen", (text.Length <= 0) ? "Area updated." : ("Near " + text + ". Area updated."));
		}
		if (frozen)
		{
			if (kind == Kind.Driver)
			{
				if (num2 < 150f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, car))
				{
					Function.Call(Hash.FREEZE_ENTITY_POSITION, car, false);
					Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, car, 5f);
					frozen = false;
					startHealth = Function.Call<int>(Hash.GET_ENTITY_HEALTH, target);
					if (aware == Aware.Alerted)
					{
						React(now, "alerted on approach");
					}
					else
					{
						Drive();
					}
				}
				return;
			}
			if (!snapped && num2 < 300f && (num2 > 150f || !Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, target)))
			{
				OutputArgument outputArgument = new OutputArgument();
				if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, spot.X, spot.Y, spot.Z, true, outputArgument, 16))
				{
					Vector3 result = outputArgument.GetResult<Vector3>();
					if (result != Vector3.Zero && Util.Dist2(result, spot) < 30f)
					{
						Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, target, result.X, result.Y, result.Z + 0.5f, false, false, false);
						spot = result;
					}
				}
				snapped = true;
			}
			if (num2 < 100f && Util.GroundAndRelease(target))
			{
				frozen = false;
				startHealth = Function.Call<int>(Hash.GET_ENTITY_HEALTH, target);
				if (aware == Aware.Alerted)
				{
					React(now, "alerted on approach");
				}
				else
				{
					Behave(now);
				}
			}
		}
		else if (!reacted)
		{
			if (answerEnd < 0)
			{
				CheckIdle(now);
			}
			bool flag = Function.Call<int>(Hash.GET_ENTITY_HEALTH, target) < startHealth || (car != 0 && Util.Exists(car) && Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, car, character.Handle, true));
			float num5 = ((aware != Aware.Ready) ? unawareM : readyM);
			string text2 = null;
			if (flag)
			{
				text2 = "hurt";
			}
			else if (aware != Aware.Alerted && num2 < num5)
			{
				text2 = "player within " + num5 + " m";
			}
			else if (aware == Aware.Alerted)
			{
				text2 = "alerted";
			}
			if (text2 != null)
			{
				React(now, text2);
			}
		}
		else if (now >= nextRetask)
		{
			nextRetask = now + 5000;
			int taskHash = ((!fighter) ? TASK_FLEE : TASK_COMBAT);
			if (Util.TaskStatus(target, taskHash) == 7)
			{
				GiveTask();
			}
		}
	}

	private void Behave(int now)
	{
		if (kind == Kind.Driver)
		{
			Drive();
			return;
		}
		Function.Call(Hash.CLEAR_PED_TASKS, target);
		if (kind == Kind.Walker)
		{
			Function.Call(Hash.TASK_WANDER_IN_AREA, target, spot.X, spot.Y, spot.Z, 30f, 2f, 3f);
			Log("behave: wander");
		}
		else
		{
			Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, target, Idles[idleIndex], 0, true);
			Log("behave: " + Idles[idleIndex]);
		}
		idleTriedAt = now;
	}

	private void Drive()
	{
		Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, target, car, 12f, 786603);
		Function.Call(Hash.SET_PED_KEEP_TASK, target, true);
	}

	private void CheckIdle(int now)
	{
		if (idleVerified != 0 || kind == Kind.Driver || now - idleTriedAt < 2500)
		{
			return;
		}
		string text = ((!male) ? "She's " : "He's ");
		if (kind == Kind.Walker)
		{
			int num = Util.TaskStatus(target, TASK_WANDER_AREA);
			if (num == 1)
			{
				idleVerified = 1;
				Msg("Spotter", text + "walking around.");
			}
			else
			{
				idleVerified = -1;
			}
		}
		else if (Function.Call<bool>(Hash.IS_PED_USING_SCENARIO, target, Idles[idleIndex]))
		{
			idleVerified = 1;
			Msg("Spotter", text + IdleText[idleIndex] + ".");
		}
		else if (idleIndex != 1)
		{
			Log("idle " + Idles[idleIndex] + " didn't start; phone instead");
			idleIndex = 1;
			Behave(now);
		}
		else
		{
			idleVerified = -1;
		}
	}

	private void React(int now, string why)
	{
		reacted = true;
		ringStopAt = (answerEnd = -1);
		Function.Call(Hash.STOP_PED_RINGTONE, target);
		Log("react (" + why + "): " + ((!fighter) ? "flee" : "fight"));
		if (fighter)
		{
			Function.Call(Hash.GIVE_WEAPON_TO_PED, target, WEAPON_PISTOL, 120, false, true);
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, target, HATES_PLAYER);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, target, 46, true);
			if (kind == Kind.Driver)
			{
				Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, target, 1, false);
				Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, target, 3, true);
			}
		}
		GiveTask();
		nextRetask = now + 5000;
		Reveal();
		if (hasCrew && crewCount == 0)
		{
			CallCrew();
		}
	}

	private void GiveTask()
	{
		int handle = Game.Player.Character.Handle;
		Function.Call(Hash.CLEAR_PED_TASKS, target);
		if (fighter)
		{
			Function.Call(Hash.TASK_COMBAT_PED, target, handle, 0, 16);
		}
		else
		{
			Function.Call(Hash.TASK_SMART_FLEE_PED, target, handle, 1000f, -1, false, false);
		}
		Function.Call(Hash.SET_PED_KEEP_TASK, target, true);
	}

	public override void Extras(List<PuzzleContact> list)
	{
		if (phase == Phase.Hunt && !reacted)
		{
			list.Add(new PuzzleContact(1, "Target"));
		}
	}

	public override void CallExtra(int id)
	{
		if (phase != Phase.Hunt || reacted || id != 1)
		{
			return;
		}
		int gameTime = Game.GameTime;
		if (gameTime < ringReadyAt)
		{
			Msg("Target", "Wait a bit before calling again.");
			return;
		}
		ringReadyAt = gameTime + ringCooldownMs;
		if (frozen)
		{
			Msg("Target", "It rings out. You're too far away to see who picks up.");
			Log("ring: target not loaded");
		}
		else
		{
			Function.Call(Hash.PLAY_PED_RINGTONE, "PHONE_GENERIC_RING_01", target, true);
			ringStopAt = gameTime + 3000;
			Log("ring: ringing");
		}
	}

	private void StepRing(int now)
	{
		if (reacted || frozen)
		{
			return;
		}
		if (ringStopAt >= 0 && now >= ringStopAt)
		{
			ringStopAt = -1;
			Function.Call(Hash.STOP_PED_RINGTONE, target);
			Function.Call(Hash.CLEAR_PED_TASKS, target);
			Function.Call(Hash.TASK_USE_MOBILE_PHONE_TIMED, target, 8000);
			answerEnd = now + 8000;
			if (Util.Rng.Next(100) < spookChance)
			{
				if (aware == Aware.Unaware)
				{
					aware = Aware.Ready;
					Msg("Target", "They sounded nervous.");
					Log("ring: spooked to ready");
				}
				else if (aware == Aware.Ready)
				{
					aware = Aware.Alerted;
					Log("ring: spooked to alerted");
					React(now, "spooked by the call");
					return;
				}
			}
		}
		if (answerEnd >= 0 && now >= answerEnd)
		{
			answerEnd = -1;
			Behave(now);
		}
	}

	private void ScanWrongKills(Vector3 myPos)
	{
		Vector3 vector = ((!(targetBlip != null)) ? centre : Util.Pos(target));
		if (Util.Dist2(myPos, vector) > searchR + 150f)
		{
			return;
		}
		int handle = Game.Player.Character.Handle;
		Ped[] nearbyPeds;
		try
		{
			nearbyPeds = World.GetNearbyPeds(vector, searchR + 10f);
		}
		catch (Exception)
		{
			return;
		}
		for (int i = 0; i < nearbyPeds.Length; i++)
		{
			int handle2 = nearbyPeds[i].Handle;
			if (handle2 == target || handle2 == handle || IsCrew(handle2) || counted.Contains(handle2) || !Util.Dead(handle2))
			{
				continue;
			}
			counted.Add(handle2);
			if (Function.Call<int>(Hash.GET_PED_SOURCE_OF_DEATH, handle2) != handle)
			{
				continue;
			}
			wrongKills++;
			Msg("Wrong person", "That wasn't the target. -$" + wrongKillPenalty + ". And they heard it.");
			Log("wrong kill #" + wrongKills);
			if (!reacted)
			{
				if (frozen)
				{
					aware = Aware.Alerted;
				}
				else
				{
					React(Game.GameTime, "wrong kill");
				}
			}
		}
	}

	private bool IsCrew(int h)
	{
		for (int i = 0; i < crewCount; i++)
		{
			if (crew[i] == h)
			{
				return true;
			}
		}
		return false;
	}

	private void Killed(int now)
	{
		int num = Function.Call<int>(Hash.GET_PED_CAUSE_OF_DEATH, target);
		bool flag = ((bonus == Bonus.Clean) ? (!reacted) : ((bonus != Bonus.Accident) ? (now - startTime <= limitMs / 2) : (num == RUN_OVER || num == RAMMED)));
		payout = (int)Math.Round(pay) + (crewCame ? backupBonus : 0) + (flag ? bonusPay[(int)bonus] : 0) - wrongKills * wrongKillPenalty;
		if (payout < 0)
		{
			payout = 0;
		}
		Log(string.Concat("killed: cause ", num, ", bonus ", bonus, (!flag) ? " missed" : " met", ", crew ", crewCame, ", wrong kills ", wrongKills, ", ", Clock(deadline - now), " left, payout $", payout));
		Vector3 upMeeting = Util.Pos(target);
		RemoveSearch();
		Util.RemoveBlip(targetBlip);
		targetBlip = null;
		ReleaseCrew(calmDown: false);
		ReleaseTarget(calmDown: false);
		if (!SetUpMeeting(upMeeting))
		{
			Game.Player.Money += payout;
			Msg("Target down", "+$" + payout + ". Contract complete.");
			Clear();
			return;
		}
		string text = ((!flag) ? " No bonus." : " Bonus earned.") + ((!crewCame) ? string.Empty : (" Includes $" + backupBonus + " for the crew.")) + ((wrongKills <= 0) ? string.Empty : (" Minus $" + wrongKills * wrongKillPenalty + " for the mess."));
		string text2 = Util.StreetName(meet.P);
		Msg("Target down", "Meet my associate" + ((text2.Length <= 0) ? string.Empty : (" on " + text2)) + " for your $" + payout + "." + text);
	}

	private bool SetUpMeeting(Vector3 body)
	{
		MeetSpot meetSpot = null;
		float num = float.MaxValue;
		for (int i = 0; i < meetSpots.Count; i++)
		{
			float num2 = Util.Dist2(body, meetSpots[i].P);
			if (num2 >= meetMin && num2 < num)
			{
				meetSpot = meetSpots[i];
				num = num2;
			}
		}
		if (meetSpot == null)
		{
			return false;
		}
		meet = meetSpot;
		string text = "ig_madrazodriver_01";
		int num3 = Util.Joaat(text);
		if (!LoadModel(num3, 3000))
		{
			text = "g_m_m_mexboss_01";
			num3 = Util.Joaat(text);
			if (!LoadModel(num3, 3000))
			{
				return false;
			}
		}
		associate = Function.Call<int>(Hash.CREATE_PED, 4, num3, meet.P.X, meet.P.Y, meet.P.Z + 0.5f, meet.Heading, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num3);
		if (associate == 0)
		{
			return false;
		}
		PrepPed(associate);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, associate, true);
		assocFrozen = true;
		handoffStart = -1;
		envelopeGiven = false;
		envelope = MakeEnvelope(meet.P);
		if (envelope != 0)
		{
			AttachToRightHand(envelope, associate);
		}
		else
		{
			Log("envelope prop didn't load; the handoff goes ahead without it");
		}
		meetCar = 0;
		if (Util.RoadNear(meet.P, out var node, out var heading) && Util.Dist2(node, meet.P) < 40f)
		{
			int num4 = Util.Joaat("baller2");
			if (LoadModel(num4, 3000))
			{
				Vector3 vector = node;
				OutputArgument outputArgument = new OutputArgument();
				if (Function.Call<bool>(Hash.GET_POSITION_BY_SIDE_OF_ROAD, node.X, node.Y, node.Z, -1, outputArgument))
				{
					Vector3 result = outputArgument.GetResult<Vector3>();
					if (result != Vector3.Zero && Util.Dist2(result, node) < 12f)
					{
						vector = result;
					}
				}
				meetCar = Function.Call<int>(Hash.CREATE_VEHICLE, num4, vector.X, vector.Y, vector.Z + 0.5f, heading, false, true, false);
				Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num4);
				if (meetCar != 0)
				{
					Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, meetCar, true, true);
					Function.Call(Hash.SET_VEHICLE_COLOURS, meetCar, 0, 0);
					Function.Call(Hash.FREEZE_ENTITY_POSITION, meetCar, true);
					meetCarFrozen = true;
				}
			}
		}
		meetBlip = Util.SetBlip(null, meet.P, "Associate", 2);
		nextHeatMsg = 0;
		phase = Phase.Meet;
		Log("meeting: " + meet.Name + " " + Util.Fmt(meet.P) + ", " + (int)Util.Dist2(body, meet.P) + " m from the body, " + text + ((meetCar == 0) ? string.Empty : ", with car"));
		return true;
	}

	private void UpdateMeet(int now, Player player, Ped meP)
	{
		if (meP == null || !meP.Exists() || player.IsDead)
		{
			Fail("You never made the meeting. No pay.");
			return;
		}
		if (Util.OnMission())
		{
			Fail("Contract cancelled: you're busy. No pay.");
			return;
		}
		if (!Util.Exists(associate) || Util.Dead(associate))
		{
			if (envelopeGiven)
			{
				DropEnvelope();
				associate = 0;
				ReleaseEntity(meetCar);
				meetCar = 0;
				Clear();
			}
			else
			{
				Fail("Madrazo's man is dead. No pay.");
			}
			return;
		}
		Vector3 position = meP.Position;
		Vector3 b = Util.Pos(associate);
		float num = Util.Dist2(position, b);
		if (meetCarFrozen && num < 100f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, meetCar))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, meetCar, false);
			Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, meetCar, 5f);
			meetCarFrozen = false;
		}
		if (assocFrozen && num < 100f && Util.GroundAndRelease(associate))
		{
			assocFrozen = false;
			Function.Call(Hash.CLEAR_PED_TASKS, associate);
			Function.Call(Hash.SET_ENTITY_HEADING, associate, meet.Heading);
			Function.Call(Hash.TASK_STAND_STILL, associate, -1);
		}
		if (assocFrozen)
		{
			return;
		}
		if (handoffStart < 0)
		{
			if (num > 1.5f || Math.Abs(position.Z - b.Z) > 2f || Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, meP.Handle, false) || Function.Call<float>(Hash.GET_ENTITY_SPEED, meP.Handle) > 1f)
			{
				return;
			}
			if (player.WantedLevel > 0)
			{
				if (now >= nextHeatMsg)
				{
					nextHeatMsg = now + 15000;
					Msg("Associate", "Lose the heat first.");
				}
				return;
			}
			handoffStart = now;
			handoffAnim = true;
			Function.Call(Hash.CLEAR_PED_TASKS, associate);
			Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, associate, meP.Handle, 1000);
			Function.Call(Hash.REQUEST_ANIM_DICT, "mp_common");
			Util.RemoveBlip(meetBlip);
			meetBlip = null;
			Log("handoff started");
			return;
		}
		int num2 = now - handoffStart;
		if (handoffAnim && num2 >= 600 && Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, "mp_common"))
		{
			Function.Call(Hash.TASK_PLAY_ANIM, associate, "mp_common", "givetake1_a", 8f, -8f, 2000, 48, 0f, false, false, false);
			handoffAnim = false;
		}
		if (!envelopeGiven && num2 >= 1400)
		{
			envelopeGiven = true;
			if (Util.Exists(envelope))
			{
				Function.Call(Hash.DETACH_ENTITY, envelope, true, true);
				AttachToRightHand(envelope, meP.Handle);
				heldEnvelope = envelope;
				heldUntil = now + 3000;
				envelope = 0;
			}
			Game.Player.Money += payout;
			Msg("Paid", "+$" + payout + ". Contract complete.");
			Log("paid $" + payout + " at " + meet.Name);
		}
		if (num2 >= 2600)
		{
			Function.Call(Hash.REMOVE_ANIM_DICT, "mp_common");
			handoffStart = -1;
			Function.Call(Hash.CLEAR_PED_TASKS, associate);
			if (meetCar != 0 && Util.Exists(meetCar) && Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, meetCar, false))
			{
				Function.Call(Hash.FREEZE_ENTITY_POSITION, meetCar, false);
				Function.Call(Hash.TASK_ENTER_VEHICLE, associate, meetCar, 15000, -1, 1f, 1, 0);
				leavingAssoc = associate;
				leavingCar = meetCar;
				leavingUntil = now + 20000;
			}
			else
			{
				Util.ReleasePed(associate, walkOff: true);
				ReleaseEntity(meetCar);
			}
			associate = (meetCar = 0);
			Clear();
		}
	}

	public override void Background()
	{
		if (heldEnvelope != 0 && Game.GameTime >= heldUntil)
		{
			Util.DeleteEntity(heldEnvelope);
			heldEnvelope = 0;
		}
		if (leavingAssoc == 0)
		{
			return;
		}
		bool flag = !Util.Exists(leavingAssoc) || Util.Dead(leavingAssoc) || !Util.Exists(leavingCar);
		if (!flag && Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, leavingAssoc, leavingCar, false))
		{
			Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, leavingAssoc, leavingCar, 15f, 786603);
			Function.Call(Hash.SET_PED_KEEP_TASK, leavingAssoc, true);
			flag = true;
		}
		if (!flag && Game.GameTime <= leavingUntil)
		{
			return;
		}
		if (Util.Exists(leavingAssoc))
		{
			Entity entity = Entity.FromHandle(leavingAssoc);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		ReleaseEntity(leavingCar);
		leavingAssoc = (leavingCar = 0);
	}

	private int MakeEnvelope(Vector3 p)
	{
		int num = Util.Joaat("prop_cash_envelope_01");
		if (!LoadModel(num, 2000))
		{
			return 0;
		}
		int num2 = Function.Call<int>(Hash.CREATE_OBJECT, num, p.X, p.Y, p.Z + 0.5f, false, false, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num2 != 0)
		{
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num2, true, true);
		}
		return num2;
	}

	private static void AttachToRightHand(int obj, int ped)
	{
		int num = Function.Call<int>(Hash.GET_PED_BONE_INDEX, ped, 57005);
		Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, obj, ped, num, 0.12f, 0.02f, -0.02f, 0f, 0f, 90f, true, true, false, true, 1, true, false);
	}

	private void DropEnvelope()
	{
		Util.DeleteEntity(envelope);
		envelope = 0;
		handoffStart = -1;
	}

	public override void Frame()
	{
		if (phase == Phase.Hunt)
		{
			int num = deadline - Game.GameTime;
			Function.Call(Hash.SET_TEXT_FONT, 4);
			Function.Call(Hash.SET_TEXT_SCALE, 0.6f, 0.6f);
			if (num <= 60000)
			{
				Function.Call(Hash.SET_TEXT_COLOUR, 230, 60, 60, 255);
			}
			else
			{
				Function.Call(Hash.SET_TEXT_COLOUR, 255, 255, 255, 255);
			}
			Function.Call(Hash.SET_TEXT_CENTRE, true);
			Function.Call(Hash.SET_TEXT_OUTLINE);
			Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
			Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "Contract " + Clock(num));
			Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, 0.5f, 0.06f, 0);
		}
	}

	private static void ReleaseEntity(int h)
	{
		if (Util.Exists(h))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, h, false);
			Entity entity = Entity.FromHandle(h);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
	}

	private void ReleaseTarget(bool calmDown)
	{
		if (Util.Exists(target))
		{
			if (calmDown && !Util.Dead(target))
			{
				Function.Call(Hash.STOP_PED_RINGTONE, target);
				Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, target, Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_DEFAULT_HASH, target));
				Function.Call(Hash.SET_PED_KEEP_TASK, target, false);
				if (car != 0 && Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, target, false))
				{
					Function.Call(Hash.FREEZE_ENTITY_POSITION, car, false);
					Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, target, false);
					Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, target, car, 12f, 786603);
					Entity entity = Entity.FromHandle(target);
					if (entity != null)
					{
						entity.MarkAsNoLongerNeeded();
					}
				}
				else
				{
					Util.ReleasePed(target, walkOff: true);
				}
			}
			else
			{
				ReleaseEntity(target);
			}
		}
		if (Util.Exists(briefcase))
		{
			Entity entity2 = Entity.FromHandle(briefcase);
			if (entity2 != null)
			{
				entity2.MarkAsNoLongerNeeded();
			}
		}
		ReleaseEntity(car);
		target = (car = (briefcase = 0));
	}

	private void Fail(string message)
	{
		if (message != null)
		{
			Msg("Contract failed", message);
		}
		Log("fail: " + (message ?? "player dead"));
		RemoveSearch();
		Util.RemoveBlip(targetBlip);
		targetBlip = null;
		Util.RemoveBlip(meetBlip);
		meetBlip = null;
		ReleaseCrew(calmDown: true);
		ReleaseTarget(calmDown: true);
		DropEnvelope();
		if (associate != 0)
		{
			Util.ReleasePed(associate, walkOff: true);
		}
		ReleaseEntity(meetCar);
		associate = (meetCar = 0);
		Clear();
	}

	private void Clear()
	{
		pendingDesc = null;
		target = (car = (briefcase = 0));
		frozen = (snapped = (reacted = false));
		crewCount = 0;
		ringStopAt = (answerEnd = -1);
		phase = Phase.Idle;
	}

	public override void Abort()
	{
		RemoveSearch();
		Util.RemoveBlip(targetBlip);
		Util.RemoveBlip(meetBlip);
		targetBlip = (meetBlip = null);
		for (int i = 0; i < crewCount; i++)
		{
			Util.DeleteEntity(crew[i]);
		}
		crewCount = 0;
		Util.DeleteEntity(briefcase);
		Util.DeleteEntity(target);
		Util.DeleteEntity(car);
		Util.DeleteEntity(associate);
		Util.DeleteEntity(meetCar);
		Util.DeleteEntity(envelope);
		Util.DeleteEntity(heldEnvelope);
		envelope = (heldEnvelope = 0);
		handoffStart = -1;
		if (leavingAssoc != 0)
		{
			Util.DeleteEntity(leavingAssoc);
		}
		if (leavingCar != 0)
		{
			Util.DeleteEntity(leavingCar);
		}
		target = (car = (briefcase = (associate = (meetCar = (leavingAssoc = (leavingCar = 0))))));
		phase = Phase.Idle;
	}

	private void CallCrew()
	{
		int num = backupMin + Util.Rng.Next(backupMax - backupMin + 1);
		Vector3 position = Game.Player.Character.Position;
		Vector3 tPos = Util.Pos(target);
		for (int i = 0; i < num; i++)
		{
			if (crewCount >= 8)
			{
				break;
			}
			int num2 = SpawnCrew(CrewSpot(position, tPos));
			if (num2 != 0)
			{
				crew[crewCount] = num2;
				crewFrozen[crewCount] = true;
				crewCount++;
			}
		}
		crewCame = crewCount > 0;
		Log("crew: " + crewCount + " of " + num + " spawned (" + CrewThemeNames[crewTheme] + ")");
		if (crewCame && crewWarn)
		{
			Msg("Heads up", "Their crew is coming: " + crewCount + ".");
		}
	}

	private Vector3 CrewSpot(Vector3 me, Vector3 tPos)
	{
		float num = tPos.X - me.X;
		float num2 = tPos.Y - me.Y;
		double num3 = Math.Atan2(num2, num);
		double num4 = ((!(Math.Sqrt(num * num + num2 * num2) < 200.0)) ? (Util.Rng.NextDouble() * Math.PI * 2.0) : (num3 + (Util.Rng.NextDouble() - 0.5) * 2.0));
		float num5 = 20f + (float)Util.Rng.NextDouble() * 25f;
		Vector3 vector = new Vector3(tPos.X + (float)Math.Cos(num4) * num5, tPos.Y + (float)Math.Sin(num4) * num5, tPos.Z);
		OutputArgument outputArgument = new OutputArgument();
		if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, vector.X, vector.Y, vector.Z, true, outputArgument, 16))
		{
			Vector3 result = outputArgument.GetResult<Vector3>();
			if (result != Vector3.Zero && Util.Dist2(result, vector) < 25f)
			{
				return result;
			}
		}
		return vector;
	}

	private int SpawnCrew(Vector3 p)
	{
		string chosen;
		int num = PickModel(CrewThemes[crewTheme], out chosen);
		if (num == 0 || !LoadModel(num, 3000))
		{
			return 0;
		}
		int num2 = Function.Call<int>(Hash.CREATE_PED, 4, num, p.X, p.Y, p.Z + 0.5f, 0f, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num2 == 0)
		{
			return 0;
		}
		PrepPed(num2);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num2, true);
		return num2;
	}

	private void StepCrew(int now, Vector3 myPos)
	{
		int handle = Game.Player.Character.Handle;
		for (int i = 0; i < crewCount; i++)
		{
			int num = crew[i];
			if (!Util.Exists(num) || Util.Dead(num))
			{
				continue;
			}
			if (crewFrozen[i])
			{
				if (Util.Dist2(myPos, Util.Pos(num)) < 100f && Util.GroundAndRelease(num))
				{
					crewFrozen[i] = false;
					Function.Call(Hash.GIVE_WEAPON_TO_PED, num, WEAPON_PISTOL, 120, false, true);
					Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, num, HATES_PLAYER);
					Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num, 46, true);
					Function.Call(Hash.CLEAR_PED_TASKS, num);
					Function.Call(Hash.TASK_COMBAT_PED, num, handle, 0, 16);
					Function.Call(Hash.SET_PED_KEEP_TASK, num, true);
				}
			}
			else if (now >= crewRetask && Util.TaskStatus(num, TASK_COMBAT) == 7)
			{
				Function.Call(Hash.TASK_COMBAT_PED, num, handle, 0, 16);
				Function.Call(Hash.SET_PED_KEEP_TASK, num, true);
			}
		}
		if (now >= crewRetask)
		{
			crewRetask = now + 5000;
		}
	}

	private void ReleaseCrew(bool calmDown)
	{
		for (int i = 0; i < crewCount; i++)
		{
			int num = crew[i];
			if (Util.Exists(num))
			{
				if (Util.Dead(num) || !calmDown)
				{
					ReleaseEntity(num);
					continue;
				}
				Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, num, Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_DEFAULT_HASH, num));
				Function.Call(Hash.SET_PED_KEEP_TASK, num, false);
				Util.ReleasePed(num, walkOff: true);
			}
		}
		crewCount = 0;
	}
}
