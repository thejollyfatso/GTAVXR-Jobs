using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;
using GTA.Native;

public class TacJob : Job
{
	private enum Phase
	{
		Idle,
		ToVan,
		Entering,
		Inside,
		Leaving
	}

	private class Spot
	{
		public string Name;

		public Vector3 P;

		public float Heading;
	}

	private class Building
	{
		public string Name;

		public Vector3 P;
	}

	private const string S = "tactical";

	private readonly float pay;

	private readonly float vanMin;

	private readonly float vanMax;

	private readonly int guardTotal;

	private readonly int patrolTotal;

	private readonly int control;

	private const int MaxEnemies = 14;

	private const int PartialPay = 500;

	private const int NoBuildingPay = 50;

	private static readonly string[] VanModels = new string[3] { "stockade", "speedo", "baller2" };

	private static readonly string[] DriverModels = new string[2] { "ig_madrazodriver_01", "g_m_m_mexboss_01" };

	private static readonly string[][] Crews = new string[5][]
	{
		new string[3] { "g_m_y_mexgoon_01", "g_m_y_mexgoon_02", "g_m_y_mexgoon_03" },
		new string[2] { "g_m_m_armgoon_01", "g_m_m_armlieut_01" },
		new string[2] { "g_m_m_chigoon_01", "g_m_m_chigoon_02" },
		new string[3] { "g_m_y_lost_01", "g_m_y_lost_02", "g_m_y_lost_03" },
		new string[3] { "s_m_y_blackops_01", "s_m_y_blackops_02", "s_m_y_blackops_03" }
	};

	private static readonly string[] WeaponNames = new string[4] { "weapon_pistol", "weapon_microsmg", "weapon_smg", "weapon_pumpshotgun" };

	private static readonly int HATES_PLAYER = Util.Joaat("HATES_PLAYER");

	private static readonly int TASK_COMBAT = Util.Joaat("SCRIPT_TASK_COMBAT");

	private Phase phase;

	private readonly List<Spot> meetSpots = new List<Spot>();

	private readonly List<Building> buildings = new List<Building>();

	private Spot pickup;

	private int van;

	private int driver;

	private int vanState;

	private bool driverFrozen;

	private Blip pickupBlip;

	private Vector3 returnPos;

	private float returnHeading;

	private Building bldg;

	private readonly List<string> tried = new List<string>();

	private int triesLeft;

	private int interior;

	private int step;

	private int stepAt;

	private int placeStart;

	private int adjustTries;

	private bool pinned;

	private bool entryAdjusted;

	private bool playerFrozen;

	private Vector3 origin;

	private Vector3 entry;

	private readonly int[] enemy = new int[14];

	private readonly int[] enemyHealth = new int[14];

	private readonly int[] enemyAt = new int[14];

	private readonly bool[] enemyChecked = new bool[14];

	private readonly bool[] enemyPatrol = new bool[14];

	private int rejected;

	private bool roomCheck;

	private bool roomCheckLogged;

	private bool collFilter;

	private int enemyCount;

	private int aliveLast;

	private int nextRetask;

	private readonly List<int> themeModels = new List<int>();

	private bool alarm;

	private bool shotFired;

	private bool cleared;

	private bool exitArmed;

	private int pressStart = -1;

	private Blip exitBlip;

	private float arrivedZ;

	private int safetyUntil;

	private bool noCops;

	private int savedMaxWanted = 5;

	private int driveSound = -1;

	private string leaveMsg = string.Empty;

	private int leaveAt;

	private int leavePay;

	private int relocateAt = -1;

	private int relocateCheckAt = -1;

	private int relocateRound;

	private readonly bool[] moved = new bool[14];

	public override bool Active => phase != Phase.Idle;

	public TacJob()
	{
		ContactName = JobSettings.Str("tactical", "ContactName", "Madrazo Special Delivery");
		ContactIndex = Math.Max(0, (int)JobSettings.Num("tactical", "ContactIndex", 44f));
		RequestKey = JobSettings.Key("tactical", "RequestKey");
		pay = JobSettings.Num("tactical", "Pay", 1500f);
		vanMin = JobSettings.Num("tactical", "VanMin", 400f);
		vanMax = Math.Max(vanMin + 100f, JobSettings.Num("tactical", "VanMax", 1500f));
		guardTotal = Math.Max(1, Math.Min(14, (int)JobSettings.Num("tactical", "Guards", 6f)));
		patrolTotal = Math.Max(0, Math.Min(14 - guardTotal, (int)JobSettings.Num("tactical", "Patrollers", 2f)));
		control = (int)JobSettings.Num("tactical", "Control", 51f);
		LoadMeetSpots();
		LoadBuildings();
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[tac] " + s);
	}

	private static string[] ReadLines(string file, string fallback)
	{
		string path = Path.Combine(JobSettings.Dir ?? string.Empty, file);
		try
		{
			if (!File.Exists(path))
			{
				File.WriteAllText(path, fallback);
			}
			return File.ReadAllLines(path);
		}
		catch (Exception)
		{
			return fallback.Split('\n');
		}
	}

