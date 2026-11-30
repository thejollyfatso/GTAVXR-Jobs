using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class HuntJob : Job
{
	private enum Aware
	{
		Alerted,
		Ready,
		Unaware
	}

	private const string S = "headhunter";

	private readonly float pay;

	private readonly float targetMin;

	private readonly float targetMax;

	private readonly float readyM;

	private readonly float unawareM;

	private readonly int limitMs;

	private readonly int fightChance;

	private readonly int wAlerted;

	private readonly int wReady;

	private readonly int wUnaware;

	private static readonly int WEAPON_PISTOL = Util.Joaat("weapon_pistol");

	private static readonly int HATES_PLAYER = Util.Joaat("HATES_PLAYER");

	private static readonly int TASK_COMBAT = Util.Joaat("SCRIPT_TASK_COMBAT");

	private static readonly int TASK_FLEE = Util.Joaat("SCRIPT_TASK_SMART_FLEE_PED");

	private bool active;

	private int target;

	private Blip blip;

	private Vector3 spot;

	private bool frozen;

	private bool snapped;

	private bool reacted;

	private Aware aware;

	private bool fighter;

	private int deadline;

	private int startHealth;

	private int nextRetask;

	private bool warned3;

	private bool warned1;

	private readonly int backupMin;

	private readonly int backupMax;

	private readonly int backupBonus;

	private static readonly string[] CrewModels = new string[8] { "g_m_y_mexgoon_01", "g_m_y_mexgoon_02", "g_m_y_ballaeast_01", "g_m_y_ballasout_01", "g_m_y_salvagoon_01", "g_m_m_armgoon_01", "g_m_y_lost_01", "g_m_y_korean_01" };

	private const int MaxBackup = 8;

	private readonly int[] crew = new int[8];

	private readonly bool[] crewFrozen = new bool[8];

	private int crewCount;

	private int crewRetask;

	private bool backupCalled;

	public override bool Active => active;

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
		readyM = JobSettings.Num("headhunter", "ReadyMetres", 30f);
		unawareM = JobSettings.Num("headhunter", "UnawareMetres", 5f);
		backupMin = Math.Max(0, Math.Min(8, (int)JobSettings.Num("headhunter", "BackupMin", 1f)));
		backupMax = Math.Max(backupMin, Math.Min(8, (int)JobSettings.Num("headhunter", "BackupMax", 5f)));
		backupBonus = (int)JobSettings.Num("headhunter", "BackupBonus", 500f);
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[hunt] " + s);
	}

	public override string Request()
	{
		if (active)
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
		if (!Util.FindRoadSpot(character.Position, targetMin, targetMax, out var node, out var heading))
		{
			return "No contracts nearby right now. Try again in a bit.";
		}
		float num = heading * (float)Math.PI / 180f;
		Vector3 vector = new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f);
		spot = node + vector * 4f;
		target = Util.SpawnWaitingPed(spot, heading + 90f);
		if (target == 0)
		{
			return "No contracts nearby right now. Try again in a bit.";
		}
		frozen = true;
		snapped = (reacted = false);
		warned3 = (warned1 = false);
		fighter = Util.Rng.Next(100) < fightChance;
		aware = RollAware();
		deadline = Game.GameTime + limitMs;
		startHealth = 0;
		backupCalled = false;
		crewCount = 0;
		try
		{
			blip = Entity.FromHandle(target).AddBlip();
			Function.Call(Hash.SET_BLIP_COLOUR, blip.Handle, 1);
			Function.Call(Hash.SET_BLIP_ROUTE, blip.Handle, true);
			Function.Call(Hash.SET_BLIP_ROUTE_COLOUR, blip.Handle, 1);
			blip.Name = "Target";
		}
		catch (Exception)
		{
		}
		active = true;
		string text = Util.StreetName(spot);
		Log("contract at " + Util.Fmt(spot) + " " + text + ", " + (fighter ? "fight" : "flee") + ", " + aware);
		return "Target spotted" + ((text.Length > 0) ? (" on " + text) : "") + ". You have " + Clock(limitMs) + ".";
	}

	private Aware RollAware()
	{
		int num = wAlerted + wReady + wUnaware;
		if (num <= 0)
		{
			return Aware.Alerted;
		}
		int num2 = Util.Rng.Next(num);
		if (num2 >= wAlerted)
		{
			if (num2 >= wAlerted + wReady)
			{
				return Aware.Unaware;
			}
			return Aware.Ready;
		}
		return Aware.Alerted;
	}

	private static string Clock(int ms)
	{
		int num = Math.Max(0, (ms + 999) / 1000);
		return num / 60 + ":" + (num % 60).ToString("00");
	}

	public override void Update(int now)
	{
		if (!active)
		{
			return;
		}
		Player player = Game.Player;
		Ped character = player.Character;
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
		if (Util.Dead(target))
		{
			Complete();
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
		Vector3 b = Util.Pos(target);
		float num2 = Util.Dist2(position, b);
		if (frozen)
		{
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
					React(now, backupCalled ? "tipped off" : "alerted on approach");
				}
				else
				{
					StartIdle();
				}
			}
		}
		else if (!reacted)
		{
			bool num3 = Function.Call<int>(Hash.GET_ENTITY_HEALTH, target) < startHealth;
			float num4 = ((aware == Aware.Ready) ? readyM : unawareM);
			string text = null;
			if (num3)
			{
				text = "hurt";
			}
			else if (num2 < num4)
			{
				text = "player within " + (int)num4 + " m";
			}
			if (text != null)
			{
				React(now, text);
			}
		}
		else if (now >= nextRetask)
		{
			nextRetask = now + 5000;
			int taskHash = (fighter ? TASK_COMBAT : TASK_FLEE);
			if (Util.TaskStatus(target, taskHash) == 7)
			{
				GiveTask();
			}
		}
	}

	private void StartIdle()
	{
		Vector3 vector = Util.Pos(target);
		Function.Call(Hash.CLEAR_PED_TASKS, target);
		if (Function.Call<bool>(Hash.DOES_SCENARIO_EXIST_IN_AREA, vector.X, vector.Y, vector.Z, 30f, true))
		{
			if (Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, target))
			{
				Function.Call(Hash.TASK_USE_NEAREST_SCENARIO_TO_COORD, target, vector.X, vector.Y, vector.Z, 30f, 0);
			}
			else
			{
				Function.Call(Hash.TASK_USE_NEAREST_SCENARIO_TO_COORD_WARP, target, vector.X, vector.Y, vector.Z, 30f, 0);
			}
			Log("idle: scenario");
		}
		else
		{
			Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, target, "WORLD_HUMAN_STAND_MOBILE", 0, true);
			Log("idle: phone");
		}
	}

	private void React(int now, string why)
	{
		reacted = true;
		Log("react (" + why + "): " + (fighter ? "fight" : "flee"));
		if (fighter)
		{
			Function.Call(Hash.GIVE_WEAPON_TO_PED, target, WEAPON_PISTOL, 120, false, true);
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, target, HATES_PLAYER);
			Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, target, 46, true);
		}
		GiveTask();
		nextRetask = now + 5000;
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

	public override void Frame()
	{
		if (active)
		{
			DrawTimer(deadline - Game.GameTime);
		}
	}

	private static void DrawTimer(int ms)
	{
		Function.Call(Hash.SET_TEXT_FONT, 4);
		Function.Call(Hash.SET_TEXT_SCALE, 0.6f, 0.6f);
		if (ms <= 60000)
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
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "Contract " + Clock(ms));
		Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, 0.5f, 0.06f, 0);
	}

	private void Complete()
	{
		int num = (int)Math.Round(pay) + (backupCalled ? backupBonus : 0);
		Game.Player.Money += num;
		Msg("Target down", "+$" + num + (backupCalled ? (" (with $" + backupBonus + " for the backup)") : "") + ". Contract complete.");
		ReleaseCrew(calmDown: false);
		Log("done: paid $" + num + ", " + Clock(deadline - Game.GameTime) + " left");
		Util.RemoveBlip(blip);
		blip = null;
		try
		{
			Entity entity = Entity.FromHandle(target);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		catch (Exception)
		{
		}
		Clear();
	}

	private void Fail(string message)
	{
		if (message != null)
		{
			Msg("Contract failed", message);
		}
		Log("fail: " + (message ?? "player dead"));
		Util.RemoveBlip(blip);
		blip = null;
		ReleaseCrew(calmDown: true);
		if (Util.Exists(target) && !Util.Dead(target))
		{
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, target, Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_DEFAULT_HASH, target));
			Function.Call(Hash.SET_PED_KEEP_TASK, target, false);
			Util.ReleasePed(target, walkOff: true);
		}
		else if (Util.Exists(target))
		{
			Entity entity = Entity.FromHandle(target);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		Clear();
	}

	public override void Extras(List<PuzzleContact> list)
	{
		if (active && !backupCalled)
		{
			list.Add(new PuzzleContact(1, "Target"));
		}
	}

	public override void CallExtra(int id)
	{
		if (!active || backupCalled || id != 1)
		{
			return;
		}
		backupCalled = true;
		int num = backupMin + Util.Rng.Next(backupMax - backupMin + 1);
		Vector3 position = Game.Player.Character.Position;
		Vector3 tPos = Util.Pos(target);
		for (int i = 0; i < num; i++)
		{
			int num2 = SpawnCrew(CrewSpot(position, tPos));
			if (num2 != 0)
			{
				crew[crewCount] = num2;
				crewFrozen[crewCount] = true;
				crewCount++;
			}
		}
		aware = Aware.Alerted;
		if (!frozen && !reacted)
		{
			React(Game.GameTime, "tipped off");
		}
		Log("backup called: " + crewCount + " of " + num + " spawned");
		Msg("Target tipped off", "They know you're coming and called " + crewCount + " of their crew. Finish it for +$" + backupBonus + ".");
	}

	private Vector3 CrewSpot(Vector3 me, Vector3 tPos)
	{
		float num = tPos.X - me.X;
		float num2 = tPos.Y - me.Y;
		double num3 = Math.Atan2(num2, num);
		double num4 = ((Math.Sqrt(num * num + num2 * num2) < 200.0) ? (num3 + (Util.Rng.NextDouble() - 0.5) * 2.0) : (Util.Rng.NextDouble() * Math.PI * 2.0));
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
		int num = 0;
		for (int i = 0; i < 6; i++)
		{
			if (num != 0)
			{
				break;
			}
			int num2 = Util.Joaat(CrewModels[Util.Rng.Next(CrewModels.Length)]);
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
				return 0;
			}
			Script.Wait(0);
		}
		int num4 = Function.Call<int>(Hash.CREATE_PED, 4, num, p.X, p.Y, p.Z + 0.5f, 0f, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num4 == 0)
		{
			return 0;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num4, true, true);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num4, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, num4, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, num4, 0, false);
		return num4;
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
			if (!Util.Exists(num))
			{
				continue;
			}
			if (Util.Dead(num) || !calmDown)
			{
				Function.Call(Hash.FREEZE_ENTITY_POSITION, num, false);
				Entity entity = Entity.FromHandle(num);
				if (entity != null)
				{
					entity.MarkAsNoLongerNeeded();
				}
			}
			else
			{
				Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, num, Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_DEFAULT_HASH, num));
				Function.Call(Hash.SET_PED_KEEP_TASK, num, false);
				Util.ReleasePed(num, walkOff: true);
			}
		}
		crewCount = 0;
	}

	private void Clear()
	{
		target = 0;
		frozen = (snapped = (reacted = false));
		backupCalled = false;
		crewCount = 0;
		active = false;
	}

	public override void Abort()
	{
		Util.RemoveBlip(blip);
		blip = null;
		for (int i = 0; i < crewCount; i++)
		{
			Util.DeleteEntity(crew[i]);
		}
		crewCount = 0;
		Util.DeleteEntity(target);
		target = 0;
		active = false;
	}
}
