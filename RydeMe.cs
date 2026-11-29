using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public class RydeMe : Script
{
	private enum State
	{
		Idle,
		ToPickup,
		Boarding,
		Routing,
		InRide,
		Exiting
	}

	private string contactName = "RydeMe";

	private int contactIndex = 40;

	private Keys requestKey;

	private float baseFare = 15f;

	private float perKm = 10f;

	private float pickupMin = 150f;

	private float pickupMax = 800f;

	private float dropoffMin = 600f;

	private float dropoffMax = 3000f;

	private int outOfCarMs = 20000;

	private bool log = true;

	private static readonly string[] RiderModels = new string[20]
	{
		"a_m_y_business_01", "a_f_y_business_01", "a_m_m_business_01", "a_f_y_business_02", "a_m_y_hipster_01", "a_f_y_hipster_01", "a_m_y_hipster_02", "a_f_y_hipster_02", "a_m_m_bevhills_01", "a_f_m_bevhills_01",
		"a_m_y_vinewood_01", "a_f_y_vinewood_01", "a_m_y_downtown_01", "a_f_y_tourist_01", "a_m_m_tourist_01", "a_f_y_eastsa_01", "a_m_y_genstreet_01", "a_f_y_genhot_01", "a_m_m_socenlat_01", "a_f_m_downtown_01"
	};

	private State state;

	private readonly Random rng = new Random();

	private string dir;

	private string logPath;

	private int nextJobTick;

	private int rider;

	private int jobVeh;

	private Blip blip;

	private Vector3 pickup;

	private Vector3 pickupNode;

	private Vector3 dropoff;

	private bool frozen;

	private bool snapped;

	private int seat;

	private int boardTries;

	private int outOfCarSince = -1;

	private int riderOutSince = -1;

	private int stateSince;

	private float routeMeters;

	private int fare;

	private string dropStreet;

	private int rideStart;

	private int estimateMs;

	private int collisions;

	private int overSpeedMs;

	private float topSpeed;

	private float bodyAtStart;

	private bool wasColliding;

	private static readonly int HashFlashhand = Joaat("cellphone_flashhand");

	private static readonly int HashAppContacts = Joaat("appcontacts");

	private const int CONTROL_PHONE_SELECT = 176;

	private static readonly int TASK_ENTER = Joaat("SCRIPT_TASK_ENTER_VEHICLE");

	private int movieModel;

	private int movieHandle;

	private bool selectWasDown;

	private int selectQuery = -1;

	private int dialSound = -1;

	private int answerAt = -1;

	private int closeAt = -1;

	private int hideNoteAt = -1;

	private int callScaleform;

	public RydeMe()
	{
		base.Interval = 0;
		LoadSettings();
		base.Tick += OnTick;
		base.KeyDown += OnKeyDown;
		base.Aborted += OnAborted;
		Log("loaded, contact '" + contactName + "' at index " + contactIndex);
	}

	private void LoadSettings()
	{
		try
		{
			dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTAVXR Mods");
			Directory.CreateDirectory(dir);
			logPath = Path.Combine(dir, "RydeMe.log");
			string path = Path.Combine(dir, "RydeMe.ini");
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "; RydeMe settings. Edit and restart the game to apply.\r\n[Settings]\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff)\r\nBaseFare=15\r\nPerKm=10\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n");
			}
			string[] array = File.ReadAllLines(path);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 0 || text[0] == ';' || text[0] == '[')
				{
					continue;
				}
				int num = text.IndexOf('=');
				if (num <= 0)
				{
					continue;
				}
				string text2 = text.Substring(0, num).Trim().ToLowerInvariant();
				string text3 = text.Substring(num + 1).Trim();
				try
				{
					if (text2 == null)
					{
						continue;
					}
					switch (text2.Length)
					{
					case 10:
						switch (text2[8])
						{
						case 'e':
							if (text2 == "requestkey")
							{
								requestKey = (Keys)Enum.Parse(typeof(Keys), text3, ignoreCase: true);
							}
							break;
						case 'i':
							if (text2 == "dropoffmin")
							{
								dropoffMin = F(text3, 600f);
							}
							break;
						case 'a':
							if (text2 == "dropoffmax")
							{
								dropoffMax = F(text3, 3000f);
							}
							break;
						}
						break;
					case 9:
						switch (text2[7])
						{
						case 'i':
							if (text2 == "pickupmin")
							{
								pickupMin = F(text3, 150f);
							}
							break;
						case 'a':
							if (text2 == "pickupmax")
							{
								pickupMax = F(text3, 800f);
							}
							break;
						}
						break;
					case 11:
						if (text2 == "contactname" && text3.Length > 0)
						{
							contactName = text3;
						}
						break;
					case 12:
						if (text2 == "contactindex")
						{
							contactIndex = Math.Max(0, int.Parse(text3));
						}
						break;
					case 8:
						if (text2 == "basefare")
						{
							baseFare = F(text3, 15f);
						}
						break;
					case 5:
						if (text2 == "perkm")
						{
							perKm = F(text3, 10f);
						}
						break;
					case 15:
						if (text2 == "outofcarseconds")
						{
							outOfCarMs = (int)(F(text3, 20f) * 1000f);
						}
						break;
					case 3:
						if (text2 == "log")
						{
							log = text3.ToLowerInvariant() != "false" && text3 != "0";
						}
						break;
					case 4:
					case 6:
					case 7:
					case 13:
					case 14:
						break;
					}
				}
				catch (Exception)
				{
				}
			}
		}
		catch (Exception)
		{
		}
		if (pickupMax < pickupMin + 50f)
		{
			pickupMax = pickupMin + 50f;
		}
		if (dropoffMax < dropoffMin + 100f)
		{
			dropoffMax = dropoffMin + 100f;
		}
	}

	private static float F(string v, float d)
	{
		if (!float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return d;
		}
		return result;
	}

	private void Log(string s)
	{
		if (!log || logPath == null)
		{
			return;
		}
		try
		{
			FileInfo fileInfo = new FileInfo(logPath);
			if (fileInfo.Exists && fileInfo.Length > 524288)
			{
				File.Delete(logPath);
			}
			File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n");
		}
		catch (Exception)
		{
		}
	}

	private void Msg(string subject, string text)
	{
		try
		{
			Notification.Show(NotificationIcon.Default, contactName, subject, text);
		}
		catch (Exception)
		{
		}
	}

	private void OnTick(object sender, EventArgs e)
	{
		try
		{
			PhoneUpdate();
		}
		catch (Exception ex)
		{
			Log("phone error: " + ex.GetType().Name + ": " + ex.Message);
		}
		int gameTime = Game.GameTime;
		if (gameTime < nextJobTick)
		{
			return;
		}
		nextJobTick = gameTime + 200;
		try
		{
			JobUpdate(gameTime);
		}
		catch (Exception ex2)
		{
			Log("job error: " + ex2.GetType().Name + ": " + ex2.Message);
		}
	}

	private void OnKeyDown(object sender, KeyEventArgs e)
	{
		if (requestKey == Keys.None || e.KeyCode != requestKey)
		{
			return;
		}
		try
		{
			string text = Request();
			if (text != null)
			{
				Msg((state == State.Idle) ? "Ride request" : "Ride accepted", text);
			}
		}
		catch (Exception ex)
		{
			Log("request error: " + ex.Message);
		}
	}

	private void OnAborted(object sender, EventArgs e)
	{
		try
		{
			RemoveBlip();
			if (rider != 0 && Exists(rider))
			{
				Entity entity = Entity.FromHandle(rider);
				if (entity != null)
				{
					entity.IsPositionFrozen = false;
					entity.Delete();
				}
			}
		}
		catch (Exception)
		{
		}
		rider = 0;
		state = State.Idle;
	}

	private string Request()
	{
		if (state != State.Idle)
		{
			Fail("Ride cancelled.", riderLeaves: true);
			return null;
		}
		if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
		{
			return "No rides during a mission.";
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (character == null || !character.Exists() || player.IsDead)
		{
			return "Unavailable.";
		}
		if (player.WantedLevel > 0)
		{
			return "We don't send riders to drivers the police are after.";
		}
		int num = CurrentDriverCar();
		if (num == 0)
		{
			return "Get behind the wheel of a car with a free seat, then call again.";
		}
		if (!FindRoadSpot(character.Position, pickupMin, pickupMax, out var node, out var heading))
		{
			return "No riders nearby right now. Try again in a bit.";
		}
		if (!SpawnRider(node, heading))
		{
			return "No riders nearby right now. Try again in a bit.";
		}
		jobVeh = num;
		pickupNode = node;
		string text = StreetName(pickup);
		SetBlip(pickup, "RydeMe rider", 5);
		Enter(State.ToPickup);
		outOfCarSince = -1;
		Log("job: rider at " + Fmt(pickup) + " (" + (int)Dist2(character.Position, pickup) + " m), " + text);
		return "Rider waiting" + ((text.Length > 0) ? (" on " + text) : "") + ". Follow the GPS.";
	}

	private void JobUpdate(int now)
	{
		if (state == State.Idle)
		{
			return;
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (character == null || !character.Exists() || player.IsDead)
		{
			Fail(null, riderLeaves: false);
			return;
		}
		if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
		{
			Fail("Ride cancelled: you're busy.", riderLeaves: false);
			return;
		}
		if (player.WantedLevel > 0)
		{
			Fail("Your rider cancelled. Police attention.", riderLeaves: true);
			return;
		}
		if (!Exists(rider) || Function.Call<bool>(Hash.IS_ENTITY_DEAD, rider, false))
		{
			Fail("Your rider is gone. Ride cancelled.", riderLeaves: false);
			return;
		}
		bool num = state == State.Routing || state == State.InRide || state == State.Exiting;
		int handle = character.Handle;
		if (!num)
		{
			int num2 = CurrentDriverCar();
			if (num2 != 0)
			{
				jobVeh = num2;
			}
		}
		else if (!Exists(jobVeh) || !Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, jobVeh, false))
		{
			Fail("The car's wrecked. Ride cancelled.", riderLeaves: true);
			return;
		}
		bool flag = jobVeh != 0 && Exists(jobVeh) && Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, handle, jobVeh, false) && Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, jobVeh, -1, false) == handle;
		if (!flag)
		{
			if (outOfCarSince < 0)
			{
				outOfCarSince = now;
			}
			else if (now - outOfCarSince > outOfCarMs)
			{
				Fail("You left the car. Ride cancelled.", riderLeaves: true);
				return;
			}
		}
		else
		{
			outOfCarSince = -1;
		}
		Vector3 position = character.Position;
		Vector3 vector = Pos(rider);
		float num3 = (flag ? Function.Call<float>(Hash.GET_ENTITY_SPEED, jobVeh) : 0f);
		switch (state)
		{
		case State.ToPickup:
		{
			float num4 = Dist2(position, vector);
			KeepWaiting(num4);
			if (!flag || !(num4 < 12f) || !(num3 < 1.5f))
			{
				break;
			}
			seat = FreeSeat(jobVeh);
			if (seat != -2)
			{
				if (frozen)
				{
					Function.Call(Hash.FREEZE_ENTITY_POSITION, rider, false);
					frozen = false;
				}
				Function.Call(Hash.CLEAR_PED_TASKS, rider);
				Function.Call(Hash.TASK_ENTER_VEHICLE, rider, jobVeh, 20000, seat, 1f, 1, 0);
				boardTries = 1;
				RemoveBlip();
				Enter(State.Boarding);
			}
			break;
		}
		case State.Boarding:
			if (Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, rider, jobVeh, false))
			{
				if (!StartRide(position))
				{
					Fail("Couldn't find the rider's destination. Ride cancelled.", riderLeaves: true);
				}
			}
			else if (Dist2(position, vector) > 30f)
			{
				Function.Call(Hash.CLEAR_PED_TASKS, rider);
				Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
				SetBlip(vector, "RydeMe rider", 5);
				Enter(State.ToPickup);
			}
			else
			{
				if (now - stateSince <= 1000 || TaskStatus(rider, TASK_ENTER) != 7)
				{
					break;
				}
				if (boardTries >= 4)
				{
					Fail("Your rider couldn't get in. Ride cancelled.", riderLeaves: true);
					break;
				}
				seat = FreeSeat(jobVeh);
				if (seat == -2)
				{
					Fail("No free seat for your rider. Ride cancelled.", riderLeaves: true);
					break;
				}
				Function.Call(Hash.TASK_ENTER_VEHICLE, rider, jobVeh, 20000, seat, 1f, 1, 0);
				boardTries++;
				stateSince = now;
			}
			break;
		case State.Routing:
		{
			bool flag2 = Function.Call<bool>(Hash.GET_GPS_BLIP_ROUTE_FOUND);
			if (flag2 || now - stateSince > 3000)
			{
				int num5 = (flag2 ? Function.Call<int>(Hash.GET_GPS_BLIP_ROUTE_LENGTH) : 0);
				routeMeters = ((num5 > 0) ? ((float)num5) : (Dist2(position, dropoff) * 1.3f));
				fare = (int)Math.Round(baseFare + perKm * routeMeters / 1000f);
				estimateMs = (int)(routeMeters / 12f * 1000f);
				rideStart = now;
				collisions = 0;
				overSpeedMs = 0;
				topSpeed = 0f;
				wasColliding = false;
				bodyAtStart = Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, jobVeh);
				Msg("Ride started", "Drop-off" + ((dropStreet.Length > 0) ? (": " + dropStreet) : "") + ". " + (routeMeters / 1000f).ToString("0.0") + " km, fare $" + fare + ".");
				Log("ride: to " + Fmt(dropoff) + " " + dropStreet + ", route " + (int)routeMeters + " m" + (flag2 ? "" : " (estimated)") + ", fare $" + fare);
				Enter(State.InRide);
			}
			break;
		}
		case State.InRide:
			if (RiderStillIn(now))
			{
				if (num3 > topSpeed)
				{
					topSpeed = num3;
				}
				if (num3 > 31f)
				{
					overSpeedMs += 200;
				}
				bool flag3 = flag && Function.Call<bool>(Hash.HAS_ENTITY_COLLIDED_WITH_ANYTHING, jobVeh);
				if (flag3 && !wasColliding)
				{
					collisions++;
				}
				wasColliding = flag3;
				if (flag && Dist2(position, dropoff) < 15f && num3 < 1.5f)
				{
					RemoveBlip();
					Function.Call(Hash.TASK_LEAVE_VEHICLE, rider, jobVeh, 0);
					Enter(State.Exiting);
				}
			}
			break;
		case State.Exiting:
			if (!Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, rider, jobVeh, false))
			{
				Complete(now);
			}
			else if (now - stateSince > 6000)
			{
				Function.Call(Hash.TASK_LEAVE_VEHICLE, rider, jobVeh, 0);
				stateSince = now;
			}
			break;
		}
	}

	private bool StartRide(Vector3 myPos)
	{
		if (!FindRoadSpot(myPos, dropoffMin, dropoffMax, out var node, out var _))
		{
			return false;
		}
		dropoff = node;
		dropStreet = StreetName(dropoff);
		SetBlip(dropoff, "RydeMe drop-off", 5);
		riderOutSince = -1;
		Enter(State.Routing);
		return true;
	}

	private bool RiderStillIn(int now)
	{
		if (Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, rider, jobVeh, false))
		{
			riderOutSince = -1;
			return true;
		}
		if (riderOutSince < 0)
		{
			riderOutSince = now;
		}
		if (now - riderOutSince > 5000)
		{
			Fail("Your rider got out. Ride cancelled.", riderLeaves: true);
			return false;
		}
		return true;
	}

	private void Complete(int now)
	{
		Game.Player.Money += fare;
		int num = now - rideStart;
		float num2 = (Exists(jobVeh) ? Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, jobVeh) : 0f);
		Msg("Ride complete", "+$" + fare + ". Thanks for driving with " + contactName + ".");
		Log("done: paid $" + fare + " | time " + num / 1000 + " s vs estimate " + estimateMs / 1000 + " s | collisions " + collisions + " | body damage " + (int)Math.Max(0f, bodyAtStart - num2) + " | top speed " + (int)(topSpeed * 3.6f) + " km/h | over 112 km/h " + overSpeedMs / 1000 + " s");
		ReleaseRider(walkOff: true);
		Clear();
	}

	private void Fail(string message, bool riderLeaves)
	{
		if (message != null)
		{
			Msg("Ride cancelled", message);
		}
		Log("cancel: " + (message ?? "player dead"));
		ReleaseRider(riderLeaves);
		Clear();
	}

	private void Clear()
	{
		RemoveBlip();
		rider = 0;
		jobVeh = 0;
		frozen = (snapped = false);
		outOfCarSince = (riderOutSince = -1);
		state = State.Idle;
	}

	private void ReleaseRider(bool walkOff)
	{
		if (rider == 0 || !Exists(rider))
		{
			return;
		}
		try
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, rider, false);
			Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, rider, false);
			if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, rider, false))
			{
				Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, rider, 0, 0);
			}
			else if (walkOff)
			{
				Function.Call(Hash.TASK_WANDER_STANDARD, rider, 10f, 10);
			}
			else
			{
				Function.Call(Hash.CLEAR_PED_TASKS, rider);
			}
			Entity entity = Entity.FromHandle(rider);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		catch (Exception)
		{
		}
	}

	private void Enter(State s)
	{
		state = s;
		stateSince = Game.GameTime;
	}

	private bool SpawnRider(Vector3 node, float heading)
	{
		float num = heading * (float)Math.PI / 180f;
		Vector3 vector = new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f);
		Vector3 vector2 = node + vector * 4f;
		int num2 = 0;
		for (int i = 0; i < 5; i++)
		{
			if (num2 != 0)
			{
				break;
			}
			int num3 = Joaat(RiderModels[rng.Next(RiderModels.Length)]);
			if (Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num3))
			{
				num2 = num3;
			}
		}
		if (num2 == 0)
		{
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, num2);
		int num4 = Game.GameTime + 3000;
		while (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, num2))
		{
			if (Game.GameTime > num4)
			{
				Log("rider model didn't load");
				return false;
			}
			Script.Wait(0);
		}
		rider = Function.Call<int>(Hash.CREATE_PED, 4, num2, vector2.X, vector2.Y, vector2.Z + 0.5f, heading + 90f, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num2);
		if (rider == 0)
		{
			Log("CREATE_PED failed");
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, rider, true, true);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, rider, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, rider, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, rider, 0, false);
		Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
		frozen = true;
		snapped = false;
		pickup = vector2;
		return true;
	}

	private void KeepWaiting(float d)
	{
		if (!frozen)
		{
			return;
		}
		if (!snapped && d < 300f && (d > 150f || !Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, rider)))
		{
			OutputArgument outputArgument = new OutputArgument();
			if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, pickupNode.X, pickupNode.Y, pickupNode.Z, true, outputArgument, 16))
			{
				Vector3 result = outputArgument.GetResult<Vector3>();
				if (Dist2(result, pickupNode) < 15f)
				{
					Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, rider, result.X, result.Y, result.Z + 1f, false, false, false);
					Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
					pickup = result;
					snapped = true;
					if (blip != null)
					{
						blip.Position = result;
					}
				}
			}
		}
		if (d < 100f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, rider))
		{
			Vector3 vector = Pos(rider);
			OutputArgument outputArgument2 = new OutputArgument();
			if (Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, vector.X, vector.Y, vector.Z + 2f, outputArgument2, false))
			{
				float result2 = outputArgument2.GetResult<float>();
				Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, rider, vector.X, vector.Y, result2 + 1f, false, false, false);
			}
			Function.Call(Hash.FREEZE_ENTITY_POSITION, rider, false);
			Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
			frozen = false;
		}
	}

	private bool FindRoadSpot(Vector3 from, float min, float max, out Vector3 node, out float heading)
	{
		node = Vector3.Zero;
		heading = 0f;
		for (int i = 0; i < 40; i++)
		{
			double num = rng.NextDouble() * Math.PI * 2.0;
			float num2 = min + (float)rng.NextDouble() * (max - min);
			float num3 = from.X + (float)Math.Cos(num) * num2;
			float num4 = from.Y + (float)Math.Sin(num) * num2;
			OutputArgument outputArgument = new OutputArgument();
			OutputArgument outputArgument2 = new OutputArgument();
			OutputArgument outputArgument3 = new OutputArgument();
			if (!Function.Call<bool>(Hash.GET_NTH_CLOSEST_VEHICLE_NODE_WITH_HEADING, num3, num4, from.Z, 1, outputArgument, outputArgument2, outputArgument3, 0, 3f, 0f))
			{
				continue;
			}
			Vector3 result = outputArgument.GetResult<Vector3>();
			if (!(result == Vector3.Zero))
			{
				float num5 = Dist2(from, result);
				if (!(num5 < min) && !(num5 > max))
				{
					node = result;
					heading = outputArgument2.GetResult<float>();
					return true;
				}
			}
		}
		return false;
	}

	private int CurrentDriverCar()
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
		if (FreeSeat(num) != -2)
		{
			return num;
		}
		return 0;
	}

	private static int FreeSeat(int veh)
	{
		int num = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, veh);
		int[] array = new int[3] { 2, 1, 0 };
		foreach (int num2 in array)
		{
			if (num2 < num && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, veh, num2, false))
			{
				return num2;
			}
		}
		return -2;
	}

	private void SetBlip(Vector3 p, string name, int colour)
	{
		RemoveBlip();
		blip = World.CreateBlip(p);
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
	}

	private void RemoveBlip()
	{
		if (!(blip == null))
		{
			try
			{
				Function.Call(Hash.SET_BLIP_ROUTE, blip.Handle, false);
				blip.Delete();
			}
			catch (Exception)
			{
			}
			blip = null;
		}
	}

	private static string StreetName(Vector3 p)
	{
		try
		{
			OutputArgument outputArgument = new OutputArgument();
			OutputArgument outputArgument2 = new OutputArgument();
			Function.Call(Hash.GET_STREET_NAME_AT_COORD, p.X, p.Y, p.Z, outputArgument, outputArgument2);
			int result = outputArgument.GetResult<int>();
			if (result == 0)
			{
				return "";
			}
			return Function.Call<string>(Hash.GET_STREET_NAME_FROM_HASH_KEY, result) ?? "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	private static bool Exists(int h)
	{
		if (h != 0)
		{
			return Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h);
		}
		return false;
	}

	private static Vector3 Pos(int h)
	{
		return Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, h, true);
	}

	private static float Dist2(Vector3 a, Vector3 b)
	{
		float num = a.X - b.X;
		float num2 = a.Y - b.Y;
		return (float)Math.Sqrt(num * num + num2 * num2);
	}

	private static string Fmt(Vector3 v)
	{
		return "(" + v.X.ToString("0") + ", " + v.Y.ToString("0") + ", " + v.Z.ToString("0") + ")";
	}

	private static int TaskStatus(int ped, int taskHash)
	{
		return Function.Call<int>(Hash.GET_SCRIPT_TASK_STATUS, ped, taskHash);
	}

	private static int Joaat(string s)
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

	private int PhoneMovie()
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, Game.Player.Character.Handle);
		if (num == movieModel && movieHandle != 0)
		{
			return movieHandle;
		}
		string text = "cellphone_ifruit";
		if (num == Joaat("player_one"))
		{
			text = "cellphone_badger";
		}
		else if (num == Joaat("player_two"))
		{
			text = "cellphone_facade";
		}
		movieHandle = Function.Call<int>(Hash.REQUEST_SCALEFORM_MOVIE, text);
		movieModel = num;
		return movieHandle;
	}

	private void PhoneUpdate()
	{
		int gameTime = Game.GameTime;
		if (hideNoteAt >= 0 && gameTime >= hideNoteAt)
		{
			hideNoteAt = -1;
			RemoveActiveNotification();
		}
		if (answerAt >= 0 && gameTime >= answerAt)
		{
			answerAt = -1;
			StopDial();
			DisplayCallUI(callScaleform, contactName, "CELL_219");
			string text = Request();
			if (text != null)
			{
				Msg((state == State.Idle) ? "Ride request" : "Ride accepted", text);
			}
			closeAt = gameTime + 1500;
		}
		if (closeAt >= 0 && gameTime >= closeAt)
		{
			closeAt = -1;
			ClosePhone();
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) == 0)
		{
			selectWasDown = false;
			selectQuery = -1;
			return;
		}
		int num = PhoneMovie();
		if (num == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, num))
		{
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashAppContacts) > 0)
		{
			DrawContact(num);
			bool flag = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 176);
			if (flag && !selectWasDown && selectQuery < 0 && answerAt < 0)
			{
				Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "GET_CURRENT_SELECTION");
				selectQuery = Function.Call<int>(Hash.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
			}
			selectWasDown = flag;
		}
		if (selectQuery >= 0 && Function.Call<bool>(Hash.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, selectQuery))
		{
			int num2 = Function.Call<int>(Hash.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, selectQuery);
			selectQuery = -1;
			if (num2 == contactIndex)
			{
				StartCall(num);
			}
		}
	}

	private void DrawContact(int h)
	{
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 2);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, contactIndex);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, contactName);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_999");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private void StartCall(int h)
	{
		Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "appcontacts");
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, true);
		callScaleform = h;
		DisplayCallUI(h, contactName, "CELL_211");
		dialSound = Function.Call<int>(Hash.GET_SOUND_ID);
		Function.Call(Hash.PLAY_SOUND_FRONTEND, dialSound, "Dial_and_Remote_Ring", "Phone_SoundSet_Default", true);
		answerAt = Game.GameTime + 2500;
		hideNoteAt = Game.GameTime + 50;
		Log("contact called");
	}

	private void StopDial()
	{
		if (dialSound >= 0)
		{
			Function.Call(Hash.STOP_SOUND, dialSound);
			Function.Call(Hash.RELEASE_SOUND_ID, dialSound);
			dialSound = -1;
		}
	}

	private static void DisplayCallUI(int h, string name, string statusLabel)
	{
		string text = (Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, statusLabel) ? Function.Call<string>(Hash.GET_FILENAME_FOR_AUDIO_CONVERSATION, statusLabel) : "");
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 3);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, name, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, text, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "DISPLAY_VIEW");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private static void RemoveActiveNotification()
	{
		try
		{
			int num = Notification.Show("");
			Notification.Hide(num);
			Notification.Hide(num - 1);
		}
		catch (Exception)
		{
		}
	}

	private void ClosePhone()
	{
		StopDial();
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, false);
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) != 0)
		{
			int num = PhoneMovie();
			Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "SHUTDOWN_MOVIE");
			Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
			Script.Wait(0);
			Function.Call(Hash.DESTROY_MOBILE_PHONE);
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_flashhand");
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_controller");
			Script.Wait(0);
			StartGameScript("cellphone_flashhand");
			StartGameScript("cellphone_controller");
			movieHandle = 0;
		}
	}

	private static void StartGameScript(string name)
	{
		Function.Call(Hash.REQUEST_SCRIPT, name);
		int num = Game.GameTime + 5000;
		while (!Function.Call<bool>(Hash.HAS_SCRIPT_LOADED, name))
		{
			if (Game.GameTime > num)
			{
				return;
			}
			Function.Call(Hash.REQUEST_SCRIPT, name);
			Script.Wait(0);
		}
		Function.Call(Hash.START_NEW_SCRIPT, name, 1424);
		Function.Call(Hash.SET_SCRIPT_AS_NO_LONGER_NEEDED, name);
	}
}