	private void LoadMeetSpots()
	{
		string[] array = ReadLines("RydeMe_meetspots.txt", "; Madrazo Cleanup Service meeting spots. One per line: meet, name, x, y, z, heading\r\n; These are the 50 GTA Online Street Dealer spots, copied from Rockstar's own fm_street_dealer script\r\n; (decompiled game scripts). Online-only map changes could leave a spot odd in story mode:\r\n; delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nmeet, Dealer spot 1, 550.90, -1774.52, 28.31, 246.4\r\nmeet, Dealer spot 2, -154.92, 6434.43, 30.92, 223.8\r\nmeet, Dealer spot 3, 400.98, 2635.37, 43.50, 299.4\r\nmeet, Dealer spot 4, 1533.85, 3796.84, 33.46, 292.8\r\nmeet, Dealer spot 5, -1666.64, -1080.02, 12.15, 319.2\r\nmeet, Dealer spot 6, -1560.61, -413.32, 37.10, 144.8\r\nmeet, Dealer spot 7, 819.29, -2988.86, 5.02, 355.4\r\nmeet, Dealer spot 8, 1001.70, -2162.45, 29.57, 262.0\r\nmeet, Dealer spot 9, 1388.97, -1506.08, 57.04, 299.8\r\nmeet, Dealer spot 10, -3054.57, 556.71, 0.66, 89.8\r\nmeet, Dealer spot 11, -72.89, 80.72, 70.62, 339.4\r\nmeet, Dealer spot 12, 198.67, -167.07, 55.32, 339.4\r\nmeet, Dealer spot 13, 814.64, -280.11, 65.46, 12.6\r\nmeet, Dealer spot 14, -237.00, -256.51, 38.12, 12.6\r\nmeet, Dealer spot 15, -493.65, -720.73, 22.92, 178.0\r\nmeet, Dealer spot 16, 156.16, 6656.52, 30.59, 49.2\r\nmeet, Dealer spot 17, 1986.31, 3786.75, 31.28, 121.8\r\nmeet, Dealer spot 18, -685.56, 5762.87, 16.51, 65.8\r\nmeet, Dealer spot 19, 1707.70, 4924.31, 41.08, 320.8\r\nmeet, Dealer spot 20, 1195.31, 2630.47, 36.81, 9.6\r\nmeet, Dealer spot 21, 167.02, 2228.92, 89.79, 51.6\r\nmeet, Dealer spot 22, 2724.01, 1483.07, 23.50, 76.4\r\nmeet, Dealer spot 23, 1594.93, 6452.82, 24.32, 242.8\r\nmeet, Dealer spot 24, -2177.40, 4275.94, 48.12, 236.0\r\nmeet, Dealer spot 25, -2521.25, 2311.79, 32.22, 271.6\r\nmeet, Dealer spot 26, -3162.87, 1115.64, 19.85, 163.4\r\nmeet, Dealer spot 27, -1145.03, -2048.47, 12.22, 302.8\r\nmeet, Dealer spot 28, -1304.32, -1318.85, 3.88, 19.0\r\nmeet, Dealer spot 29, -946.73, 322.08, 70.36, 89.6\r\nmeet, Dealer spot 30, -895.11, -776.62, 14.91, 88.0\r\nmeet, Dealer spot 31, -250.61, -1527.62, 30.56, 225.4\r\nmeet, Dealer spot 32, -601.64, -1026.49, 21.55, 90.0\r\nmeet, Dealer spot 33, 2712.99, 4324.12, 44.85, 236.6\r\nmeet, Dealer spot 34, 726.77, 4169.10, 39.71, 357.4\r\nmeet, Dealer spot 35, 178.33, 3086.26, 42.07, 1.2\r\nmeet, Dealer spot 36, 2351.59, 2524.25, 46.69, 317.2\r\nmeet, Dealer spot 37, 388.99, 799.69, 186.68, 269.6\r\nmeet, Dealer spot 38, 2587.98, 433.68, 107.61, 176.4\r\nmeet, Dealer spot 39, 830.29, -1052.78, 27.67, 185.0\r\nmeet, Dealer spot 40, -759.66, -208.40, 36.27, 121.8\r\nmeet, Dealer spot 41, -43.72, -2015.22, 17.02, 107.6\r\nmeet, Dealer spot 42, 124.02, -1039.88, 28.21, 160.2\r\nmeet, Dealer spot 43, 479.05, -597.55, 27.50, 86.3\r\nmeet, Dealer spot 44, 959.67, 3619.04, 31.67, 89.6\r\nmeet, Dealer spot 45, 2375.90, 3162.99, 47.21, 129.0\r\nmeet, Dealer spot 46, -1505.69, 1526.56, 114.26, 76.4\r\nmeet, Dealer spot 47, 645.74, 242.17, 101.15, 153.8\r\nmeet, Dealer spot 48, 1173.14, -388.29, 70.59, 175.0\r\nmeet, Dealer spot 49, -1801.85, 172.49, 67.77, 248.6\r\nmeet, Dealer spot 50, 3729.26, 4524.87, 21.48, 83.6\r\n");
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
				meetSpots.Add(new Spot
				{
					Name = array2[1].Trim(),
					P = new Vector3(result2, result3, result4),
					Heading = result
				});
			}
		}
		Log("pickup spots: " + meetSpots.Count);
	}

	private void LoadBuildings()
	{
		string[] array = ReadLines("RydeMe_buildings.txt", "; Tactical job buildings. One per line: building, name, x, y, z\r\n; x, y, z is the interior's own origin from GTA V's map data (mloInteriors.json, DurtyFree/gta-v-data-dumps).\r\n; Names are the game's interior names, picked as ordinary buildings: not safehouses, banks, government or police\r\n; buildings, labs or heist locations. Nobody has walked into these. The mod checks each one when it goes in and\r\n; tries another if it doesn't work (see RydeMe.log). Delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nbuilding, v_recycle, -598.11, -1610.67, 26.01\r\nbuilding, v_farmhouse, 2450.32, 4978.82, 45.95\r\nbuilding, v_abattoir, 982.23, -2160.38, 27.72\r\nbuilding, v_strip3, 128.79, -1292.10, 27.89\r\nbuilding, v_rockclub, -558.00, 285.66, 81.18\r\nbuilding, v_hanger, -955.84, -2995.45, 12.96\r\nbuilding, v_bahama, -1395.68, -600.04, 29.75\r\nbuilding, v_factory1, -71.88, 6239.45, 30.05\r\nbuilding, v_factory2, -100.71, 6205.70, 30.05\r\nbuilding, v_factory4, -162.48, 6155.38, 30.05\r\nbuilding, v_chopshop, 479.06, -1316.83, 28.21\r\nbuilding, v_ranch, 1400.00, 1148.32, 114.42\r\nbuilding, v_foundry, 1087.14, -1986.68, 31.21\r\nbuilding, v_hicksbar, 1986.72, 3048.85, 46.23\r\nbuilding, v_cinema, 377.76, -717.53, 13.33\r\nbuilding, v_cinema, 320.59, 264.13, 85.26\r\nbuilding, v_cinema, -1426.09, -244.06, 19.09\r\nbuilding, v_carshowroom, -41.40, -1097.78, 25.42\r\nbuilding, v_sweat, 717.30, -974.43, 23.79\r\nbuilding, po1_08_warehouseint1, 137.33, -3092.66, 6.75\r\nbuilding, po1_08_warehouseint2, 137.06, -3200.04, 8.92\r\nbuilding, v_dockcontrol, 569.46, -3122.85, 17.76\r\nbuilding, v_firedept, 1201.40, -1478.45, 33.86\r\nbuilding, v_firedept, 203.00, -1655.57, 28.80\r\nbuilding, v_faceoffice, -1074.85, -250.40, 36.74\r\nbuilding, v_coroner, 249.72, -1368.73, 33.24\r\n");
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		NumberStyles style = NumberStyles.Float;
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length != 0 && text[0] != ';')
			{
				string[] array2 = text.Split(',');
				if (array2.Length >= 5 && float.TryParse(array2[2].Trim(), style, invariantCulture, out var result) && float.TryParse(array2[3].Trim(), style, invariantCulture, out var result2) && float.TryParse(array2[4].Trim(), style, invariantCulture, out var result3))
				{
					buildings.Add(new Building
					{
						Name = array2[1].Trim(),
						P = new Vector3(result, result2, result3)
					});
				}
			}
		}
		Log("buildings: " + buildings.Count);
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

	private static void PtrCall(Hash native, int handle)
	{
		IntPtr intPtr = Marshal.AllocHGlobal(8);
		try
		{
			Marshal.WriteInt64(intPtr, 0, handle);
			Function.Call(native, intPtr);
		}
		finally
		{
			Marshal.FreeHGlobal(intPtr);
		}
	}

	private static void Del(int h)
	{
		if (Util.Exists(h))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, h, false);
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, false, true);
			PtrCall(Hash.DELETE_ENTITY, h);
			if (Util.Exists(h))
			{
				Function.Call(Hash.SET_ENTITY_VISIBLE, h, false, false);
				Function.Call(Hash.SET_ENTITY_COLLISION, h, false, false);
				PtrCall(Hash.SET_ENTITY_AS_NO_LONGER_NEEDED, h);
			}
		}
	}

	private static void Free(int h)
	{
		if (Util.Exists(h))
		{
			PtrCall(Hash.SET_ENTITY_AS_NO_LONGER_NEEDED, h);
		}
	}

	private static void Help(string text)
	{
		Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
		Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, false, -1);
	}

	private bool ButtonJustPressed()
	{
		return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, control) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, control);
	}

	private bool ButtonDown()
	{
		return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, control) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, control);
	}

	private void CopsOff()
	{
		if (!noCops)
		{
			savedMaxWanted = Function.Call<int>(Hash.GET_MAX_WANTED_LEVEL);
			int num = Function.Call<int>(Hash.PLAYER_ID);
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, num, 0, false);
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, num, false);
			Function.Call(Hash.SET_MAX_WANTED_LEVEL, 0);
			Function.Call(Hash.SET_POLICE_IGNORE_PLAYER, num, true);
			noCops = true;
			Log("wanted level off (max was " + savedMaxWanted + ")");
		}
	}

	private void KeepCopsOff()
	{
		if (noCops)
		{
			int num = Function.Call<int>(Hash.PLAYER_ID);
			if (Function.Call<int>(Hash.GET_PLAYER_WANTED_LEVEL, num) > 0)
			{
				Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, num, 0, false);
				Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, num, false);
			}
			if (Function.Call<int>(Hash.GET_MAX_WANTED_LEVEL) != 0)
			{
				Function.Call(Hash.SET_MAX_WANTED_LEVEL, 0);
			}
		}
	}

	private void CopsOn()
	{
		if (noCops)
		{
			noCops = false;
			try
			{
				Function.Call(Hash.SET_MAX_WANTED_LEVEL, (savedMaxWanted <= 0) ? 5 : savedMaxWanted);
				Function.Call(Hash.SET_POLICE_IGNORE_PLAYER, Function.Call<int>(Hash.PLAYER_ID), false);
			}
			catch (Exception)
			{
			}
			Log("wanted level back on (max " + ((savedMaxWanted <= 0) ? 5 : savedMaxWanted) + ")");
		}
	}

	private void DriveSoundOn()
	{
		if (driveSound < 0)
		{
			driveSound = Function.Call<int>(Hash.GET_SOUND_ID);
			Function.Call(Hash.PLAY_SOUND_FRONTEND, driveSound, "Drive_Loop", "DLC_GR_MOC_Sounds", true);
			Log("drive sound started (id " + driveSound + ")");
		}
	}

	private void DriveSoundOff()
	{
		if (driveSound >= 0)
		{
			try
			{
				Log("drive sound stopped (finished early: " + Function.Call<bool>(Hash.HAS_SOUND_FINISHED, driveSound) + ")");
				Function.Call(Hash.STOP_SOUND, driveSound);
				Function.Call(Hash.RELEASE_SOUND_ID, driveSound);
			}
			catch (Exception)
			{
			}
			driveSound = -1;
		}
	}

	private static float Heading(int ent)
	{
		return Function.Call<float>(Hash.GET_ENTITY_HEADING, ent);
	}

	public override string Request()
	{
		if (phase == Phase.ToVan)
		{
			Fail("Job cancelled.");
			return null;
		}
		if (phase == Phase.Inside)
		{
			LeaveFromInside("Job cancelled. No pay.", Game.GameTime + 1500);
			return null;
		}
		if (phase != Phase.Idle)
		{
			return null;
		}
		if (Util.OnMission())
		{
			return "No jobs during a mission.";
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
			return "No pickup spots (RydeMe_meetspots.txt is empty).";
		}
		if (buildings.Count == 0)
		{
			return "No buildings (RydeMe_buildings.txt is empty).";
		}
		if (!SetUpPickup(character.Position))
		{
			return "No pickups nearby right now. Try again in a bit.";
		}
		phase = Phase.ToVan;
		string text = Util.StreetName(pickup.P);
		Log("pickup: " + pickup.Name + " " + Util.Fmt(pickup.P) + " " + text);
		return "Madrazo's driver is waiting" + ((text.Length <= 0) ? string.Empty : (" on " + text)) + ". Walk up to the vehicle and he'll take you to the job. Pay $" + (int)Math.Round(pay) + ".";
	}

	private bool SetUpPickup(Vector3 from)
	{
		List<Spot> list = new List<Spot>();
		for (int i = 0; i < meetSpots.Count; i++)
		{
			float num = Util.Dist2(from, meetSpots[i].P);
			if (num >= vanMin && num <= vanMax)
			{
				list.Add(meetSpots[i]);
			}
		}
		for (int num2 = list.Count - 1; num2 > 0; num2--)
		{
			int index = Util.Rng.Next(num2 + 1);
			Spot value = list[num2];
			list[num2] = list[index];
			list[index] = value;
		}
		int num3 = 0;
		for (int j = 0; j < list.Count; j++)
		{
			if (num3 >= 6)
			{
				break;
			}
			Spot spot = list[j];
			if (!Util.RoadNear(spot.P, out var node, out var heading) || Util.Dist2(node, spot.P) > 40f)
			{
				continue;
			}
			num3++;
			Vector3 p = node;
			OutputArgument outputArgument = new OutputArgument();
			if (Function.Call<bool>(Hash.GET_POSITION_BY_SIDE_OF_ROAD, node.X, node.Y, node.Z, -1, outputArgument))
			{
				Vector3 result = outputArgument.GetResult<Vector3>();
				if (result != Vector3.Zero && Util.Dist2(result, node) < 12f)
				{
					p = result;
				}
			}
			if (SpawnVan(p, heading))
			{
				if (SpawnDriver(spot))
				{
					pickup = spot;
					vanState = 0;
					driverFrozen = true;
					pickupBlip = Util.SetBlip(null, spot.P, "Special Delivery", 2);
					return true;
				}
				Del(van);
				van = 0;
			}
		}
		return false;
	}

	private bool SpawnVan(Vector3 p, float heading)
	{
		string text = string.Empty;
		int num = 0;
		for (int i = 0; i < 6; i++)
		{
			if (num != 0)
			{
				break;
			}
			text = VanModels[Util.Rng.Next(VanModels.Length)];
			int num2 = Util.Joaat(text);
			if (Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num2))
			{
				num = num2;
			}
		}
		if (num == 0 || !LoadModel(num, 3000))
		{
			return false;
		}
		van = Function.Call<int>(Hash.CREATE_VEHICLE, num, p.X, p.Y, p.Z + 0.5f, heading, false, true, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (van == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, van, true, true);
		if (text == "baller2")
		{
			Function.Call(Hash.SET_VEHICLE_COLOURS, van, 0, 0);
		}
		Function.Call(Hash.SET_VEHICLE_DOORS_LOCKED, van, 2);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, van, true);
		Log("vehicle: " + text);
		return true;
	}

	private bool SpawnDriver(Spot s)
	{
		int num = 0;
		string text = string.Empty;
		for (int i = 0; i < DriverModels.Length; i++)
		{
			if (num != 0)
			{
				break;
			}
			int num2 = Util.Joaat(DriverModels[i]);
			if (LoadModel(num2, 3000))
			{
				num = num2;
				text = DriverModels[i];
			}
		}
		if (num == 0)
		{
			return false;
		}
		driver = Function.Call<int>(Hash.CREATE_PED, 4, num, s.P.X, s.P.Y, s.P.Z + 0.5f, s.Heading, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (driver == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, driver, true, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, driver, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, driver, 0, false);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, driver, true);
		Log("driver: " + text);
		return true;
	}

	public override void Update(int now)
	{
		if (phase == Phase.Idle)
		{
			return;
		}
		try
		{
			Player player = Game.Player;
			Ped character = player.Character;
			if (phase != Phase.ToVan)
			{
				KeepCopsOff();
			}
			switch (phase)
			{
			case Phase.ToVan:
				UpdateToVan(now, player, character);
				break;
			case Phase.Entering:
				UpdateEntering(now, player, character);
				break;
			case Phase.Inside:
				UpdateInside(now, player, character);
				break;
			case Phase.Leaving:
				UpdateLeaving(now, player, character);
				break;
			}
		}
		catch (Exception ex)
		{
			Log(string.Concat("error in ", phase, ": ", ex.GetType().Name, ": ", ex.Message));
			Fail("Something went wrong. Job over.");
		}
	}

	private void UpdateToVan(int now, Player player, Ped meP)
	{
		if (meP == null || !meP.Exists() || player.IsDead)
		{
			Fail(null);
			return;
		}
		if (Util.OnMission())
		{
			Fail("Job cancelled: you're busy.");
			return;
		}
		if (!Util.Exists(van) || Util.Dead(van))
		{
			Fail("The vehicle's gone. Job over.");
			return;
		}
		if (!Util.Exists(driver) || Util.Dead(driver))
		{
			Fail("Madrazo's driver is dead. Job over.");
			return;
		}
		float num = Util.Dist2(meP.Position, pickup.P);
		if (vanState == 0 && num < 150f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, van))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, van, false);
			Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, van, 5f);
			vanState = 1;
		}
		else if (vanState == 1)
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, van, true);
			vanState = 2;
		}
		if (driverFrozen && num < 100f && Util.GroundAndRelease(driver))
		{
			driverFrozen = false;
			Function.Call(Hash.CLEAR_PED_TASKS, driver);
			Function.Call(Hash.SET_ENTITY_HEADING, driver, pickup.Heading);
			Function.Call(Hash.TASK_STAND_STILL, driver, -1);
		}
	}

	public override void Frame()
	{
		int gameTime = Game.GameTime;
		if (phase == Phase.ToVan)
		{
			VanPrompt();
		}
		else if (phase == Phase.Inside)
		{
			InsideFrame(gameTime);
		}
	}

	private void VanPrompt()
	{
		if (vanState != 2 || !Util.Exists(van))
		{
			return;
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (character == null || !character.Exists() || player.IsDead || Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, character.Handle, false))
		{
			return;
		}
		Vector3 position = character.Position;
		if (!(Util.Dist2(position, Util.Pos(van)) < 3.5f) && (!Util.Exists(driver) || !(Util.Dist2(position, Util.Pos(driver)) < 2.5f)))
		{
			return;
		}
		if (player.WantedLevel > 0)
		{
			Help("Lose the heat first.");
			return;
		}
		Help("Press ~INPUT_CONTEXT~ to get in. Madrazo's driver will take you to the job.");
		if (ButtonJustPressed())
		{
			BeginEnter();
		}
	}

	private void BeginEnter()
	{
		Ped character = Game.Player.Character;
		returnPos = character.Position;
		returnHeading = Heading(character.Handle);
		Util.RemoveBlip(pickupBlip);
		pickupBlip = null;
		tried.Clear();
		triesLeft = 3;
		step = 0;
		stepAt = Game.GameTime;
		phase = Phase.Entering;
		CopsOff();
		Log("entering");
	}

	private bool PickBuilding()
	{
		List<Building> list = new List<Building>();
		for (int i = 0; i < buildings.Count; i++)
		{
			if (!tried.Contains(buildings[i].Name + buildings[i].P.X.ToString("0.0")))
			{
				list.Add(buildings[i]);
			}
		}
		if (list.Count == 0)
		{
			return false;
		}
		bldg = list[Util.Rng.Next(list.Count)];
		tried.Add(bldg.Name + bldg.P.X.ToString("0.0"));
		return true;
	}

	private void UpdateEntering(int now, Player player, Ped meP)
	{
		if (meP == null || !meP.Exists() || player.IsDead)
		{
			Fail(null);
			return;
		}
		int handle = meP.Handle;
		switch (step)
		{
		case 0:
			Function.Call(Hash.DO_SCREEN_FADE_OUT, 500);
			DriveSoundOn();
			step = 1;
			stepAt = now;
			break;
		case 1:
			if (Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT) || now - stepAt >= 1500)
			{
				if (!PickBuilding())
				{
					BeginLeave("No building worked out. +$" + 50 + " for your time.", now, 50);
					break;
				}
				Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, true);
				playerFrozen = true;
				origin = bldg.P;
				entry = new Vector3(origin.X, origin.Y, origin.Z + 1f);
				entryAdjusted = false;
				adjustTries = 0;
				enemyCount = 0;
				rejected = 0;
				Function.Call(Hash.REQUEST_COLLISION_AT_COORD, origin.X, origin.Y, origin.Z);
				Function.Call(Hash.SET_ENTITY_COORDS, handle, entry.X, entry.Y, entry.Z, false, false, false, false);
				interior = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, entry.X, entry.Y, entry.Z);
				Log("trying " + bldg.Name + " " + Util.Fmt(origin) + " (tries left " + triesLeft + ")");
				step = 2;
				stepAt = now;
			}
			break;
		case 2:
		{
			Function.Call(Hash.REQUEST_COLLISION_AT_COORD, origin.X, origin.Y, origin.Z);
			bool flag = Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, handle);
			if (interior == 0)
			{
				interior = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, entry.X, entry.Y, entry.Z);
			}
			if (interior == 0 && flag)
			{
				interior = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, handle);
			}
			if (interior != 0 && !pinned)
			{
				Function.Call(Hash.PIN_INTERIOR_IN_MEMORY, interior);
				pinned = true;
			}
			if (flag && interior != 0 && Function.Call<bool>(Hash.IS_INTERIOR_READY, interior))
			{
				if (!LoadCrew())
				{
					BuildingFailed("no guard models");
					break;
				}
				placeStart = now;
				roomCheckLogged = false;
				roomCheck = false;
				collFilter = false;
				Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, false);
				playerFrozen = false;
				step = 3;
				stepAt = now;
			}
			else if (now - stepAt > 7000)
			{
				BuildingFailed((interior != 0) ? "interior never became ready" : "no interior at the origin");
			}
			break;
		}
		case 3:
		{
			Function.Call(Hash.REQUEST_COLLISION_AT_COORD, origin.X, origin.Y, origin.Z);
			if (!entryAdjusted)
			{
				AdjustEntry(handle);
			}
			int num = guardTotal + patrolTotal;
			ValidateEnemies(now);
			if (enemyCount < num && rejected < 40)
			{
				PlaceEnemies(num, now);
			}
			int num2 = now - placeStart;
			if (UncheckedCount() == 0 && (enemyCount >= num || (num2 > 3500 && enemyCount >= 3)))
			{
				step = 4;
				stepAt = now;
			}
			else
			{
				if (num2 <= 9000)
				{
					break;
				}
				if (roomCheck)
				{
					DropUnchecked();
				}
				else
				{
					for (int j = 0; j < enemyCount; j++)
					{
						enemyChecked[j] = true;
					}
				}
				if (enemyCount >= 3)
				{
					step = 4;
					stepAt = now;
					break;
				}
				BuildingFailed("only " + enemyCount + " of " + num + " guards inside (" + rejected + " placed outside the rooms and removed)");
			}
			break;
		}
		case 4:
		{
			ReleaseCrewModels();
			Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, false);
			playerFrozen = false;
			for (int i = 0; i < enemyCount; i++)
			{
				GiveOrders(i);
			}
			Log("player room key " + Function.Call<int>(Hash.GET_ROOM_KEY_FROM_ENTITY, handle) + ", interior " + interior + ", rejected " + rejected);
			arrivedZ = Util.Pos(handle).Z;
			safetyUntil = now + 4000;
			alarm = (shotFired = (cleared = false));
			relocateAt = (relocateCheckAt = -1);
			exitArmed = false;
			pressStart = -1;
			nextRetask = now + 4000;
			aliveLast = CountAlive();
			exitBlip = World.CreateBlip(entry);
			Function.Call(Hash.SET_BLIP_COLOUR, exitBlip.Handle, 3);
			try
			{
				exitBlip.Name = "Exit";
			}
			catch (Exception)
			{
			}
			DriveSoundOff();
			Function.Call(Hash.DO_SCREEN_FADE_IN, 500);
			phase = Phase.Inside;
			Log("inside " + bldg.Name + ": interior " + interior + ", " + enemyCount + " guards (" + patrolCount() + " patrolling)");
			Msg("Clear it out", enemyCount + " hostiles inside. The exit is where you came in (marked on the map).");
			break;
		}
		}
	}

	private int patrolCount()
	{
		return Math.Min(patrolTotal, enemyCount);
	}

	private void BuildingFailed(string why)
	{
		Log("failed " + ((bldg == null) ? "?" : bldg.Name) + ": " + why);
		for (int i = 0; i < enemyCount; i++)
		{
			Del(enemy[i]);
		}
		enemyCount = 0;
		rejected = 0;
		ReleaseCrewModels();
		if (pinned)
		{
			Function.Call(Hash.UNPIN_INTERIOR, interior);
			pinned = false;
		}
		interior = 0;
		triesLeft--;
		if (triesLeft > 0)
		{
			step = 1;
			stepAt = Game.GameTime;
		}
		else
		{
			BeginLeave("Couldn't find a building that worked. +$" + 50 + " for your time.", Game.GameTime, 50);
		}
	}

	private void AdjustEntry(int me)
	{
		if (adjustTries++ > 12)
		{
			entryAdjusted = true;
			Log("entry stays on the origin (no nav mesh answer)");
			return;
		}
		OutputArgument outputArgument = new OutputArgument();
		if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, origin.X, origin.Y, origin.Z, false, outputArgument, 16))
		{
			Vector3 result = outputArgument.GetResult<Vector3>();
			entryAdjusted = true;
			if (!(result == Vector3.Zero) && !(Util.Dist2(result, origin) > 8f) && !(Math.Abs(result.Z - origin.Z) > 4f) && Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, result.X, result.Y, result.Z + 0.5f) == interior)
			{
				entry = new Vector3(result.X, result.Y, result.Z + 0.1f);
				Function.Call(Hash.SET_ENTITY_COORDS, me, entry.X, entry.Y, entry.Z, false, false, false, false);
				Log("entry moved onto the nav mesh " + Util.Fmt(entry));
			}
		}
	}

	private bool LoadCrew()
	{
		themeModels.Clear();
		int num = Util.Rng.Next(Crews.Length);
		for (int i = 0; i < Crews.Length; i++)
		{
			if (themeModels.Count != 0)
			{
				break;
			}
			string[] array = Crews[(num + i) % Crews.Length];
			for (int j = 0; j < array.Length; j++)
			{
				int num2 = Util.Joaat(array[j]);
				if (LoadModel(num2, 3000))
				{
					themeModels.Add(num2);
				}
			}
		}
		return themeModels.Count > 0;
	}

	private void ReleaseCrewModels()
	{
		for (int i = 0; i < themeModels.Count; i++)
		{
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, themeModels[i]);
		}
		themeModels.Clear();
	}

	private void PlaceEnemies(int want, int now)
	{
		for (int i = 0; i < 10; i++)
		{
			if (enemyCount >= want)
			{
				break;
			}
			double num = Util.Rng.NextDouble() * Math.PI * 2.0;
			float num2 = 5f + (float)Util.Rng.NextDouble() * 25f;
			float num3 = entry.X + (float)Math.Cos(num) * num2;
			float num4 = entry.Y + (float)Math.Sin(num) * num2;
			OutputArgument outputArgument = new OutputArgument();
			if (!Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, num3, num4, entry.Z, false, outputArgument, 16))
			{
				continue;
			}
			Vector3 result = outputArgument.GetResult<Vector3>();
			if (result == Vector3.Zero)
			{
				continue;
			}
			float num5 = Util.Dist2(result, entry);
			if (num5 < 5f || num5 > 32f || Math.Abs(result.Z - entry.Z) > 3.5f || Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, result.X, result.Y, result.Z + 0.5f) != interior || (collFilter && Function.Call<int>(Hash.GET_INTERIOR_FROM_COLLISION, result.X, result.Y, result.Z) != interior))
			{
				continue;
			}
			bool flag = false;
			for (int j = 0; j < enemyCount; j++)
			{
				if (flag)
				{
					break;
				}
				if (Util.Dist2(result, Util.Pos(enemy[j])) < 2.5f)
				{
					flag = true;
				}
			}
			if (!flag)
			{
				SpawnEnemy(result, PatrolCount() < patrolTotal, now);
			}
		}
	}

	private void SpawnEnemy(Vector3 q, bool patrol, int now)
	{
		int num = themeModels[Util.Rng.Next(themeModels.Count)];
		int num2 = Function.Call<int>(Hash.CREATE_PED, 4, num, q.X, q.Y, q.Z + 0.3f, (float)(Util.Rng.NextDouble() * 360.0), false, true);
		if (num2 != 0)
		{
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num2, true, true);
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, num2, HATES_PLAYER);
			Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, num2, 0, false);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num2, 0, true);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num2, 5, true);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num2, 46, true);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num2, 1, false);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, num2, 2, false);
			Function.Call(Hash.SET_PED_ACCURACY, num2, 30);
			Function.Call(Hash.SET_PED_ALERTNESS, num2, 3);
			Function.Call(Hash.SET_PED_SEEING_RANGE, num2, 40f);
			Function.Call(Hash.SET_PED_HEARING_RANGE, num2, 80f);
			Function.Call(Hash.SET_PED_HIGHLY_PERCEPTIVE, num2, true);
			int num3 = Util.Joaat(WeaponNames[Util.Rng.Next(WeaponNames.Length)]);
			Function.Call(Hash.GIVE_WEAPON_TO_PED, num2, num3, 250, false, true);
			Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, num2, false);
			enemy[enemyCount] = num2;
			enemyHealth[enemyCount] = Function.Call<int>(Hash.GET_ENTITY_HEALTH, num2);
			enemyAt[enemyCount] = now;
			enemyChecked[enemyCount] = false;
			enemyPatrol[enemyCount] = patrol;
			enemyCount++;
		}
	}

	private int PatrolCount()
	{
		int num = 0;
		for (int i = 0; i < enemyCount; i++)
		{
			if (enemyPatrol[i])
			{
				num++;
			}
		}
		return num;
	}

	private int UncheckedCount()
	{
		int num = 0;
		for (int i = 0; i < enemyCount; i++)
		{
			if (!enemyChecked[i])
			{
				num++;
			}
		}
		return num;
	}

	private void ValidateEnemies(int now)
	{
		int handle = Game.Player.Character.Handle;
		int num = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, handle);
		if (num != 0 && num == interior)
		{
			roomCheck = true;
		}
		if (!roomCheckLogged)
		{
			roomCheckLogged = true;
			collFilter = Function.Call<int>(Hash.GET_INTERIOR_FROM_COLLISION, entry.X, entry.Y, entry.Z) == interior;
			Log("spot filter " + ((!collFilter) ? "off" : "on") + ": collision at the entry belongs to interior " + Function.Call<int>(Hash.GET_INTERIOR_FROM_COLLISION, entry.X, entry.Y, entry.Z));
			Log("room check " + ((!roomCheck) ? "off" : "on") + ": player interior " + num + " of " + interior + ", room key " + Function.Call<int>(Hash.GET_ROOM_KEY_FROM_ENTITY, handle));
		}
		for (int num2 = enemyCount - 1; num2 >= 0; num2--)
		{
			if (!enemyChecked[num2] && roomCheck)
			{
				int num3 = now - enemyAt[num2];
				if (num3 >= 500)
				{
					int num4 = enemy[num2];
					bool flag = Util.Exists(num4);
					int num5 = 0;
					int num6 = 0;
					if (flag)
					{
						num5 = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, num4);
						num6 = Function.Call<int>(Hash.GET_ROOM_KEY_FROM_ENTITY, num4);
						flag = num5 == interior && num6 != 0;
					}
					if (flag)
					{
						enemyChecked[num2] = true;
					}
					else if (num3 >= 1500)
					{
						Log("guard outside the rooms removed (interior " + num5 + " of " + interior + ", room key " + num6 + ")");
						Del(num4);
						for (int i = num2; i < enemyCount - 1; i++)
						{
							enemy[i] = enemy[i + 1];
							enemyHealth[i] = enemyHealth[i + 1];
							enemyAt[i] = enemyAt[i + 1];
							enemyChecked[i] = enemyChecked[i + 1];
							enemyPatrol[i] = enemyPatrol[i + 1];
						}
						enemyCount--;
						rejected++;
					}
				}
			}
		}
	}

	private void DropUnchecked()
	{
		for (int num = enemyCount - 1; num >= 0; num--)
		{
			if (!enemyChecked[num])
			{
				Del(enemy[num]);
				for (int i = num; i < enemyCount - 1; i++)
				{
					enemy[i] = enemy[i + 1];
					enemyHealth[i] = enemyHealth[i + 1];
					enemyAt[i] = enemyAt[i + 1];
					enemyChecked[i] = enemyChecked[i + 1];
					enemyPatrol[i] = enemyPatrol[i + 1];
				}
				enemyCount--;
				rejected++;
			}
		}
	}

	private void GiveOrders(int i)
	{
		int num = enemy[i];
		if (Util.Exists(num))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, num, false);
			Vector3 vector = Util.Pos(num);
			if (enemyPatrol[i])
			{
				Function.Call(Hash.TASK_WANDER_IN_AREA, num, vector.X, vector.Y, vector.Z, 12f, 2f, 3f);
			}
			else
			{
				Function.Call(Hash.TASK_GUARD_CURRENT_POSITION, num, 4f, 10f, true);
			}
			Function.Call(Hash.SET_PED_KEEP_TASK, num, true);
			enemyHealth[i] = Function.Call<int>(Hash.GET_ENTITY_HEALTH, num);
		}
	}

	private int CountAlive()
	{
		int num = 0;
		for (int i = 0; i < enemyCount; i++)
		{
			if (Util.Exists(enemy[i]) && !Util.Dead(enemy[i]))
			{
				num++;
			}
		}
		return num;
	}

	private bool SpotNearPlayer(Vector3 p, out Vector3 spot)
	{
		spot = Vector3.Zero;
		for (int i = 0; i < 20; i++)
		{
			double num = Util.Rng.NextDouble() * Math.PI * 2.0;
			float num2 = 10f + (float)Util.Rng.NextDouble() * 15f;
			float num3 = p.X + (float)Math.Cos(num) * num2;
			float num4 = p.Y + (float)Math.Sin(num) * num2;
			OutputArgument outputArgument = new OutputArgument();
			if (!Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, num3, num4, p.Z, false, outputArgument, 16))
			{
				continue;
			}
			Vector3 result = outputArgument.GetResult<Vector3>();
			if (result == Vector3.Zero)
			{
				continue;
			}
			float num5 = Util.Dist2(result, p);
			if (num5 < 6f || num5 > 28f || Math.Abs(result.Z - p.Z) > 3.5f || Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, result.X, result.Y, result.Z + 0.5f) != interior || (collFilter && Function.Call<int>(Hash.GET_INTERIOR_FROM_COLLISION, result.X, result.Y, result.Z) != interior))
			{
				continue;
			}
			bool flag = false;
			for (int j = 0; j < enemyCount; j++)
			{
				if (flag)
				{
					break;
				}
				if (Util.Exists(enemy[j]) && Util.Dist2(result, Util.Pos(enemy[j])) < 2.5f)
				{
					flag = true;
				}
			}
			if (!flag)
			{
				spot = result;
				return true;
			}
		}
		return false;
	}

	private void Relocate(int now, Ped meP)
	{
		Vector3 position = meP.Position;
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < enemyCount; i++)
		{
			int num3 = enemy[i];
			if (Util.Exists(num3) && !Util.Dead(num3) && (relocateRound <= 0 || moved[i]))
			{
				if (!SpotNearPlayer(position, out var spot))
				{
					num2++;
					continue;
				}
				Function.Call(Hash.SET_ENTITY_COORDS, num3, spot.X, spot.Y, spot.Z, false, false, false, false);
				moved[i] = true;
				num++;
			}
		}
		Log("Target round " + (relocateRound + 1) + ": moved " + num + ((num2 <= 0) ? string.Empty : (", no spot for " + num2)));
		if (relocateRound == 0)
		{
			Msg("Site", "They know where you are. " + CountAlive() + " left.");
		}
		RaiseAlarm("Target called");
		if (num > 0 && roomCheck)
		{
			relocateCheckAt = now + 1500;
		}
	}

	private void CheckRelocated(int now, Ped meP)
	{
		int num = 0;
		for (int i = 0; i < enemyCount; i++)
		{
			if (moved[i])
			{
				int num2 = enemy[i];
				if (!Util.Exists(num2) || Util.Dead(num2) || (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, num2) == interior && Function.Call<int>(Hash.GET_ROOM_KEY_FROM_ENTITY, num2) != 0))
				{
					moved[i] = false;
				}
				else
				{
					num++;
				}
			}
		}
		Log("Target check: " + num + " still outside the rooms");
		if (num > 0 && ++relocateRound < 3)
		{
			Relocate(now, meP);
		}
	}

	private void RaiseAlarm(string why)
	{
		alarm = true;
		Log("alarm: " + why);
		int handle = Game.Player.Character.Handle;
		for (int i = 0; i < enemyCount; i++)
		{
			int num = enemy[i];
			if (Util.Exists(num) && !Util.Dead(num))
			{
				Function.Call(Hash.CLEAR_PED_TASKS, num);
				Function.Call(Hash.TASK_COMBAT_PED, num, handle, 0, 16);
				Function.Call(Hash.SET_PED_KEEP_TASK, num, true);
			}
		}
	}

	private void UpdateInside(int now, Player player, Ped meP)
	{
		if (meP == null || !meP.Exists() || player.IsDead)
		{
			Fail("You didn't make it out. No pay.");
			return;
		}
		if (Util.OnMission())
		{
			Fail("Job cancelled: you're busy.");
			return;
		}
		Vector3 position = meP.Position;
		if (now < safetyUntil && position.Z < arrivedZ - 3f)
		{
			Log("fell through " + bldg.Name + " (z " + position.Z.ToString("0.0") + ")");
			BeginLeave("That building didn't load properly. You're back outside.", now);
			return;
		}
		if (Util.Dist2(position, origin) > 160f)
		{
			Fail("You left the site. No pay.");
			return;
		}
		if (!cleared && relocateAt >= 0 && now >= relocateAt)
		{
			relocateAt = -1;
			Relocate(now, meP);
		}
		if (!cleared && relocateCheckAt >= 0 && now >= relocateCheckAt)
		{
			relocateCheckAt = -1;
			CheckRelocated(now, meP);
		}
		int num = CountAlive();
		if (num < aliveLast)
		{
			if (num > 0)
			{
				Msg("Site", num + " left.");
			}
			aliveLast = num;
		}
		if (!cleared && num == 0)
		{
			cleared = true;
			Log("cleared " + bldg.Name + ", $" + (int)Math.Round(pay) + " on the way out");
			Msg("Site clear", "Get out to get paid ($" + (int)Math.Round(pay) + "). The exit is where you came in.");
		}
		else
		{
			if (cleared)
			{
				return;
			}
			if (!alarm)
			{
				string text = null;
				if (shotFired)
				{
					text = "shots fired";
				}
				for (int i = 0; i < enemyCount; i++)
				{
					if (text != null)
					{
						break;
					}
					int num2 = enemy[i];
					if (!Util.Exists(num2))
					{
						continue;
					}
					if (Util.Dead(num2))
					{
						text = "a guard went down";
						continue;
					}
					if (Function.Call<int>(Hash.GET_ENTITY_HEALTH, num2) < enemyHealth[i])
					{
						text = "a guard was hurt";
						continue;
					}
					if (Function.Call<bool>(Hash.IS_PED_IN_COMBAT, num2, meP.Handle))
					{
						text = "a guard saw the player";
						continue;
					}
					float num3 = Util.Dist2(Util.Pos(num2), position);
					if (num3 < 5f)
					{
						text = "player right next to a guard";
					}
					else if (num3 < 30f && Function.Call<bool>(Hash.CAN_PED_SEE_HATED_PED, num2, meP.Handle))
					{
						text = "a guard has line of sight (" + (int)num3 + " m)";
					}
				}
				if (text != null)
				{
					RaiseAlarm(text);
					nextRetask = now + 4000;
				}
			}
			else
			{
				if (now < nextRetask)
				{
					return;
				}
				nextRetask = now + 4000;
				for (int j = 0; j < enemyCount; j++)
				{
					int num4 = enemy[j];
					if (Util.Exists(num4) && !Util.Dead(num4) && Util.TaskStatus(num4, TASK_COMBAT) == 7)
					{
						Function.Call(Hash.TASK_COMBAT_PED, num4, meP.Handle, 0, 16);
						Function.Call(Hash.SET_PED_KEEP_TASK, num4, true);
					}
				}
			}
		}
	}

	private void InsideFrame(int now)
	{
		Ped character = Game.Player.Character;
		if (character == null || !character.Exists())
		{
			return;
		}
		if (Function.Call<bool>(Hash.IS_PED_SHOOTING, character.Handle))
		{
			shotFired = true;
		}
		Vector3 position = character.Position;
		float num = Util.Dist2(position, entry);
		Function.Call(Hash.DRAW_MARKER, 1, entry.X, entry.Y, entry.Z, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 0.5f, 93, 182, 229, 120, false, false, 2, false, 0, 0, false);
		if (!exitArmed)
		{
			if (num > 2f)
			{
				exitArmed = true;
			}
			return;
		}
		if (num > 1f)
		{
			pressStart = -1;
			return;
		}
		Help("Press ~INPUT_CONTEXT~ to leave.");
		if (ButtonDown())
		{
			if (pressStart < 0)
			{
				pressStart = now;
			}
		}
		else if (pressStart >= 0)
		{
			pressStart = -1;
			LeaveFromInside("You left the site. No pay.", now);
		}
	}

	public override void Extras(List<PuzzleContact> list)
	{
		if (phase == Phase.Inside)
		{
			list.Add(new PuzzleContact(1, "Leave Site"));
		}
		if (phase == Phase.Inside && !cleared && CountAlive() > 0)
		{
			list.Add(new PuzzleContact(2, "Target"));
		}
	}

	public override void CallExtra(int id)
	{
		if (phase != Phase.Inside)
		{
			return;
		}
		switch (id)
		{
		case 2:
			if (!cleared)
			{
				Log("Target called: moving " + CountAlive() + " guards near the player");
				for (int i = 0; i < 14; i++)
				{
					moved[i] = false;
				}
				relocateRound = 0;
				relocateCheckAt = -1;
				relocateAt = Game.GameTime + 800;
			}
			break;
		case 1:
			Log("Leave Site called");
			LeaveFromInside("You left the site. No pay.", Game.GameTime + 1500);
			break;
		}
	}

	private void LeaveFromInside(string noPayMsg, int at)
	{
		int num = (int)Math.Round(pay);
		int num2 = enemyCount - CountAlive();
		if (cleared)
		{
			BeginLeave("Back at the vehicle. +$" + num + ".", at, num);
		}
		else if (num2 > 0)
		{
			BeginLeave("The rest got away. +$" + 500 + ".", at, 500);
		}
		else
		{
			BeginLeave(noPayMsg, at, 0);
		}
	}

	private void BeginLeave(string message, int at)
	{
		BeginLeave(message, at, 0);
	}

	private void BeginLeave(string message, int at, int amount)
	{
		if (phase != Phase.Leaving)
		{
			leavePay = amount;
			leaveMsg = message;
			leaveAt = at;
			step = 0;
			phase = Phase.Leaving;
			Log("leaving: " + message);
		}
	}

	private void UpdateLeaving(int now, Player player, Ped meP)
	{
		if (meP == null || !meP.Exists() || player.IsDead)
		{
			Fail(null);
		}
		else
		{
			if (now < leaveAt)
			{
				return;
			}
			int handle = meP.Handle;
			switch (step)
			{
			case 0:
				Function.Call(Hash.DO_SCREEN_FADE_OUT, 500);
				DriveSoundOn();
				step = 1;
				stepAt = now;
				break;
			case 1:
				if (Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT) || now - stepAt >= 1500)
				{
					Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, true);
					playerFrozen = true;
					Function.Call(Hash.REQUEST_COLLISION_AT_COORD, returnPos.X, returnPos.Y, returnPos.Z);
					Function.Call(Hash.SET_ENTITY_COORDS, handle, returnPos.X, returnPos.Y, returnPos.Z + 0.3f, false, false, false, false);
					Function.Call(Hash.SET_ENTITY_HEADING, handle, returnHeading);
					step = 2;
					stepAt = now;
				}
				break;
			case 2:
				Function.Call(Hash.REQUEST_COLLISION_AT_COORD, returnPos.X, returnPos.Y, returnPos.Z);
				if (Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, handle) || now - stepAt >= 5000)
				{
					Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, false);
					playerFrozen = false;
					DriveSoundOff();
					Function.Call(Hash.DO_SCREEN_FADE_IN, 500);
					if (leavePay > 0)
					{
						Game.Player.Money += leavePay;
						Log("paid $" + leavePay);
					}
					Finish(leaveMsg);
				}
				break;
			}
		}
	}

	private void ClearEnemies()
	{
		for (int i = 0; i < enemyCount; i++)
		{
			if (Util.Exists(enemy[i]) && !Util.Dead(enemy[i]))
			{
				Del(enemy[i]);
			}
			else
			{
				Free(enemy[i]);
			}
		}
		enemyCount = 0;
	}

	private void ReleaseVehicle()
	{
		if (Util.Exists(driver) && !Util.Dead(driver))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, driver, false);
			Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, driver, false);
			Function.Call(Hash.CLEAR_PED_TASKS, driver);
			Function.Call(Hash.TASK_WANDER_STANDARD, driver, 10f, 10);
		}
		Free(driver);
		if (Util.Exists(van))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, van, false);
		}
		Free(van);
		driver = (van = 0);
	}

	private void CleanUp()
	{
		ClearEnemies();
		ReleaseCrewModels();
		if (pinned)
		{
			Function.Call(Hash.UNPIN_INTERIOR, interior);
			pinned = false;
		}
		interior = 0;
		Util.RemoveBlip(pickupBlip);
		Util.RemoveBlip(exitBlip);
		pickupBlip = (exitBlip = null);
		ReleaseVehicle();
		DriveSoundOff();
		CopsOn();
		phase = Phase.Idle;
	}

	private void Finish(string message)
	{
		if (message != null)
		{
			Msg("Job over", message);
		}
		Log("finish: " + (message ?? "-"));
		CleanUp();
	}

	private void Fail(string message)
	{
		if (message != null)
		{
			Msg("Job failed", message);
		}
		Log("fail: " + (message ?? "player dead"));
		Ped character = Game.Player.Character;
		if (playerFrozen && character != null && character.Exists())
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, character.Handle, false);
		}
		playerFrozen = false;
		if (Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT) || Function.Call<bool>(Hash.IS_SCREEN_FADING_OUT))
		{
			Function.Call(Hash.DO_SCREEN_FADE_IN, 500);
		}
		CleanUp();
	}

	public override void Abort()
	{
		for (int i = 0; i < enemyCount; i++)
		{
			Del(enemy[i]);
		}
		enemyCount = 0;
		Util.RemoveBlip(pickupBlip);
		Util.RemoveBlip(exitBlip);
		pickupBlip = (exitBlip = null);
		if (pinned)
		{
			try
			{
				Function.Call(Hash.UNPIN_INTERIOR, interior);
			}
			catch (Exception)
			{
			}
			pinned = false;
		}
		Del(driver);
		Del(van);
		driver = (van = 0);
		if (playerFrozen)
		{
			try
			{
				Function.Call(Hash.FREEZE_ENTITY_POSITION, Game.Player.Character.Handle, false);
			}
			catch (Exception)
			{
			}
			playerFrozen = false;
		}
		try
		{
			Function.Call(Hash.DO_SCREEN_FADE_IN, 200);
		}
		catch (Exception)
		{
		}
		DriveSoundOff();
		CopsOn();
		phase = Phase.Idle;
	}
}
