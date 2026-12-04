using System;
using GTA;
using GTA.Math;
using GTA.Native;

public class RideJob : Job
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

	private const string S = "settings";

	private readonly float baseFare;

	private readonly float perKm;

	private readonly float pickupMin;

	private readonly float pickupMax;

	private readonly float dropoffMin;

	private readonly float dropoffMax;

	private readonly int outOfCarMs;

	private static readonly int TASK_ENTER = Util.Joaat("SCRIPT_TASK_ENTER_VEHICLE");

	private const int AvoidNodes = 64;

	private const float TipSpeedWeight = 0.5f;

	private static readonly float[] TipScore = new float[6] { 0.2f, 0.5f, 0.7f, 0.9f, 0.97f, 1f };

	private static readonly float[] TipDollars = new float[6] { 0f, 10f, 18f, 25f, 32f, 45f };

	private const int TotalCap = 60;

	private State state;

	private int rider;

	private int jobVeh;

	private Blip blip;

	private Vector3 pickup;

	private Vector3 pickupNode;

	private Vector3 dropoff;

	private Vector3 dropNode;

	private bool frozen;

	private bool snapped;

	private bool dropSnapped;

	private int seat;

	private int boardTries;

	private int outOfCarSince = -1;

	private int riderOutSince = -1;

	private int stateSince;

	private float routeMeters;

	private int fare;

	private string dropStreet = string.Empty;

	private int rideStart;

	private int estimateMs;

	private int collisions;

	private int overSpeedMs;

	private int arriveAt = -1;

	private float topSpeed;

	private bool wasColliding;

	private Vector3 tripFrom;

	private readonly BodyWatch body = new BodyWatch();

	private readonly TipPayout tipPay = new TipPayout("[ride]");

	public override bool Active => state != State.Idle;

	public RideJob()
	{
		ContactName = JobSettings.Str("settings", "ContactName", "RydeMe");
		ContactIndex = Math.Max(0, (int)JobSettings.Num("settings", "ContactIndex", 40f));
		RequestKey = JobSettings.Key("settings", "RequestKey");
		baseFare = JobSettings.Num("settings", "BaseFare", 15f);
		perKm = JobSettings.Num("settings", "PerKm", 10f);
		pickupMin = JobSettings.Num("settings", "PickupMin", 150f);
		pickupMax = Math.Max(pickupMin + 50f, JobSettings.Num("settings", "PickupMax", 800f));
		dropoffMin = JobSettings.Num("settings", "DropoffMin", 600f);
		dropoffMax = Math.Max(dropoffMin + 100f, JobSettings.Num("settings", "DropoffMax", 3000f));
		outOfCarMs = (int)(JobSettings.Num("settings", "OutOfCarSeconds", 20f) * 1000f);
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[ride] " + s);
	}

	public override void Abort()
	{
		Util.RemoveBlip(blip);
		blip = null;
		Util.DeleteEntity(rider);
		rider = 0;
		state = State.Idle;
	}

	public override void Background()
	{
		tipPay.Step(Game.GameTime);
	}

	public override string Request()
	{
		if (state != State.Idle)
		{
			Fail("Ride cancelled.", riderLeaves: true);
			return null;
		}
		if (Util.OnMission())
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
		if (!Util.FindRoadSpot(character.Position, pickupMin, pickupMax, 64, out var node, out var heading))
		{
			return "No riders nearby right now. Try again in a bit.";
		}
		if (!SpawnRider(node, heading))
		{
			return "No riders nearby right now. Try again in a bit.";
		}
		jobVeh = num;
		pickupNode = node;
		string text = Util.StreetName(pickup);
		blip = Util.SetBlip(blip, pickup, "RydeMe rider", 5);
		Enter(State.ToPickup);
		outOfCarSince = -1;
		Log("job: rider at " + Util.Fmt(pickup) + " (" + (int)Util.Dist2(character.Position, pickup) + " m), " + text + ", node flags " + Util.NodeFlags(node));
		return "Rider waiting" + ((text.Length <= 0) ? string.Empty : (" on " + text)) + ". Follow the GPS.";
	}

	public override void Update(int now)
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
		if (Util.OnMission())
		{
			Fail("Ride cancelled: you're busy.", riderLeaves: false);
			return;
		}
		if (player.WantedLevel > 0)
		{
			Fail("Your rider cancelled. Police attention.", riderLeaves: true);
			return;
		}
		if (!Util.Exists(rider) || Util.Dead(rider))
		{
			Fail("Your rider is gone. Ride cancelled.", riderLeaves: false);
			return;
		}
		bool flag = state == State.Routing || state == State.InRide || state == State.Exiting;
		int handle = character.Handle;
		if (!flag)
		{
			int num = CurrentDriverCar();
			if (num != 0)
			{
				jobVeh = num;
			}
		}
		else if (!Util.Exists(jobVeh) || !Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, jobVeh, false))
		{
			Fail("The car's wrecked. Ride cancelled.", riderLeaves: true);
			return;
		}
		bool flag2 = jobVeh != 0 && Util.Exists(jobVeh) && Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, handle, jobVeh, false) && Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, jobVeh, -1, false) == handle;
		if (!flag2)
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
		Vector3 vector = Util.Pos(rider);
		float num2 = ((!flag2) ? 0f : Function.Call<float>(Hash.GET_ENTITY_SPEED, jobVeh));
		switch (state)
		{
		case State.ToPickup:
		{
			float num4 = Util.Dist2(position, vector);
			KeepWaiting(num4);
			if (!flag2 || !(num4 < 12f) || !(num2 < 1.5f))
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
				Util.RemoveBlip(blip);
				blip = null;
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
			else if (Util.Dist2(position, vector) > 30f)
			{
				Function.Call(Hash.CLEAR_PED_TASKS, rider);
				Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
				blip = Util.SetBlip(blip, vector, "RydeMe rider", 5);
				Enter(State.ToPickup);
			}
			else
			{
				if (now - stateSince <= 1000 || Util.TaskStatus(rider, TASK_ENTER) != 7)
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
			bool flag3 = Function.Call<bool>(Hash.GET_GPS_BLIP_ROUTE_FOUND);
			if (flag3 || now - stateSince > 3000)
			{
				int num3 = (flag3 ? Function.Call<int>(Hash.GET_GPS_BLIP_ROUTE_LENGTH) : 0);
				routeMeters = ((num3 <= 0) ? (Util.Dist2(position, dropoff) * 1.3f) : ((float)num3));
				fare = (int)Math.Round(baseFare + perKm * routeMeters / 1000f);
				estimateMs = (int)(routeMeters / 12f * 1000f);
				rideStart = now;
				arriveAt = -1;
				collisions = 0;
				overSpeedMs = 0;
				topSpeed = 0f;
				wasColliding = false;
				body.Reset();
				body.Step(jobVeh);
				tripFrom = position;
				Msg("Ride started", "Drop-off" + ((dropStreet.Length <= 0) ? string.Empty : (": " + dropStreet)) + ". " + (routeMeters / 1000f).ToString("0.0") + " km, fare $" + fare + ".");
				Log("ride: to " + Util.Fmt(dropoff) + " " + dropStreet + ", node flags " + Util.NodeFlags(dropoff) + ", route " + (int)routeMeters + " m" + ((!flag3) ? " (estimated)" : string.Empty) + ", fare $" + fare);
				Enter(State.InRide);
			}
			break;
		}
		case State.InRide:
		{
			if (!RiderStillIn(now))
			{
				break;
			}
			body.Step(jobVeh);
			if (num2 > topSpeed)
			{
				topSpeed = num2;
			}
			if (num2 > 31f)
			{
				overSpeedMs += 200;
			}
			bool flag4 = flag2 && Function.Call<bool>(Hash.HAS_ENTITY_COLLIDED_WITH_ANYTHING, jobVeh);
			if (flag4 && !wasColliding)
			{
				collisions++;
			}
			wasColliding = flag4;
			if (!dropSnapped && Util.Dist2(position, dropNode) < 400f && Util.PavementNear(dropNode, 25f, out var spot))
			{
				dropoff = spot;
				dropSnapped = true;
				if (blip != null)
				{
					blip.Position = spot;
				}
			}
			if (flag2 && Util.Dist2(position, dropoff) < 15f && num2 < 1.5f)
			{
				arriveAt = now;
				Util.RemoveBlip(blip);
				blip = null;
				Function.Call(Hash.TASK_LEAVE_VEHICLE, rider, jobVeh, 0);
				Enter(State.Exiting);
			}
			break;
		}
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
		if (!Util.FindRoadSpot(myPos, dropoffMin, dropoffMax, 64, out var node, out var _))
		{
			return false;
		}
		dropNode = node;
		dropoff = node;
		dropSnapped = Util.PavementNear(node, 25f, out var spot);
		if (dropSnapped)
		{
			dropoff = spot;
		}
		dropStreet = Util.StreetName(dropoff);
		blip = Util.SetBlip(blip, dropoff, "RydeMe drop-off", 5);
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
		int num = ((arriveAt < 0) ? now : arriveAt) - rideStart;
		float num2 = Tips.RouteForTip(routeMeters, tripFrom, dropoff);
		float speed = Tips.Speed(num2, num);
		float care = Tips.Care(body.Lost);
		float score = Tips.Score(speed, care, 0.5f);
		int num3 = Tips.Amount(score, TipScore, TipDollars, fare, 60);
		Game.Player.Money += fare;
		tipPay.Schedule(num3, now);
		Msg("Ride complete", "Fare +$" + fare + ". Tip +$" + num3 + ". Thanks for driving with " + ContactName + ".");
		Log("done: paid $" + fare + " + tip $" + num3 + " | time " + num / 1000 + " s vs estimate " + estimateMs / 1000 + " s, average " + ((num > 0) ? ((int)(num2 / ((float)num / 1000f) * 3.6f)) : 0) + " km/h over " + (int)num2 + " m | body damage " + (int)body.Lost + " | speed score " + speed.ToString("0.00") + ", care score " + care.ToString("0.00") + ", score " + score.ToString("0.00") + " | collisions " + collisions + " | top speed " + (int)(topSpeed * 3.6f) + " km/h | over 112 km/h " + overSpeedMs / 1000 + " s");
		Util.ReleasePed(rider, walkOff: true);
		Clear();
	}

	private void Fail(string message, bool riderLeaves)
	{
		if (message != null)
		{
			Msg("Ride cancelled", message);
		}
		Log("cancel: " + (message ?? "player dead"));
		Util.ReleasePed(rider, riderLeaves);
		Clear();
	}

	private void Clear()
	{
		Util.RemoveBlip(blip);
		blip = null;
		rider = 0;
		jobVeh = 0;
		frozen = (snapped = (dropSnapped = false));
		outOfCarSince = (riderOutSince = -1);
		arriveAt = -1;
		state = State.Idle;
	}

	private void Enter(State s)
	{
		state = s;
		stateSince = Game.GameTime;
	}

	private bool SpawnRider(Vector3 node, float heading)
	{
		snapped = Util.PavementNear(node, 25f, out var spot);
		if (!snapped)
		{
			float num = heading * (float)Math.PI / 180f;
			Vector3 vector = new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f);
			spot = node + vector * 4f;
		}
		rider = Util.SpawnWaitingPed(spot, heading + 90f);
		if (rider == 0)
		{
			return false;
		}
		frozen = true;
		pickup = spot;
		return true;
	}

	private void KeepWaiting(float d)
	{
		if (!frozen)
		{
			return;
		}
		if (!snapped && d < 400f && Util.PavementNear(pickupNode, 25f, out var spot))
		{
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, rider, spot.X, spot.Y, spot.Z + 1f, false, false, false);
			Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, rider, "WORLD_HUMAN_STAND_MOBILE", 0, true);
			pickup = spot;
			snapped = true;
			if (blip != null)
			{
				blip.Position = spot;
			}
			Log("rider moved to the pavement at " + Util.Fmt(spot) + " (" + (int)d + " m away)");
		}
		if (d < 100f && (snapped || d < 40f) && Util.GroundAndRelease(rider))
		{
			frozen = false;
		}
	}

	private static int CurrentDriverCar()
	{
		int num = Util.DrivenCar();
		if (num == 0)
		{
			return 0;
		}
		return (FreeSeat(num) != -2) ? num : 0;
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
}
