using System;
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
					React(now, "alerted on approach");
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
		int num = (int)Math.Round(pay);
		Game.Player.Money += num;
		Msg("Target down", "+$" + num + ". Contract complete.");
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

	private void Clear()
	{
		target = 0;
		frozen = (snapped = (reacted = false));
		active = false;
	}

	public override void Abort()
	{
		Util.RemoveBlip(blip);
		blip = null;
		Util.DeleteEntity(target);
		target = 0;
		active = false;
	}
}
