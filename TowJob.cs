using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class TowJob : Job
{
	private enum Side
	{
		Gauges,
		Tuning,
		Diagnosis,
		Clear
	}

	private enum Kind
	{
		Tow,
		Repair,
		Combo
	}

	private enum State
	{
		Idle,
		GetTruck,
		ToCar,
		Repairing,
		Hooking,
		Boarding,
		Routing,
		Towing,
		Leaving
	}

	private const string S = "rydemetow";

	private readonly float towBase;

	private readonly float towPerKm;

	private readonly float callMin;

	private readonly float callMax;

	private readonly float awayM;

	private readonly int awayMs;

	private readonly int repairMs;

	private readonly int weightTow;

	private readonly int weightRepair;

	private readonly int[] sideWeights = new int[4];

	private readonly int tuningTries;

	private readonly int diagFee;

	private readonly int repairPayMin;

	private readonly int repairPayMax;

	private int repairJobPay;

	private readonly Side[] sides = new Side[2];

	private RepairPuzzle puzzle;

	private int puzzleSide = -1;

	private readonly bool useButton;

	private readonly int button;

	private static readonly string[] CarModels = new string[21]
	{
		"asea", "asterope", "emperor", "fugitive", "ingot", "intruder", "premier", "primo", "regina", "stanier",
		"stratum", "surge", "tailgater", "washington", "blista", "dilettante", "issi2", "panto", "prairie", "warrener",
		"glendale"
	};

	private static readonly Vector3 Depot = new Vector3(391.47f, -1637.98f, 29.32f);

	private static readonly Vector3[] Dropoffs = new Vector3[2]
	{
		new Vector3(391.47f, -1637.98f, 29.32f),
		new Vector3(-365.43f, -131.81f, 37.87f)
	};

	private static readonly string[] DropoffNames = new string[2] { "the impound lot", "LS Customs" };

	private State state;

	private int stateSince;

	private Kind kind;

	private int truck;

	private bool truckFrozen;

	private bool truckPlaced;

	private int car;

	private int owner;

	private bool carFrozen;

	private bool ownerFrozen;

	private Vector3 carSpot;

	private Blip blip;

	private int awaySince = -1;

	private int dropIndex;

	private float routeMeters;

	private int pay;

	private readonly bool[] done = new bool[2];

	private int working = -1;

	private int workStart;

	private static readonly string[] SideNames = new string[2] { "Front", "Back" };

	private string helpText;

	private int pendingOwner;

	private int pendingCar;

	private int pendingUntil;

	public override bool Active => state != State.Idle;

	public TowJob()
	{
		ContactName = JobSettings.Str("rydemetow", "ContactName", "TowRyde Co.");
		ContactIndex = Math.Max(0, (int)JobSettings.Num("rydemetow", "ContactIndex", 42f));
		RequestKey = JobSettings.Key("rydemetow", "RequestKey");
		towBase = JobSettings.Num("rydemetow", "TowBase", 25f);
		towPerKm = JobSettings.Num("rydemetow", "TowPerKm", 12f);
		repairPayMin = (int)JobSettings.Num("rydemetow", "RepairPayMin", 150f);
		repairPayMax = Math.Max(repairPayMin, (int)JobSettings.Num("rydemetow", "RepairPayMax", 250f));
		callMin = JobSettings.Num("rydemetow", "CallMin", 200f);
		callMax = Math.Max(callMin + 100f, JobSettings.Num("rydemetow", "CallMax", 1500f));
		awayM = JobSettings.Num("rydemetow", "AwayMetres", 60f);
		awayMs = (int)(JobSettings.Num("rydemetow", "AwaySeconds", 20f) * 1000f);
		repairMs = (int)(JobSettings.Num("rydemetow", "RepairSeconds", 3f) * 1000f);
		weightTow = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightTow", 1f));
		weightRepair = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightRepair", 1f));
		sideWeights[0] = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightGauges", 1f));
		sideWeights[1] = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightTuning", 1f));
		sideWeights[2] = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightDiagnosis", 1f));
		sideWeights[3] = Math.Max(0, (int)JobSettings.Num("rydemetow", "WeightAllClear", 1f));
		tuningTries = (int)JobSettings.Num("rydemetow", "TuningTries", 5f);
		diagFee = (int)JobSettings.Num("rydemetow", "DiagnosticsFee", 15f);
		useButton = JobSettings.Str("rydemetow", "RepairMode", "Button").ToLowerInvariant() != "stand";
		button = (int)JobSettings.Num("rydemetow", "RepairControl", 51f);
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[tow] " + s);
	}

	private static bool IsTowTruck(int veh)
	{
		if (veh == 0)
		{
			return false;
		}
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, veh);
		return num == Util.Joaat("towtruck") || num == Util.Joaat("towtruck2");
	}

	private static int DrivenTowTruck()
	{
		int handle = Game.Player.Character.Handle;
		if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false))
		{
			return 0;
		}
		int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false);
		if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, num, -1, false) != handle)
		{
			return 0;
		}
		return (IsTowTruck(num) && Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, num, false)) ? num : 0;
	}

	public override string Request()
	{
		if (state != State.Idle)
		{
			Fail("Job cancelled.", ownerWalks: true);
			return null;
		}
		if (Util.OnMission())
		{
			return "No jobs during a mission.";
		}
		Player player = Game.Player;
		if (player.IsDead)
		{
			return "Unavailable.";
		}
		if (player.WantedLevel > 0)
		{
			return "We don't dispatch drivers the police are after.";
		}
		if (DrivenTowTruck() != 0)
		{
			return StartJob();
		}
		if ((!Util.Exists(truck) || Util.Dead(truck) || !Function.Call<bool>(Hash.IS_VEHICLE_DRIVEABLE, truck, false)) && !SpawnDepotTruck())
		{
			return "No tow trucks available right now. Try again in a bit.";
		}
		blip = Util.SetBlip(blip, Util.Pos(truck), ContactName + " truck", 3);
		Enter(State.GetTruck);
		Log("job: get the depot truck");
		return "Your tow truck is at the depot. Get in it and we'll send you a job.";
	}

	private bool SpawnDepotTruck()
	{
		int num = Util.Joaat("towtruck");
		if (!LoadModel(num))
		{
			return false;
		}
		InputArgument argument = num;
		Vector3 depot = Depot;
		InputArgument argument2 = depot.X;
		Vector3 depot2 = Depot;
		InputArgument argument3 = depot2.Y;
		Vector3 depot3 = Depot;
		truck = Function.Call<int>(Hash.CREATE_VEHICLE, argument, argument2, argument3, depot3.Z + 0.5f, 0f, false, true, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (truck == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, truck, true, true);
		Function.Call(Hash.SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, truck, true);
		Function.Call(Hash.SET_VEHICLE_NEEDS_TO_BE_HOTWIRED, truck, false);
		Function.Call(Hash.SET_VEHICLE_DOORS_LOCKED, truck, 1);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, truck, true);
		truckFrozen = true;
		truckPlaced = PlaceTruckOnRoad();
		return true;
	}

	private bool PlaceTruckOnRoad()
	{
		if (!Util.RoadNear(Depot, out var node, out var heading) || Util.Dist2(node, Depot) > 120f)
		{
			return false;
		}
		Vector3 vector = Vector3.Zero;
		OutputArgument outputArgument = new OutputArgument();
		if (Function.Call<bool>(Hash.GET_POSITION_BY_SIDE_OF_ROAD, node.X, node.Y, node.Z, -1, outputArgument))
		{
			Vector3 result = outputArgument.GetResult<Vector3>();
			if (result != Vector3.Zero && Util.Dist2(result, node) < 12f)
			{
				vector = result;
			}
		}
		if (vector == Vector3.Zero)
		{
			float num = heading * (float)Math.PI / 180f;
			vector = node + new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f) * 3.5f;
		}
		Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, truck, vector.X, vector.Y, vector.Z + 0.5f, false, false, false);
		Function.Call(Hash.SET_ENTITY_HEADING, truck, heading);
		if (blip != null)
		{
			blip.Position = vector;
		}
		Log("depot truck placed at " + Util.Fmt(vector) + " (" + (int)Util.Dist2(vector, Depot) + " m from the depot point)");
		return true;
	}

	private static bool LoadModel(int model)
	{
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, model))
		{
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, model);
		int num = Game.GameTime + 3000;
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

	private string StartJob()
	{
		int num = weightTow + weightRepair;
		kind = ((num > 0 && Util.Rng.Next(num) >= weightTow) ? Kind.Repair : Kind.Tow);
		if (kind == Kind.Repair && !RollSides())
		{
			kind = Kind.Tow;
		}
		repairJobPay = repairPayMin + Util.Rng.Next(repairPayMax - repairPayMin + 1);
		puzzle = null;
		puzzleSide = -1;
		Vector3 position = Game.Player.Character.Position;
		if (!Util.FindRoadSpot(position, callMin, callMax, out var node, out var heading))
		{
			return "No calls nearby right now. Try again in a bit.";
		}
		if (!SpawnBrokenCar(node, heading))
		{
			return "No calls nearby right now. Try again in a bit.";
		}
		done[0] = (done[1] = false);
		working = -1;
		awaySince = -1;
		blip = Util.SetBlip(blip, carSpot, ContactName + " call", 17);
		Enter(State.ToCar);
		string text = Util.StreetName(carSpot);
		Log(string.Concat("job: ", kind, (kind != Kind.Repair) ? string.Empty : string.Concat(" (front ", sides[0], ", back ", sides[1], ", pay $", repairJobPay, ")"), " at ", Util.Fmt(carSpot), " ", text));
		string text2 = ((kind != Kind.Tow) ? "Broken-down car needs a mechanic" : "Broken-down car needs a tow");
		return text2 + ((text.Length <= 0) ? string.Empty : (" on " + text)) + ". Follow the GPS.";
	}

	private bool SpawnBrokenCar(Vector3 node, float heading)
	{
		float num = heading * (float)Math.PI / 180f;
		Vector3 vector = new Vector3((float)Math.Cos(num), (float)Math.Sin(num), 0f);
		Vector3 vector2 = node + vector * 3.5f;
		int num2 = 0;
		for (int i = 0; i < 5; i++)
		{
			if (num2 != 0)
			{
				break;
			}
			int num3 = Util.Joaat(CarModels[Util.Rng.Next(CarModels.Length)]);
			if (Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num3))
			{
				num2 = num3;
			}
		}
		if (num2 == 0 || !LoadModel(num2))
		{
			return false;
		}
		car = Function.Call<int>(Hash.CREATE_VEHICLE, num2, vector2.X, vector2.Y, vector2.Z + 0.5f, heading, false, true, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num2);
		if (car == 0)
		{
			return false;
		}
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, car, true, true);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, car, true);
		Function.Call(Hash.SET_VEHICLE_ENGINE_ON, car, false, true, true);
		Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, car, 100f);
		Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, car, 0, true);
		Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, car, 1, true);
		if (kind != Kind.Tow)
		{
			Function.Call(Hash.SET_VEHICLE_DOOR_OPEN, car, 4, false, false);
		}
		carFrozen = true;
		carSpot = vector2;
		owner = Util.SpawnWaitingPed(node + vector * 6f, heading + 90f);
		if (owner == 0)
		{
			Util.DeleteEntity(car);
			car = 0;
			return false;
		}
		ownerFrozen = true;
		return true;
	}

	private bool RollSides()
	{
		int num = sideWeights[0] + sideWeights[1] + sideWeights[2];
		if (num <= 0)
		{
			return false;
		}
		for (int i = 0; i < 50; i++)
		{
			sides[0] = RollSide();
			sides[1] = RollSide();
			if (sides[0] != Side.Clear || sides[1] != Side.Clear)
			{
				return true;
			}
		}
		sides[Util.Rng.Next(2)] = Side.Diagnosis;
		return true;
	}

	private Side RollSide()
	{
		int val = sideWeights[0] + sideWeights[1] + sideWeights[2] + sideWeights[3];
		int num = Util.Rng.Next(Math.Max(1, val));
		for (int i = 0; i < 4; i++)
		{
			if (num < sideWeights[i])
			{
				return (Side)i;
			}
			num -= sideWeights[i];
		}
		return Side.Clear;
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
			Fail(null, ownerWalks: false);
			return;
		}
		if (Util.OnMission())
		{
			Fail("Job cancelled: you're busy.", ownerWalks: false);
			return;
		}
		if (player.WantedLevel > 0)
		{
			Fail("Job cancelled. Police attention.", ownerWalks: true);
			return;
		}
		int handle = character.Handle;
		Vector3 position = character.Position;
		if (state == State.GetTruck)
		{
			if (!Util.Exists(truck) || Util.Dead(truck))
			{
				Fail("Your tow truck is gone. Call again for another.", ownerWalks: false);
				return;
			}
			float num = Util.Dist2(position, Util.Pos(truck));
			if (!truckPlaced && truckFrozen && num < 300f && (num > 150f || num < 120f || !Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, truck)))
			{
				truckPlaced = PlaceTruckOnRoad();
			}
			if (truckFrozen && (truckPlaced || num < 60f) && num < 120f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, truck))
			{
				Function.Call(Hash.FREEZE_ENTITY_POSITION, truck, false);
				Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, truck, 5f);
				truckFrozen = false;
			}
			if (DrivenTowTruck() != 0)
			{
				Util.RemoveBlip(blip);
				blip = null;
				state = State.Idle;
				string text = StartJob();
				Msg((state != State.Idle) ? "New job" : "No job", text);
			}
			return;
		}
		if (!Util.Exists(car) || Util.Dead(car))
		{
			Fail("The car's gone. Job cancelled.", ownerWalks: true);
			return;
		}
		if (!Util.Exists(owner) || Util.Dead(owner))
		{
			Fail("The owner is gone. Job cancelled.", ownerWalks: false);
			return;
		}
		int num2 = DrivenTowTruck();
		if (num2 != 0)
		{
			truck = num2;
		}
		bool flag = Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false);
		Vector3 b = Util.Pos(car);
		float num3 = Util.Dist2(position, b);
		if (!flag)
		{
			float val = ((!Util.Exists(truck) || Util.Dead(truck)) ? float.MaxValue : Util.Dist2(position, Util.Pos(truck)));
			if (Math.Min(val, num3) > awayM)
			{
				if (awaySince < 0)
				{
					awaySince = now;
				}
				else if (now - awaySince > awayMs)
				{
					Fail("You wandered off. Job cancelled.", ownerWalks: true);
					return;
				}
			}
			else
			{
				awaySince = -1;
			}
		}
		else
		{
			awaySince = -1;
		}
		KeepWaiting(num3);
		switch (state)
		{
		case State.ToCar:
			if (num3 < 40f)
			{
				Util.RemoveBlip(blip);
				blip = null;
				if (kind == Kind.Tow)
				{
					Msg("On scene", "Hook the car up to your truck.");
					Enter(State.Hooking);
				}
				else
				{
					Msg("On scene", "Check the car: front and back.");
					Enter(State.Repairing);
				}
			}
			break;
		case State.Repairing:
			StepRepair(now, handle, position, flag);
			break;
		case State.Hooking:
			if (Util.Exists(truck) && Function.Call<bool>(Hash.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, truck, car))
			{
				Function.Call(Hash.FREEZE_ENTITY_POSITION, owner, false);
				ownerFrozen = false;
				Function.Call(Hash.CLEAR_PED_TASKS, owner);
				Function.Call(Hash.TASK_ENTER_VEHICLE, owner, truck, 20000, 0, 1f, 1, 0);
				Enter(State.Boarding);
			}
			break;
		case State.Boarding:
			if (!Function.Call<bool>(Hash.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, truck, car))
			{
				Enter(State.Hooking);
			}
			else if (Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, owner, truck, false))
			{
				dropIndex = Util.Rng.Next(Dropoffs.Length);
				blip = Util.SetBlip(blip, Dropoffs[dropIndex], ContactName + " drop-off", 17);
				Enter(State.Routing);
			}
			else if (now - stateSince > 20000)
			{
				Function.Call(Hash.TASK_ENTER_VEHICLE, owner, truck, 20000, 0, 1f, 1, 0);
				stateSince = now;
			}
			break;
		case State.Routing:
		{
			bool flag2 = Function.Call<bool>(Hash.GET_GPS_BLIP_ROUTE_FOUND);
			if (flag2 || now - stateSince > 3000)
			{
				int num5 = (flag2 ? Function.Call<int>(Hash.GET_GPS_BLIP_ROUTE_LENGTH) : 0);
				routeMeters = ((num5 <= 0) ? (Util.Dist2(position, Dropoffs[dropIndex]) * 1.3f) : ((float)num5));
				pay = ((kind != Kind.Combo) ? ((int)Math.Round(towBase + towPerKm * routeMeters / 1000f)) : repairJobPay);
				Msg("Tow started", "Take it to " + DropoffNames[dropIndex] + ". " + (routeMeters / 1000f).ToString("0.0") + " km, pay $" + pay + ".");
				Log("tow: to " + DropoffNames[dropIndex] + ", route " + (int)routeMeters + " m, pay $" + pay);
				Enter(State.Towing);
			}
			break;
		}
		case State.Towing:
		{
			if (!Function.Call<bool>(Hash.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, truck, car))
			{
				if (stateSince >= 0 && now - stateSince > 2000)
				{
					Msg("Car came loose", "Hook it back up.");
					Util.RemoveBlip(blip);
					blip = null;
					Enter(State.Hooking);
				}
				break;
			}
			float num4 = Function.Call<float>(Hash.GET_ENTITY_SPEED, truck);
			if (num2 != 0 && Util.Dist2(position, Dropoffs[dropIndex]) < 25f && num4 < 1.5f)
			{
				Function.Call(Hash.DETACH_VEHICLE_FROM_TOW_TRUCK, truck, car);
				Function.Call(Hash.TASK_LEAVE_VEHICLE, owner, truck, 0);
				Util.RemoveBlip(blip);
				blip = null;
				Enter(State.Leaving);
			}
			break;
		}
		case State.Leaving:
			if (!Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, owner, truck, false) || now - stateSince > 8000)
			{
				Complete(pay, "Car delivered");
			}
			break;
		}
	}

	private void KeepWaiting(float dCar)
	{
		if (carFrozen && dCar < 100f && Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, car))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, car, false);
			Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, car, 5f);
			carFrozen = false;
		}
		if (ownerFrozen && state != State.Boarding && dCar < 100f && Util.GroundAndRelease(owner))
		{
			ownerFrozen = false;
		}
	}

	private Vector3 MarkerPos(int i)
	{
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		Function.Call(Hash.GET_MODEL_DIMENSIONS, Function.Call<int>(Hash.GET_ENTITY_MODEL, car), outputArgument, outputArgument2);
		Vector3 result = outputArgument.GetResult<Vector3>();
		Vector3 result2 = outputArgument2.GetResult<Vector3>();
		float num = ((i != 0) ? (result.Y - 0.6f) : (result2.Y + 0.6f));
		Vector3 result3 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, car, 0f, num, 0f);
		result3.Z = Util.Pos(car).Z;
		return result3;
	}

	private void StepRepair(int now, int me, Vector3 myPos, bool inVeh)
	{
		helpText = null;
		if (puzzle != null)
		{
			if (!puzzle.Over)
			{
				if (!inVeh)
				{
					HelpNearMarkers(myPos);
				}
				return;
			}
			Log("puzzle " + SideNames[puzzleSide] + " " + puzzle.Kind + ((!puzzle.Solved) ? " failed" : " solved"));
			if (!puzzle.Solved)
			{
				puzzle = null;
				puzzleSide = -1;
				kind = Kind.Combo;
				Msg("Can't fix it here", "It needs a shop. Hook it up to your truck.");
				Function.Call(Hash.SET_VEHICLE_DOOR_SHUT, car, 4, false);
				Enter(State.Hooking);
				return;
			}
			done[puzzleSide] = true;
			puzzle = null;
			puzzleSide = -1;
			if (!done[0] || !done[1])
			{
				Msg((!done[0]) ? "Back done" : "Front done", (!done[0]) ? "Now check the front." : "Now check the back.");
			}
		}
		if (inVeh)
		{
			working = -1;
		}
		else
		{
			for (int i = 0; i < 2; i++)
			{
				if (done[i])
				{
					continue;
				}
				Vector3 b = MarkerPos(i);
				bool flag = Util.Dist2(myPos, b) < 1.2f && Math.Abs(myPos.Z - b.Z) < 2.5f;
				if (working == i)
				{
					if (!flag)
					{
						working = -1;
						Help("Stay at the car to finish.");
					}
					else if (now - workStart >= repairMs)
					{
						working = -1;
						Inspect(i);
						if (puzzle != null)
						{
							return;
						}
					}
					else
					{
						Help("Working... " + (int)Math.Ceiling((double)(repairMs - (now - workStart)) / 1000.0) + "s");
					}
				}
				else if (flag && working < 0)
				{
					if (!useButton)
					{
						working = i;
						workStart = now;
					}
					else
					{
						Help("Press ~INPUT_CONTEXT~ to work on the " + ((i != 0) ? "back" : "front") + ".");
					}
				}
			}
		}
		if (done[0] && done[1])
		{
			helpText = null;
			FinishRepair();
		}
	}

	private void Inspect(int i)
	{
		Side side = sides[i];
		if (side == Side.Clear)
		{
			done[i] = true;
			Msg(SideNames[i] + "'s fine", (done[0] && done[1]) ? string.Empty : ((!done[0]) ? "Now check the front." : "Now check the back."));
			Log("inspect " + SideNames[i] + ": all clear");
			return;
		}
		Random rng = Util.Rng;
		switch (side)
		{
		case Side.Gauges:
			puzzle = new GaugePuzzle(SideNames[i], rng);
			break;
		case Side.Tuning:
			puzzle = new TuningPuzzle(SideNames[i], rng, tuningTries);
			break;
		default:
			puzzle = new DiagnosisPuzzle(SideNames[i], rng, diagFee);
			break;
		}
		puzzleSide = i;
		puzzle.Send = delegate(string subject, string text)
		{
			Msg(subject, text);
		};
		puzzle.TryPay = delegate(int amount)
		{
			if (Game.Player.Money < amount)
			{
				return false;
			}
			Game.Player.Money -= amount;
			return true;
		};
		Log("inspect " + SideNames[i] + ": " + puzzle.Kind + ", answer " + puzzle.Answer);
		puzzle.Begin();
	}

	private void HelpNearMarkers(Vector3 myPos)
	{
		for (int i = 0; i < 2; i++)
		{
			if (!done[i] && i != puzzleSide)
			{
				Vector3 b = MarkerPos(i);
				if (Util.Dist2(myPos, b) < 1.2f && Math.Abs(myPos.Z - b.Z) < 2.5f)
				{
					Help("Finish the " + SideNames[puzzleSide].ToLowerInvariant() + " first (use your phone).");
				}
			}
		}
	}

	public override void Extras(List<PuzzleContact> list)
	{
		if (state == State.Repairing && puzzle != null && !puzzle.Over)
		{
			puzzle.Contacts(list);
		}
	}

	public override void CallExtra(int id)
	{
		if (state == State.Repairing && puzzle != null && !puzzle.Over)
		{
			puzzle.Call(id);
		}
	}

	private void TryStart(int now, Vector3 myPos)
	{
		if (state != State.Repairing || !useButton || working >= 0 || puzzle != null || (!Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, button) && !Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, button)))
		{
			return;
		}
		for (int i = 0; i < 2; i++)
		{
			if (!done[i])
			{
				Vector3 b = MarkerPos(i);
				if (Util.Dist2(myPos, b) < 1.2f && Math.Abs(myPos.Z - b.Z) < 2.5f)
				{
					working = i;
					workStart = now;
					break;
				}
			}
		}
	}

	private void FinishRepair()
	{
		Function.Call(Hash.SET_VEHICLE_FIXED, car);
		Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, car, 1000f);
		Function.Call(Hash.SET_VEHICLE_DOOR_SHUT, car, 4, false);
		Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, car, 0, false);
		Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, car, 1, false);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, owner, false);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, owner, false);
		Function.Call(Hash.CLEAR_PED_TASKS, owner);
		Function.Call(Hash.TASK_ENTER_VEHICLE, owner, car, 15000, -1, 1f, 1, 0);
		Complete(repairJobPay, "Car fixed");
	}

	private void Help(string text)
	{
		helpText = text;
	}

	private static void ShowHelp(string text)
	{
		Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
		Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, false, -1);
	}

	public override void Frame()
	{
		if (state != State.Repairing || car == 0 || !Util.Exists(car))
		{
			return;
		}
		Vector3 position = Game.Player.Character.Position;
		if (Util.Dist2(position, Util.Pos(car)) > 40f)
		{
			return;
		}
		TryStart(Game.GameTime, position);
		if (helpText != null)
		{
			ShowHelp(helpText);
		}
		for (int i = 0; i < 2; i++)
		{
			if (!done[i] && i != puzzleSide)
			{
				Vector3 vector = MarkerPos(i);
				Function.Call(Hash.DRAW_MARKER, 1, vector.X, vector.Y, vector.Z - 1f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 0.6f, 255, 200, 0, 120, false, false, 2, false, 0, 0, false);
			}
		}
	}

	private void Complete(int amount, string subject)
	{
		Game.Player.Money += amount;
		Msg(subject, "+$" + amount + ". Thanks for working with " + ContactName + ".");
		Log(string.Concat("done (", kind, "): paid $", amount));
		if (kind == Kind.Repair)
		{
			ReleaseLater(owner, car);
		}
		else
		{
			Util.ReleasePed(owner, walkOff: true);
			ReleaseEntity(car);
		}
		Clear();
	}

	private void ReleaseLater(int ped, int veh)
	{
		pendingOwner = ped;
		pendingCar = veh;
		pendingUntil = Game.GameTime + 20000;
	}

	public override void Background()
	{
		if (pendingOwner == 0)
		{
			return;
		}
		bool flag = !Util.Exists(pendingOwner) || Util.Dead(pendingOwner) || !Util.Exists(pendingCar);
		if (!flag && Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, pendingOwner, pendingCar, false))
		{
			Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, pendingOwner, pendingCar, 15f, 786603);
			Function.Call(Hash.SET_PED_KEEP_TASK, pendingOwner, true);
			flag = true;
		}
		if (!flag && Game.GameTime <= pendingUntil)
		{
			return;
		}
		if (Util.Exists(pendingOwner))
		{
			Entity entity = Entity.FromHandle(pendingOwner);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		ReleaseEntity(pendingCar);
		pendingOwner = (pendingCar = 0);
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

	private void Fail(string message, bool ownerWalks)
	{
		if (message != null)
		{
			Msg("Job cancelled", message);
		}
		Log("cancel: " + (message ?? "player dead"));
		if (Util.Exists(truck) && Util.Exists(car) && Function.Call<bool>(Hash.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, truck, car))
		{
			Function.Call(Hash.DETACH_VEHICLE_FROM_TOW_TRUCK, truck, car);
		}
		Util.ReleasePed(owner, ownerWalks);
		ReleaseEntity(car);
		Clear();
	}

	private void Clear()
	{
		Util.RemoveBlip(blip);
		blip = null;
		car = (owner = 0);
		carFrozen = (ownerFrozen = false);
		puzzle = null;
		puzzleSide = -1;
		working = -1;
		awaySince = -1;
		state = State.Idle;
	}

	public override void Abort()
	{
		Util.RemoveBlip(blip);
		blip = null;
		Util.DeleteEntity(owner);
		Util.DeleteEntity(car);
		if (pendingOwner != 0)
		{
			Util.DeleteEntity(pendingOwner);
		}
		if (pendingCar != 0)
		{
			Util.DeleteEntity(pendingCar);
		}
		ReleaseEntity(truck);
		car = (owner = (pendingOwner = (pendingCar = 0)));
		state = State.Idle;
	}

	private void Enter(State s)
	{
		state = s;
		stateSince = Game.GameTime;
	}
}
