using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public static class Util
{
	public static readonly Random Rng = new Random();

	public const int NodeHighway = 64;

	public static readonly string[] CivilianModels = new string[20]
	{
		"a_m_y_business_01", "a_f_y_business_01", "a_m_m_business_01", "a_f_y_business_02", "a_m_y_hipster_01", "a_f_y_hipster_01", "a_m_y_hipster_02", "a_f_y_hipster_02", "a_m_m_bevhills_01", "a_f_m_bevhills_01",
		"a_m_y_vinewood_01", "a_f_y_vinewood_01", "a_m_y_downtown_01", "a_f_y_tourist_01", "a_m_m_tourist_01", "a_f_y_eastsa_01", "a_m_y_genstreet_01", "a_f_y_genhot_01", "a_m_m_socenlat_01", "a_f_m_downtown_01"
	};

	public static void Log(string s)
	{
		if (!JobSettings.LogOn || JobSettings.LogPath == null)
		{
			return;
		}
		try
		{
			FileInfo fileInfo = new FileInfo(JobSettings.LogPath);
			if (fileInfo.Exists && fileInfo.Length > 524288)
			{
				File.Delete(JobSettings.LogPath);
			}
			File.AppendAllText(JobSettings.LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n");
		}
		catch (Exception)
		{
		}
	}

	public static void Msg(string sender, string subject, string text)
	{
		try
		{
			Notification.Show(NotificationIcon.Default, sender, subject, text);
		}
		catch (Exception)
		{
		}
	}

	public static bool Exists(int h)
	{
		return h != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h);
	}

	public static bool Dead(int h)
	{
		return Function.Call<bool>(Hash.IS_ENTITY_DEAD, h, false);
	}

	public static Vector3 Pos(int h)
	{
		return Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, h, true);
	}

	public static float Dist2(Vector3 a, Vector3 b)
	{
		float num = a.X - b.X;
		float num2 = a.Y - b.Y;
		return (float)Math.Sqrt(num * num + num2 * num2);
	}

	public static string Fmt(Vector3 v)
	{
		return "(" + v.X.ToString("0") + ", " + v.Y.ToString("0") + ", " + v.Z.ToString("0") + ")";
	}

	public static bool OnMission()
	{
		return Function.Call<bool>(Hash.GET_MISSION_FLAG);
	}

	public static int TaskStatus(int ped, int taskHash)
	{
		return Function.Call<int>(Hash.GET_SCRIPT_TASK_STATUS, ped, taskHash);
	}

	public static int Joaat(string s)
	{
		uint num = 0u;
		string text = s.ToLowerInvariant();
		for (int i = 0; i < text.Length; i++)
		{
			num += text[i];
			num += num << 10;
			num ^= num >> 6;
		}
		num += num << 3;
		num ^= num >> 11;
		return (int)(num + (num << 15));
	}

	public static int DrivenCar()
	{
		int handle = Game.Player.Character.Handle;
		if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false))
		{
			return 0;
		}
		int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false);
		if (num == 0 || Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, num, -1, false) != handle)
		{
			return 0;
		}
		int num2 = Function.Call<int>(Hash.GET_ENTITY_MODEL, num);
		if (!Function.Call<bool>(Hash.IS_THIS_MODEL_A_CAR, num2))
		{
			return 0;
		}
		if (!Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, num, false))
		{
			return 0;
		}
		return num;
	}

	public static bool RoadNear(Vector3 p, out Vector3 node, out float heading)
	{
		return RoadNear(p, 3f, out node, out heading);
	}

	public static bool RoadNear(Vector3 p, float zMult, out Vector3 node, out float heading)
	{
		node = Vector3.Zero;
		heading = 0f;
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		OutputArgument outputArgument3 = new OutputArgument();
		if (!Function.Call<bool>(Hash.GET_NTH_CLOSEST_VEHICLE_NODE_WITH_HEADING, p.X, p.Y, p.Z, 1, outputArgument, outputArgument2, outputArgument3, 0, zMult, 0f))
		{
			return false;
		}
		node = outputArgument.GetResult<Vector3>();
		heading = outputArgument2.GetResult<float>();
		return node != Vector3.Zero;
	}

	public static int NodeFlags(Vector3 p)
	{
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		if (!Function.Call<bool>(Hash.GET_VEHICLE_NODE_PROPERTIES, p.X, p.Y, p.Z, outputArgument, outputArgument2))
		{
			return -1;
		}
		return outputArgument2.GetResult<int>();
	}

	public static bool PavementNear(Vector3 p, float maxDist, out Vector3 spot)
	{
		spot = Vector3.Zero;
		OutputArgument outputArgument = new OutputArgument();
		if (!Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, p.X, p.Y, p.Z, true, outputArgument, 16))
		{
			return false;
		}
		Vector3 result = outputArgument.GetResult<Vector3>();
		if (result == Vector3.Zero || Dist2(result, p) > maxDist)
		{
			return false;
		}
		spot = result;
		return true;
	}

	public static bool FindRoadSpot(Vector3 from, float min, float max, out Vector3 node, out float heading)
	{
		return FindRoadSpot(from, min, max, 0, out node, out heading);
	}

	public static bool FindRoadSpot(Vector3 from, float min, float max, int avoidFlags, out Vector3 node, out float heading)
	{
		node = Vector3.Zero;
		heading = 0f;
		int num = ((avoidFlags == 0) ? 40 : 80);
		for (int i = 0; i < num; i++)
		{
			double num2 = Rng.NextDouble() * Math.PI * 2.0;
			float num3 = min + (float)Rng.NextDouble() * (max - min);
			Vector3 p = new Vector3(from.X + (float)Math.Cos(num2) * num3, from.Y + (float)Math.Sin(num2) * num3, from.Z);
			if (!RoadNear(p, out var node2, out var heading2))
			{
				continue;
			}
			float num4 = Dist2(from, node2);
			if (num4 < min || num4 > max)
			{
				continue;
			}
			if (avoidFlags != 0)
			{
				int num5 = NodeFlags(node2);
				if (num5 < 0 || (num5 & avoidFlags) != 0)
				{
					continue;
				}
			}
			node = node2;
			heading = heading2;
			return true;
		}
		return false;
	}

	public static string StreetName(Vector3 p)
	{
		try
		{
			OutputArgument outputArgument = new OutputArgument();
			OutputArgument outputArgument2 = new OutputArgument();
			Function.Call(Hash.GET_STREET_NAME_AT_COORD, p.X, p.Y, p.Z, outputArgument, outputArgument2);
			int result = outputArgument.GetResult<int>();
			if (result == 0)
			{
				return string.Empty;
			}
			string text = Function.Call<string>(Hash.GET_STREET_NAME_FROM_HASH_KEY, result);
			return text ?? string.Empty;
		}
		catch (Exception)
		{
			return string.Empty;
		}
	}

	public static Blip SetBlip(Blip old, Vector3 p, string name, int colour)
	{
		RemoveBlip(old);
		Blip blip = World.CreateBlip(p);
		Function.Call(Hash.SET_BLIP_COLOUR, blip.Handle, colour);
		Function.Call(Hash.SET_BLIP_ROUTE, blip.Handle, true);
		Function.Call(Hash.SET_BLIP_ROUTE_COLOUR, blip.Handle, colour);
		try
		{
			blip.Name = name;
		}
		catch (Exception)
		{
		}
		return blip;
	}

	public static void RemoveBlip(Blip blip)
	{
		if (blip == null)
		{
			return;
		}
		try
		{
			Function.Call(Hash.SET_BLIP_ROUTE, blip.Handle, false);
			blip.Delete();
		}
		catch (Exception)
		{
		}
	}

	public static int SpawnWaitingPed(Vector3 spot, float heading)
	{
		int num = 0;
		for (int i = 0; i < 5; i++)
		{
			if (num != 0)
			{
				break;
			}
			int num2 = Joaat(CivilianModels[Rng.Next(CivilianModels.Length)]);
			if (Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num2))
			{
				num = num2;
			}
		}
		if (num == 0)
		{
			return 0;
		}
		Function.Call(Hash.REQUEST_MODEL, num);
		int num3 = Game.GameTime + 3000;
		while (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, num))
		{
			if (Game.GameTime > num3)
			{
				Log("ped model didn't load");
				return 0;
			}
			Script.Wait(0);
		}
		int num4 = Function.Call<int>(Hash.CREATE_PED, 4, num, spot.X, spot.Y, spot.Z + 0.5f, heading, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num4 == 0)
		{
			Log("CREATE_PED failed");
			return 0;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num4, true, true);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num4, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, num4, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, num4, 0, false);
		Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, num4, "WORLD_HUMAN_STAND_MOBILE", 0, true);
		return num4;
	}

	public static bool GroundAndRelease(int ped)
	{
		if (!Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, ped))
		{
			return false;
		}
		Vector3 vector = Pos(ped);
		OutputArgument outputArgument = new OutputArgument();
		if (Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, vector.X, vector.Y, vector.Z + 2f, outputArgument, false, false))
		{
			float result = outputArgument.GetResult<float>();
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, ped, vector.X, vector.Y, result + 1f, false, false, false);
		}
		Function.Call(Hash.FREEZE_ENTITY_POSITION, ped, false);
		Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, ped, "WORLD_HUMAN_STAND_MOBILE", 0, true);
		return true;
	}

	public static void ReleasePed(int ped, bool walkOff)
	{
		if (ped == 0 || !Exists(ped))
		{
			return;
		}
		try
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, ped, false);
			Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, false);
			if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false))
			{
				Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, ped, 0, 0);
			}
			else if (walkOff)
			{
				Function.Call(Hash.TASK_WANDER_STANDARD, ped, 10f, 10);
			}
			else
			{
				Function.Call(Hash.CLEAR_PED_TASKS, ped);
			}
			Entity entity = Entity.FromHandle(ped);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		catch (Exception)
		{
		}
	}

	public static void DeleteEntity(int h)
	{
		if (!Exists(h))
		{
			return;
		}
		try
		{
			Entity entity = Entity.FromHandle(h);
			if (entity != null)
			{
				entity.IsPositionFrozen = false;
				entity.Delete();
			}
		}
		catch (Exception)
		{
		}
	}
}
