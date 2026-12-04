using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

public class FoodJob : Job
{
	private class Spot
	{
		public string Cat;

		public string Name;

		public Vector3 P;

		public Vector3 Curb;

		public float CurbHeading;

		public Vector3 Door;

		public bool DoorReady;
	}

	private enum State
	{
		Idle,
		ToRestaurant,
		Routing,
		ToCustomer,
		Handoff
	}

	private const string S = "rydemeat";

	private readonly float baseFare;

	private readonly float perKm;

	private readonly float pickupMin;

	private readonly float pickupMax;

	private readonly float dropoffMin;

	private readonly float dropoffMax;

	private readonly float awayM;

	private readonly float maxCurb;

	private readonly int awayMs;

	private const float TipSpeedWeight = 0.9f;

	private static readonly float[] TipBandScore = new float[5] { 0.1f, 0.4f, 0.7f, 0.95f, 1f };

	private static readonly float[] TipBandShare = new float[5] { 0f, 0.18f, 0.25f, 0.3f, 1f };

	private const int OrderMin = 20;

	private const int OrderMax = 90;

	private const float ArriveMetres = 60f;

	private readonly List<Spot> restaurants = new List<Spot>();

	private readonly List<Spot> dropoffs = new List<Spot>();

	private State state;

	private int stateSince;

	private Spot shop;

	private Spot cust;

	private Blip blip;

	private int jobVeh;

	private int awaySince = -1;

	private float routeMeters;

	private int pay;

	private int orderTotal;

	private int orderStart;

	private int estimateMs;

	private int collisions;

	private int arriveAt = -1;

	private bool wasColliding;

	private Vector3 tripFrom;

	private readonly BodyWatch body = new BodyWatch();

	private readonly TipPayout tipPay = new TipPayout("[food]");

	private const string BagModel = "prop_food_bag1";

	private const int BONE_R_HAND = 57005;

	private int bag;

	private int customer;

	private bool custFrozen;

	private bool custPlaced;

	private bool animRequested;

	public override bool Active => state != State.Idle;

	public FoodJob()
	{
		ContactName = JobSettings.Str("rydemeat", "ContactName", "RydeMeat");
		ContactIndex = Math.Max(0, (int)JobSettings.Num("rydemeat", "ContactIndex", 41f));
		RequestKey = JobSettings.Key("rydemeat", "RequestKey");
		baseFare = JobSettings.Num("rydemeat", "BaseFare", 10f);
		perKm = JobSettings.Num("rydemeat", "PerKm", 8f);
		pickupMin = JobSettings.Num("rydemeat", "PickupMin", 100f);
		pickupMax = Math.Max(pickupMin + 100f, JobSettings.Num("rydemeat", "PickupMax", 2500f));
		dropoffMin = JobSettings.Num("rydemeat", "DropoffMin", 500f);
		dropoffMax = Math.Max(dropoffMin + 100f, JobSettings.Num("rydemeat", "DropoffMax", 3500f));
		awayM = JobSettings.Num("rydemeat", "AwayMetres", 60f);
		awayMs = (int)(JobSettings.Num("rydemeat", "AwaySeconds", 20f) * 1000f);
		maxCurb = JobSettings.Num("rydemeat", "MaxCurbMetres", 60f);
		LoadLocations();
	}

	private void Msg(string subject, string text)
	{
		Util.Msg(ContactName, subject, text);
	}

	private void Log(string s)
	{
		Util.Log("[food] " + s);
	}

	public override void Background()
	{
		tipPay.Step(Game.GameTime);
	}

	private void LoadLocations()
	{
		string path = Path.Combine(JobSettings.Dir ?? string.Empty, "RydeMeat_locations.txt");
		string[] array;
		try
		{
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "; RydeMeat locations. One per line: category, name, x, y, z\r\n; categories: restaurant (pickups), house, apartment, office, hotel, hospital (drop-offs)\r\n; x, y, z is the door or the building. The curb is found automatically (nearest road).\r\n; Delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nrestaurant, Restaurant, -236.10, -776.60, 34.30\r\nrestaurant, Restaurant, -1306.40, -1348.40, 5.20\r\nrestaurant, Restaurant, -1268.60, -1201.70, 5.60\r\nrestaurant, Restaurant, 386.70, -322.20, 48.00\r\nrestaurant, Restaurant, -1184.90, -1408.20, 4.60\r\nrestaurant, Restaurant, -1386.50, -741.00, 25.90\r\nrestaurant, Restaurant, -1346.00, -654.30, 29.40\r\nrestaurant, Restaurant, -2210.90, -382.20, 15.10\r\nrestaurant, Restaurant, -1261.70, -764.60, 23.00\r\nrestaurant, Restaurant, -861.00, -1138.10, 7.40\r\nrestaurant, Restaurant, 1093.10, -360.70, 68.10\r\nrestaurant, Restaurant, -1166.30, -1266.20, 6.80\r\nrestaurant, Restaurant, -1238.00, -1244.80, 7.50\r\nrestaurant, Restaurant, -1120.40, -1343.10, 6.00\r\nrestaurant, Restaurant, -242.10, 282.20, 92.80\r\nrestaurant, Restaurant, 502.20, 115.30, 98.00\r\nrestaurant, Casey's Diner, 797.00, -735.50, 29.10\r\nrestaurant, Restaurant, -1595.70, -985.90, 17.00\r\nrestaurant, Restaurant, -1390.20, -919.90, 12.00\r\nrestaurant, Restaurant, -1113.70, -1455.50, 5.30\r\nrestaurant, Restaurant, -1232.50, -1183.90, 8.80\r\nrestaurant, Restaurant, -1.10, 234.20, 110.00\r\nrestaurant, Restaurant, -796.30, -631.90, 30.20\r\nrestaurant, Restaurant, 14.30, -167.80, 56.60\r\nrestaurant, Restaurant, 1237.10, -355.50, 70.20\r\nrestaurant, Restaurant, 98.90, 206.60, 109.70\r\nrestaurant, Restaurant, -1128.90, -1373.00, 6.00\r\nrestaurant, Bean Machine, 274.60, -966.50, 30.50\r\nrestaurant, Restaurant, -719.80, 258.90, 80.80\r\nrestaurant, Restaurant, -806.00, -1354.00, 8.00\r\nrestaurant, Restaurant, -1028.00, -1379.00, 6.00\r\nrestaurant, Restaurant, -1347.80, -1219.00, 6.40\r\nrestaurant, Restaurant, -212.10, -37.50, 51.50\r\nrestaurant, Restaurant, -1176.50, -1532.70, 4.40\r\nrestaurant, Restaurant, -375.70, 268.60, 87.00\r\nrestaurant, Restaurant, 445.90, -1241.30, 31.00\r\nrestaurant, Restaurant, -524.30, -683.10, 35.10\r\nrestaurant, Restaurant, -638.50, -1248.60, 13.40\r\nrestaurant, Restaurant, -1218.60, -1096.20, 8.80\r\nrestaurant, Restaurant, -1332.70, -1281.90, 5.40\r\nrestaurant, Taco Bomb, -657.90, -679.50, 32.60\r\nrestaurant, Restaurant, -1169.50, -1438.10, 4.40\r\nrestaurant, Restaurant, -3414.10, 960.30, 8.60\r\n; Added 2026-12-02. Drive-thrus: Working Drive Thrus by NotCrunchyTaco (decompiled source).\r\nrestaurant, Up-n-Atom, 96.52, 284.65, 108.97\r\nrestaurant, Burger Shot, -1180.38, -882.27, 12.85\r\nrestaurant, Lucky Plucker, 145.35, -1461.39, 28.14\r\nrestaurant, The Hen House, -297.56, 6251.79, 30.47\r\n; FoodShops by justalemon (MIT). Big O are outdoor stands; the last three are counters of add-on interiors,\r\n; so without those interiors the spot sits inside the building shell.\r\nrestaurant, Big O Fruit Juice, 2741.65, 4412.86, 47.62\r\nrestaurant, Big O Fruit Juice, -441.09, 1595.06, 357.47\r\nrestaurant, Chihuahua Hotdogs, 44.74, -1004.44, 28.30\r\nrestaurant, Taco Farmer, 11.27, -1605.59, 28.35\r\nrestaurant, Restaurant, 124.25, -1034.76, 28.27\r\n; Street food stands: Rockstar map prop positions (DurtyFree gta-v-data-dumps worldFoodStands.json).\r\nrestaurant, Burger Stand, 245.27, 163.20, 103.95\r\nrestaurant, Burger Stand, 404.83, 105.87, 100.37\r\nrestaurant, Burger Stand, 822.93, -2976.33, 5.02\r\nrestaurant, Hot Dog Stand, -1637.46, -1083.62, 12.05\r\nrestaurant, Hot Dog Stand, -1630.15, -1076.75, 12.02\r\nrestaurant, Hot Dog Stand, -1515.91, -951.26, 8.33\r\nrestaurant, Burger Stand, -1856.30, -1223.41, 12.02\r\nrestaurant, Burger Stand, -1785.74, -1175.48, 12.02\r\nrestaurant, Burger Stand, -1694.76, -1072.52, 12.01\r\nrestaurant, Burger Stand, -1692.64, -1135.12, 12.14\r\nrestaurant, Hot Dog Stand, -1772.73, -1160.24, 12.02\r\nrestaurant, Hot Dog Stand, -1720.64, -1103.37, 12.01\r\nrestaurant, Hot Dog Stand, -1835.74, -1233.31, 12.02\r\nrestaurant, Hot Dog Stand, -1684.06, -1124.67, 12.15\r\nrestaurant, Burger Stand, -1233.10, -1486.16, 3.37\r\nrestaurant, Hot Dog Stand, -1221.01, -1504.71, 3.37\r\nrestaurant, Hot Dog Stand, -1248.63, -1473.70, 3.26\r\nrestaurant, Burger Stand, -1268.61, -1434.21, 3.35\r\nrestaurant, Hot Dog Stand, -1407.26, -1494.77, 1.75\r\nrestaurant, Hot Dog Stand, -1322.23, -1653.38, 1.79\r\nrestaurant, Hot Dog Stand, -1285.18, -1697.57, 1.93\r\nhouse, House, -784.72, 459.77, 100.39\r\nhouse, House, -762.21, 430.96, 100.20\r\nhouse, House, -678.01, 512.13, 113.53\r\nhouse, House, -640.92, 520.61, 109.88\r\nhouse, House, -622.84, 488.88, 108.88\r\nhouse, House, -595.55, 530.28, 107.75\r\nhouse, House, -536.67, 477.36, 103.19\r\nhouse, House, -526.64, 516.97, 112.94\r\nhouse, House, -554.48, 541.26, 110.71\r\nhouse, House, -500.82, 551.92, 120.60\r\nhouse, House, -418.09, 568.99, 125.06\r\nhouse, House, -411.06, 529.18, 122.18\r\nhouse, House, -348.73, 514.95, 120.65\r\nhouse, House, -355.93, 469.76, 112.65\r\nhouse, House, -908.66, 693.67, 151.44\r\nhouse, House, -951.28, 682.65, 153.58\r\nhouse, House, -1056.34, 761.34, 167.32\r\nhouse, House, -1130.87, 784.44, 163.89\r\nhouse, House, -1117.77, 761.48, 164.29\r\nhouse, House, -962.70, 814.09, 177.57\r\nhouse, House, -867.34, 785.00, 191.93\r\nhouse, House, 80.09, 486.26, 148.20\r\nhouse, House, 57.56, 449.68, 147.03\r\nhouse, House, -110.05, 501.83, 143.38\r\nhouse, House, 385.18, -1881.78, 26.03\r\nhouse, House, 412.47, -1856.38, 27.32\r\nhouse, House, 427.21, -1842.09, 28.46\r\nhouse, House, 348.77, -1820.95, 28.89\r\nhouse, House, 329.42, -1845.80, 27.75\r\nhouse, House, 192.29, -1883.23, 25.06\r\nhouse, House, 171.52, -1871.53, 24.40\r\nhouse, House, 128.24, -1897.02, 23.67\r\nhouse, House, 130.60, -1853.22, 25.23\r\nhouse, House, 76.36, -1948.10, 21.17\r\nhouse, House, 101.03, -1912.16, 21.41\r\nhouse, House, 126.73, -1930.12, 21.38\r\nhouse, House, 114.25, -1961.19, 21.33\r\nhouse, House, -1076.33, -1026.96, 4.54\r\nhouse, House, -1064.64, -1057.42, 6.41\r\nhouse, House, -1054.07, -1000.20, 6.41\r\nhouse, House, -985.89, -1121.74, 4.55\r\nhouse, House, -1024.42, -1140.00, 2.75\r\nhouse, House, -1074.13, -1152.73, 2.16\r\nhouse, House, -869.53, -1103.41, 6.45\r\nhouse, House, 1662.07, 4776.19, 42.07\r\nhouse, House, 1664.04, 4739.68, 42.01\r\nhouse, House, -360.24, 6260.61, 31.90\r\nhouse, House, -366.57, 6214.12, 31.84\r\nhouse, House, -447.87, 6260.25, 30.05\r\nhouse, House, -245.99, 6414.45, 31.46\r\nhouse, House, -9.59, 6654.23, 31.70\r\nhouse, House, 25.10, 6601.76, 32.47\r\nhouse, House, -159.84, 6432.65, 31.93\r\nhouse, House, -149.98, 6416.07, 31.92\r\napartment, South Rockford Drive, -667.02, -1105.24, 14.63\r\napartment, Morningwood Blvd, -1288.52, -430.51, 35.15\r\napartment, Integrity Way, 269.73, -640.75, 42.02\r\napartment, Tinsel Towers, -619.29, 37.69, 43.59\r\napartment, Fantastic Plaza, 291.52, -1078.67, 29.41\r\noffice, Office, -1006.99, -477.79, 49.02\r\noffice, Office, -1074.85, -250.40, 36.74\r\noffice, Office, -1908.89, -573.54, 18.10\r\napartment, Apartment building, -13.08, -593.62, 93.03\r\napartment, Apartment building, -925.55, -374.22, 102.23\r\napartment, Apartment building, -889.30, -451.78, 119.33\r\napartment, Apartment building, -791.29, 338.07, 200.41\r\napartment, Apartment building, -1468.02, -529.94, 62.35\r\napartment, Apartment building, -282.30, -954.78, 85.30\r\napartment, Apartment building, -475.05, -706.68, 46.20\r\noffice, Office, 108.25, -753.54, 44.75\r\nhospital, Pillbox Hill Medical Center, 311.25, -592.42, 42.33\r\noffice, Office, -139.54, -629.08, 167.82\r\noffice, Office, -73.80, -818.96, 242.39\r\noffice, Office, -1573.85, -571.03, 107.52\r\noffice, Office, -1384.56, -478.27, 71.04\r\napartment, Apartment building, 976.64, 70.29, 115.16\r\noffice, Office, 384.81, -60.73, 102.36\r\noffice, Office, -1003.91, -759.60, 60.89\r\noffice, Office, -589.48, -716.53, 112.01\r\nhospital, Paleto Bay Medical Center, -252.43, 6312.25, 32.34\r\nhotel, The Richman Hotel, -1330.91, 340.87, 64.08\r\nhotel, Diamond Casino & Resort, 925.33, 46.15, 80.91\r\n");
			}
			array = File.ReadAllLines(path);
		}
		catch (Exception)
		{
			array = "; RydeMeat locations. One per line: category, name, x, y, z\r\n; categories: restaurant (pickups), house, apartment, office, hotel, hospital (drop-offs)\r\n; x, y, z is the door or the building. The curb is found automatically (nearest road).\r\n; Delete or fix a bad line, or add your own. Lines starting with ; are ignored.\r\nrestaurant, Restaurant, -236.10, -776.60, 34.30\r\nrestaurant, Restaurant, -1306.40, -1348.40, 5.20\r\nrestaurant, Restaurant, -1268.60, -1201.70, 5.60\r\nrestaurant, Restaurant, 386.70, -322.20, 48.00\r\nrestaurant, Restaurant, -1184.90, -1408.20, 4.60\r\nrestaurant, Restaurant, -1386.50, -741.00, 25.90\r\nrestaurant, Restaurant, -1346.00, -654.30, 29.40\r\nrestaurant, Restaurant, -2210.90, -382.20, 15.10\r\nrestaurant, Restaurant, -1261.70, -764.60, 23.00\r\nrestaurant, Restaurant, -861.00, -1138.10, 7.40\r\nrestaurant, Restaurant, 1093.10, -360.70, 68.10\r\nrestaurant, Restaurant, -1166.30, -1266.20, 6.80\r\nrestaurant, Restaurant, -1238.00, -1244.80, 7.50\r\nrestaurant, Restaurant, -1120.40, -1343.10, 6.00\r\nrestaurant, Restaurant, -242.10, 282.20, 92.80\r\nrestaurant, Restaurant, 502.20, 115.30, 98.00\r\nrestaurant, Casey's Diner, 797.00, -735.50, 29.10\r\nrestaurant, Restaurant, -1595.70, -985.90, 17.00\r\nrestaurant, Restaurant, -1390.20, -919.90, 12.00\r\nrestaurant, Restaurant, -1113.70, -1455.50, 5.30\r\nrestaurant, Restaurant, -1232.50, -1183.90, 8.80\r\nrestaurant, Restaurant, -1.10, 234.20, 110.00\r\nrestaurant, Restaurant, -796.30, -631.90, 30.20\r\nrestaurant, Restaurant, 14.30, -167.80, 56.60\r\nrestaurant, Restaurant, 1237.10, -355.50, 70.20\r\nrestaurant, Restaurant, 98.90, 206.60, 109.70\r\nrestaurant, Restaurant, -1128.90, -1373.00, 6.00\r\nrestaurant, Bean Machine, 274.60, -966.50, 30.50\r\nrestaurant, Restaurant, -719.80, 258.90, 80.80\r\nrestaurant, Restaurant, -806.00, -1354.00, 8.00\r\nrestaurant, Restaurant, -1028.00, -1379.00, 6.00\r\nrestaurant, Restaurant, -1347.80, -1219.00, 6.40\r\nrestaurant, Restaurant, -212.10, -37.50, 51.50\r\nrestaurant, Restaurant, -1176.50, -1532.70, 4.40\r\nrestaurant, Restaurant, -375.70, 268.60, 87.00\r\nrestaurant, Restaurant, 445.90, -1241.30, 31.00\r\nrestaurant, Restaurant, -524.30, -683.10, 35.10\r\nrestaurant, Restaurant, -638.50, -1248.60, 13.40\r\nrestaurant, Restaurant, -1218.60, -1096.20, 8.80\r\nrestaurant, Restaurant, -1332.70, -1281.90, 5.40\r\nrestaurant, Taco Bomb, -657.90, -679.50, 32.60\r\nrestaurant, Restaurant, -1169.50, -1438.10, 4.40\r\nrestaurant, Restaurant, -3414.10, 960.30, 8.60\r\n; Added 2026-12-02. Drive-thrus: Working Drive Thrus by NotCrunchyTaco (decompiled source).\r\nrestaurant, Up-n-Atom, 96.52, 284.65, 108.97\r\nrestaurant, Burger Shot, -1180.38, -882.27, 12.85\r\nrestaurant, Lucky Plucker, 145.35, -1461.39, 28.14\r\nrestaurant, The Hen House, -297.56, 6251.79, 30.47\r\n; FoodShops by justalemon (MIT). Big O are outdoor stands; the last three are counters of add-on interiors,\r\n; so without those interiors the spot sits inside the building shell.\r\nrestaurant, Big O Fruit Juice, 2741.65, 4412.86, 47.62\r\nrestaurant, Big O Fruit Juice, -441.09, 1595.06, 357.47\r\nrestaurant, Chihuahua Hotdogs, 44.74, -1004.44, 28.30\r\nrestaurant, Taco Farmer, 11.27, -1605.59, 28.35\r\nrestaurant, Restaurant, 124.25, -1034.76, 28.27\r\n; Street food stands: Rockstar map prop positions (DurtyFree gta-v-data-dumps worldFoodStands.json).\r\nrestaurant, Burger Stand, 245.27, 163.20, 103.95\r\nrestaurant, Burger Stand, 404.83, 105.87, 100.37\r\nrestaurant, Burger Stand, 822.93, -2976.33, 5.02\r\nrestaurant, Hot Dog Stand, -1637.46, -1083.62, 12.05\r\nrestaurant, Hot Dog Stand, -1630.15, -1076.75, 12.02\r\nrestaurant, Hot Dog Stand, -1515.91, -951.26, 8.33\r\nrestaurant, Burger Stand, -1856.30, -1223.41, 12.02\r\nrestaurant, Burger Stand, -1785.74, -1175.48, 12.02\r\nrestaurant, Burger Stand, -1694.76, -1072.52, 12.01\r\nrestaurant, Burger Stand, -1692.64, -1135.12, 12.14\r\nrestaurant, Hot Dog Stand, -1772.73, -1160.24, 12.02\r\nrestaurant, Hot Dog Stand, -1720.64, -1103.37, 12.01\r\nrestaurant, Hot Dog Stand, -1835.74, -1233.31, 12.02\r\nrestaurant, Hot Dog Stand, -1684.06, -1124.67, 12.15\r\nrestaurant, Burger Stand, -1233.10, -1486.16, 3.37\r\nrestaurant, Hot Dog Stand, -1221.01, -1504.71, 3.37\r\nrestaurant, Hot Dog Stand, -1248.63, -1473.70, 3.26\r\nrestaurant, Burger Stand, -1268.61, -1434.21, 3.35\r\nrestaurant, Hot Dog Stand, -1407.26, -1494.77, 1.75\r\nrestaurant, Hot Dog Stand, -1322.23, -1653.38, 1.79\r\nrestaurant, Hot Dog Stand, -1285.18, -1697.57, 1.93\r\nhouse, House, -784.72, 459.77, 100.39\r\nhouse, House, -762.21, 430.96, 100.20\r\nhouse, House, -678.01, 512.13, 113.53\r\nhouse, House, -640.92, 520.61, 109.88\r\nhouse, House, -622.84, 488.88, 108.88\r\nhouse, House, -595.55, 530.28, 107.75\r\nhouse, House, -536.67, 477.36, 103.19\r\nhouse, House, -526.64, 516.97, 112.94\r\nhouse, House, -554.48, 541.26, 110.71\r\nhouse, House, -500.82, 551.92, 120.60\r\nhouse, House, -418.09, 568.99, 125.06\r\nhouse, House, -411.06, 529.18, 122.18\r\nhouse, House, -348.73, 514.95, 120.65\r\nhouse, House, -355.93, 469.76, 112.65\r\nhouse, House, -908.66, 693.67, 151.44\r\nhouse, House, -951.28, 682.65, 153.58\r\nhouse, House, -1056.34, 761.34, 167.32\r\nhouse, House, -1130.87, 784.44, 163.89\r\nhouse, House, -1117.77, 761.48, 164.29\r\nhouse, House, -962.70, 814.09, 177.57\r\nhouse, House, -867.34, 785.00, 191.93\r\nhouse, House, 80.09, 486.26, 148.20\r\nhouse, House, 57.56, 449.68, 147.03\r\nhouse, House, -110.05, 501.83, 143.38\r\nhouse, House, 385.18, -1881.78, 26.03\r\nhouse, House, 412.47, -1856.38, 27.32\r\nhouse, House, 427.21, -1842.09, 28.46\r\nhouse, House, 348.77, -1820.95, 28.89\r\nhouse, House, 329.42, -1845.80, 27.75\r\nhouse, House, 192.29, -1883.23, 25.06\r\nhouse, House, 171.52, -1871.53, 24.40\r\nhouse, House, 128.24, -1897.02, 23.67\r\nhouse, House, 130.60, -1853.22, 25.23\r\nhouse, House, 76.36, -1948.10, 21.17\r\nhouse, House, 101.03, -1912.16, 21.41\r\nhouse, House, 126.73, -1930.12, 21.38\r\nhouse, House, 114.25, -1961.19, 21.33\r\nhouse, House, -1076.33, -1026.96, 4.54\r\nhouse, House, -1064.64, -1057.42, 6.41\r\nhouse, House, -1054.07, -1000.20, 6.41\r\nhouse, House, -985.89, -1121.74, 4.55\r\nhouse, House, -1024.42, -1140.00, 2.75\r\nhouse, House, -1074.13, -1152.73, 2.16\r\nhouse, House, -869.53, -1103.41, 6.45\r\nhouse, House, 1662.07, 4776.19, 42.07\r\nhouse, House, 1664.04, 4739.68, 42.01\r\nhouse, House, -360.24, 6260.61, 31.90\r\nhouse, House, -366.57, 6214.12, 31.84\r\nhouse, House, -447.87, 6260.25, 30.05\r\nhouse, House, -245.99, 6414.45, 31.46\r\nhouse, House, -9.59, 6654.23, 31.70\r\nhouse, House, 25.10, 6601.76, 32.47\r\nhouse, House, -159.84, 6432.65, 31.93\r\nhouse, House, -149.98, 6416.07, 31.92\r\napartment, South Rockford Drive, -667.02, -1105.24, 14.63\r\napartment, Morningwood Blvd, -1288.52, -430.51, 35.15\r\napartment, Integrity Way, 269.73, -640.75, 42.02\r\napartment, Tinsel Towers, -619.29, 37.69, 43.59\r\napartment, Fantastic Plaza, 291.52, -1078.67, 29.41\r\noffice, Office, -1006.99, -477.79, 49.02\r\noffice, Office, -1074.85, -250.40, 36.74\r\noffice, Office, -1908.89, -573.54, 18.10\r\napartment, Apartment building, -13.08, -593.62, 93.03\r\napartment, Apartment building, -925.55, -374.22, 102.23\r\napartment, Apartment building, -889.30, -451.78, 119.33\r\napartment, Apartment building, -791.29, 338.07, 200.41\r\napartment, Apartment building, -1468.02, -529.94, 62.35\r\napartment, Apartment building, -282.30, -954.78, 85.30\r\napartment, Apartment building, -475.05, -706.68, 46.20\r\noffice, Office, 108.25, -753.54, 44.75\r\nhospital, Pillbox Hill Medical Center, 311.25, -592.42, 42.33\r\noffice, Office, -139.54, -629.08, 167.82\r\noffice, Office, -73.80, -818.96, 242.39\r\noffice, Office, -1573.85, -571.03, 107.52\r\noffice, Office, -1384.56, -478.27, 71.04\r\napartment, Apartment building, 976.64, 70.29, 115.16\r\noffice, Office, 384.81, -60.73, 102.36\r\noffice, Office, -1003.91, -759.60, 60.89\r\noffice, Office, -589.48, -716.53, 112.01\r\nhospital, Paleto Bay Medical Center, -252.43, 6312.25, 32.34\r\nhotel, The Richman Hotel, -1330.91, 340.87, 64.08\r\nhotel, Diamond Casino & Resort, 925.33, 46.15, 80.91\r\n".Split('\n');
		}
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length == 0 || text[0] == ';')
			{
				continue;
			}
			string[] array2 = text.Split(',');
			if (array2.Length >= 5 && float.TryParse(array2[2].Trim(), NumberStyles.Float, invariantCulture, out var result) && float.TryParse(array2[3].Trim(), NumberStyles.Float, invariantCulture, out var result2) && float.TryParse(array2[4].Trim(), NumberStyles.Float, invariantCulture, out var result3))
			{
				Spot spot = new Spot();
				spot.Cat = array2[0].Trim().ToLowerInvariant();
				spot.Name = array2[1].Trim();
				spot.P = new Vector3(result, result2, result3);
				Spot spot2 = spot;
				if (spot2.Cat == "restaurant")
				{
					restaurants.Add(spot2);
				}
				else if (spot2.Cat == "house" || spot2.Cat == "apartment" || spot2.Cat == "office" || spot2.Cat == "hotel" || spot2.Cat == "hospital")
				{
					dropoffs.Add(spot2);
				}
			}
		}
		Log("locations: " + restaurants.Count + " restaurants, " + dropoffs.Count + " drop-offs");
	}

	private bool Prepare(Spot s)
	{
		s.DoorReady = false;
		if (!Util.RoadNear(s.P, (!(s.Cat == "house")) ? 0f : 3f, out var node, out var heading))
		{
			Log("skip " + s.Cat + " " + Util.Fmt(s.P) + ": no road found");
			return false;
		}
		float num = Util.Dist2(node, s.P);
		if (num > maxCurb)
		{
			Log("skip " + s.Cat + " " + Util.Fmt(s.P) + ": nearest road " + (int)num + " m away");
			return false;
		}
		s.Curb = node;
		s.CurbHeading = heading;
		return true;
	}

	private bool ResolveDoor(Spot s)
	{
		if (s.DoorReady)
		{
			return true;
		}
		Function.Call(Hash.REQUEST_COLLISION_AT_COORD, s.P.X, s.P.Y, s.Curb.Z);
		Vector3 vector = new Vector3(s.P.X - s.Curb.X, s.P.Y - s.Curb.Y, 0f);
		float num = vector.Length();
		Vector3 vector2;
		if (s.Cat == "house" || num < 3f)
		{
			vector2 = s.P;
		}
		else
		{
			vector.Normalize();
			vector2 = s.Curb + vector * Math.Max(3f, Math.Min(10f, num * 0.5f));
		}
		OutputArgument outputArgument = new OutputArgument();
		float num2 = ((!(s.Cat == "house")) ? (s.Curb.Z + 4f) : (s.P.Z + 3f));
		if (!Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, vector2.X, vector2.Y, num2, outputArgument, false, false))
		{
			return false;
		}
		vector2.Z = outputArgument.GetResult<float>();
		Vector3 door = vector2;
		OutputArgument outputArgument2 = new OutputArgument();
		if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, vector2.X, vector2.Y, vector2.Z, true, outputArgument2, 16))
		{
			Vector3 result = outputArgument2.GetResult<Vector3>();
			if (Util.Dist2(result, vector2) < 10f && Math.Abs(result.Z - vector2.Z) < 4f)
			{
				door = result;
			}
		}
		else
		{
			OutputArgument outputArgument3 = new OutputArgument();
			if (Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, vector2.X, vector2.Y, vector2.Z, true, outputArgument3, 0))
			{
				Vector3 result2 = outputArgument3.GetResult<Vector3>();
				if (Util.Dist2(result2, vector2) < 10f && Math.Abs(result2.Z - vector2.Z) < 4f)
				{
					door = result2;
				}
			}
		}
		s.Door = door;
		s.DoorReady = true;
		return true;
	}

	private static void Shuffle(List<Spot> list)
	{
		for (int num = list.Count - 1; num > 0; num--)
		{
			int index = Util.Rng.Next(num + 1);
			Spot value = list[num];
			list[num] = list[index];
			list[index] = value;
		}
	}

	private Spot Pick(List<Spot> from, Vector3 centre, float min, float max)
	{
		List<Spot> list = new List<Spot>();
		for (int i = 0; i < from.Count; i++)
		{
			float num = Util.Dist2(centre, from[i].P);
			if (num >= min && num <= max)
			{
				list.Add(from[i]);
			}
		}
		Shuffle(list);
		for (int j = 0; j < list.Count && j < 12; j++)
		{
			if (Prepare(list[j]))
			{
				return list[j];
			}
		}
		return null;
	}

	private static string Describe(Spot s)
	{
		return s.Cat switch
		{
			"house" => "a house", 
			"apartment" => (!s.Name.StartsWith("Apartment")) ? s.Name : "an apartment building", 
			"office" => "an office", 
			"hotel" => s.Name, 
			"hospital" => s.Name, 
			_ => s.Name, 
		};
	}

	public override string Request()
	{
		if (state != State.Idle)
		{
			Fail("Order cancelled.");
			return null;
		}
		if (Util.OnMission())
		{
			return "No orders during a mission.";
		}
		Player player = Game.Player;
		Ped character = player.Character;
		if (character == null || !character.Exists() || player.IsDead)
		{
			return "Unavailable.";
		}
		if (player.WantedLevel > 0)
		{
			return "We don't hand food to drivers the police are after.";
		}
		int num = Util.DrivenCar();
		if (num == 0)
		{
			return "Get behind the wheel of a car, then call again.";
		}
		Vector3 position = character.Position;
		Spot spot = Pick(restaurants, position, pickupMin, pickupMax);
		if (spot == null)
		{
			return "No orders near you right now. Try again somewhere else.";
		}
		Spot spot2 = Pick(dropoffs, spot.P, dropoffMin, dropoffMax);
		if (spot2 == null)
		{
			return "No orders near you right now. Try again somewhere else.";
		}
		if (!SpawnCustomer(spot2))
		{
			return "No orders near you right now. Try again in a bit.";
		}
		shop = spot;
		cust = spot2;
		orderTotal = 20 + Util.Rng.Next(71);
		jobVeh = num;
		awaySince = -1;
		blip = Util.SetBlip(blip, shop.Curb, "RydeMeat pickup", 5);
		Enter(State.ToRestaurant);
		string text = Util.StreetName(shop.Curb);
		Log("order: restaurant " + Util.Fmt(shop.P) + " " + text + " (" + (int)Util.Dist2(position, shop.P) + " m) -> " + cust.Cat + " " + Util.Fmt(cust.P));
		return "Order waiting at a restaurant" + ((text.Length <= 0) ? string.Empty : (" on " + text)) + ". Follow the GPS.";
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
			Fail(null);
			return;
		}
		if (Util.OnMission())
		{
			Fail("Order cancelled: you're busy.");
			return;
		}
		if (player.WantedLevel > 0)
		{
			Fail("Order cancelled. Police attention.");
			return;
		}
		if (!Util.Exists(customer) || Util.Dead(customer))
		{
			Fail("Your customer is gone. Order cancelled.");
			return;
		}
		int handle = character.Handle;
		Vector3 position = character.Position;
		int num = Util.DrivenCar();
		if (num != 0)
		{
			jobVeh = num;
		}
		bool flag = Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false);
		if (Util.Exists(bag) && Function.Call<bool>(Hash.IS_ENTITY_ATTACHED_TO_ENTITY, bag, handle))
		{
			bool flag2 = Function.Call<bool>(Hash.IS_ENTITY_VISIBLE, bag);
			if (flag == flag2)
			{
				Function.Call(Hash.SET_ENTITY_VISIBLE, bag, !flag, false);
			}
		}
		Spot spot = ((state != State.ToRestaurant) ? cust : shop);
		Vector3 b = ((!spot.DoorReady) ? spot.Curb : spot.Door);
		if (!flag)
		{
			float val = ((!Util.Exists(jobVeh) || Util.Dead(jobVeh)) ? float.MaxValue : Util.Dist2(position, Util.Pos(jobVeh)));
			float val2 = Util.Dist2(position, b);
			if (Math.Min(val, val2) > awayM)
			{
				if (awaySince < 0)
				{
					awaySince = now;
				}
				else if (now - awaySince > awayMs)
				{
					Fail("You wandered off. Order cancelled.");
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
		switch (state)
		{
		case State.ToRestaurant:
			if (!shop.DoorReady && Util.Dist2(position, shop.P) < 150f && ResolveDoor(shop))
			{
				if (blip != null)
				{
					blip.Position = shop.Door;
				}
				Log("restaurant door " + Util.Fmt(shop.Door));
			}
			KeepCustomerWaiting(position);
			if (shop.DoorReady && !flag && AtMarker(position, shop.Door))
			{
				GiveBag(handle);
				blip = Util.SetBlip(blip, cust.Curb, "RydeMeat drop-off", 5);
				Enter(State.Routing);
			}
			break;
		case State.Routing:
		{
			bool flag4 = Function.Call<bool>(Hash.GET_GPS_BLIP_ROUTE_FOUND);
			if (flag4 || now - stateSince > 3000)
			{
				int num2 = (flag4 ? Function.Call<int>(Hash.GET_GPS_BLIP_ROUTE_LENGTH) : 0);
				routeMeters = ((num2 <= 0) ? (Util.Dist2(position, cust.P) * 1.3f) : ((float)num2));
				pay = (int)Math.Round(baseFare + perKm * routeMeters / 1000f);
				estimateMs = (int)(routeMeters / 12f * 1000f);
				orderStart = -1;
				arriveAt = -1;
				collisions = 0;
				wasColliding = false;
				body.Reset();
				string text = Util.StreetName(cust.Curb);
				Msg("Order picked up", "Deliver to " + Describe(cust) + ((text.Length <= 0) ? string.Empty : (" on " + text)) + ". " + (routeMeters / 1000f).ToString("0.0") + " km, pay $" + pay + ".");
				Log("deliver: " + cust.Cat + " " + text + ", route " + (int)routeMeters + " m" + ((!flag4) ? " (estimated)" : string.Empty) + ", pay $" + pay);
				Enter(State.ToCustomer);
			}
			break;
		}
		case State.ToCustomer:
			if (orderStart >= 0 && arriveAt < 0 && Util.Exists(jobVeh))
			{
				body.Step(jobVeh);
			}
			if (flag && Util.Exists(jobVeh))
			{
				bool flag3 = Function.Call<bool>(Hash.HAS_ENTITY_COLLIDED_WITH_ANYTHING, jobVeh);
				if (flag3 && !wasColliding)
				{
					collisions++;
				}
				wasColliding = flag3;
			}
			if (orderStart < 0 && flag)
			{
				orderStart = now;
				tripFrom = position;
				if (Util.Exists(jobVeh))
				{
					body.Step(jobVeh);
				}
			}
			if (orderStart >= 0 && arriveAt < 0 && !flag && Math.Min(Util.Dist2(position, cust.Curb), Util.Dist2(position, cust.P)) < 60f)
			{
				arriveAt = now;
				Log("arrived after " + (now - orderStart) / 1000 + " s");
			}
			KeepCustomerWaiting(position);
			if (custPlaced && !flag)
			{
				Vector3 b2 = Util.Pos(customer);
				if (Util.Dist2(position, b2) < 2f && Math.Abs(position.Z - b2.Z) < 3f)
				{
					StartHandoff(handle);
				}
			}
			break;
		case State.Handoff:
			StepHandoff(now, handle);
			break;
		}
	}

	private static bool AtMarker(Vector3 me, Vector3 door)
	{
		return Util.Dist2(me, door) < 2f && Math.Abs(me.Z - door.Z) < 3f;
	}

	public override void Frame()
	{
		if (state != State.ToRestaurant && state != State.ToCustomer)
		{
			return;
		}
		Spot spot = ((state != State.ToRestaurant) ? cust : shop);
		if (spot != null && spot.DoorReady && state != State.ToCustomer)
		{
			Vector3 position = Game.Player.Character.Position;
			if (!(Util.Dist2(position, spot.Door) > 80f))
			{
				Function.Call(Hash.DRAW_MARKER, 1, spot.Door.X, spot.Door.Y, spot.Door.Z - 1f, 0f, 0f, 0f, 0f, 0f, 0f, 1.2f, 1.2f, 0.8f, 255, 200, 0, 120, false, false, 2, false, 0, 0, false);
			}
		}
	}

	private void Complete(int now)
	{
		int num = ((orderStart >= 0) ? (((arriveAt < 0) ? now : arriveAt) - orderStart) : 0);
		float num2 = Tips.RouteForTip(routeMeters, tripFrom, cust.Curb);
		float speed = Tips.Speed(num2, num);
		float care = Tips.Care(body.Lost);
		float num3 = Tips.Share(speed, care, 0.9f, TipBandScore, TipBandShare);
		int num4 = Tips.Amount(orderTotal, num3);
		Game.Player.Money += pay;
		tipPay.Schedule(num4, now);
		Msg("Order delivered", "Pay +$" + pay + ". Tip +$" + num4 + ". Thanks for delivering with " + ContactName + ".");
		Log("done: paid $" + pay + " + tip $" + num4 + " | time " + num / 1000 + " s vs estimate " + estimateMs / 1000 + " s, average " + ((num > 0) ? ((int)(num2 / ((float)num / 1000f) * 3.6f)) : 0) + " km/h over " + (int)num2 + " m | body damage " + (int)body.Lost + " | speed score " + speed.ToString("0.00") + ", care score " + care.ToString("0.00") + ", tip " + (int)(num3 * 100f) + "% | order $" + orderTotal + " | collisions " + collisions);
		Util.ReleasePed(customer, walkOff: true);
		if (Util.Exists(bag))
		{
			Entity entity = Entity.FromHandle(bag);
			if (entity != null)
			{
				entity.MarkAsNoLongerNeeded();
			}
		}
		bag = 0;
		customer = 0;
		Clear();
	}

	private void Fail(string message)
	{
		if (message != null)
		{
			Msg("Order cancelled", message);
		}
		Log("cancel: " + (message ?? "player dead"));
		Util.DeleteEntity(bag);
		bag = 0;
		Util.ReleasePed(customer, walkOff: true);
		customer = 0;
		Clear();
	}

	private void Clear()
	{
		Util.RemoveBlip(blip);
		blip = null;
		shop = (cust = null);
		jobVeh = 0;
		awaySince = -1;
		arriveAt = -1;
		state = State.Idle;
	}

	public override void Abort()
	{
		Util.RemoveBlip(blip);
		blip = null;
		Util.DeleteEntity(bag);
		Util.DeleteEntity(customer);
		bag = (customer = 0);
		state = State.Idle;
	}

	private void Enter(State s)
	{
		state = s;
		stateSince = Game.GameTime;
	}

	private bool SpawnCustomer(Spot c)
	{
		Vector3 vector = new Vector3(c.P.X - c.Curb.X, c.P.Y - c.Curb.Y, 0f);
		if (vector.Length() > 0.1f)
		{
			vector.Normalize();
		}
		Vector3 spot = c.Curb + vector * 4f;
		float heading = (float)(Math.Atan2(0f - vector.X, vector.Y) * 180.0 / Math.PI) + 180f;
		customer = Util.SpawnWaitingPed(spot, heading);
		custFrozen = customer != 0;
		custPlaced = false;
		return customer != 0;
	}

	private void KeepCustomerWaiting(Vector3 myPos)
	{
		if (customer == 0)
		{
			return;
		}
		float num = Util.Dist2(myPos, Util.Pos(customer));
		if (!custPlaced && num < 300f && (num > 150f || !Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, customer)) && ResolveDoor(cust))
		{
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, customer, cust.Door.X, cust.Door.Y, cust.Door.Z + 1f, false, false, false);
			float num2 = (float)(Math.Atan2(0f - (cust.Curb.X - cust.Door.X), cust.Curb.Y - cust.Door.Y) * 180.0 / Math.PI);
			Function.Call(Hash.SET_ENTITY_HEADING, customer, num2);
			Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, customer, "WORLD_HUMAN_STAND_MOBILE", 0, true);
			custPlaced = true;
			if (blip != null && state == State.ToCustomer)
			{
				blip.Position = cust.Door;
			}
			Log("customer placed at " + Util.Fmt(cust.Door));
		}
		if (custFrozen && custPlaced && num < 100f && Util.GroundAndRelease(customer))
		{
			custFrozen = false;
		}
		if (!custPlaced && num < 60f && Util.GroundAndRelease(customer))
		{
			custFrozen = false;
			custPlaced = true;
		}
	}

	private int MakeBag()
	{
		int num = Util.Joaat("prop_food_bag1");
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num))
		{
			return 0;
		}
		Function.Call(Hash.REQUEST_MODEL, num);
		int num2 = Game.GameTime + 2000;
		while (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, num))
		{
			if (Game.GameTime > num2)
			{
				return 0;
			}
			Script.Wait(0);
		}
		Vector3 position = Game.Player.Character.Position;
		int num3 = Function.Call<int>(Hash.CREATE_OBJECT, num, position.X, position.Y, position.Z + 0.5f, false, false, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num3 != 0)
		{
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num3, true, true);
		}
		return num3;
	}

	private static void AttachToHand(int obj, int ped)
	{
		int num = Function.Call<int>(Hash.GET_PED_BONE_INDEX, ped, 57005);
		Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, obj, ped, num, 0.3f, 0f, -0.05f, 0f, 270f, 60f, true, true, false, true, 1, true, false);
	}

	private void GiveBag(int player)
	{
		bag = MakeBag();
		if (bag != 0)
		{
			AttachToHand(bag, player);
		}
		else
		{
			Log("food bag prop didn't load; continuing without it");
		}
	}

	private void StartHandoff(int player)
	{
		Function.Call(Hash.CLEAR_PED_TASKS, customer);
		Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, customer, player, 1000);
		Function.Call(Hash.REQUEST_ANIM_DICT, "mp_common");
		animRequested = true;
		Util.RemoveBlip(blip);
		blip = null;
		Enter(State.Handoff);
	}

	private void StepHandoff(int now, int player)
	{
		int num = now - stateSince;
		if (animRequested && num >= 600 && Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, "mp_common"))
		{
			Function.Call(Hash.TASK_PLAY_ANIM, customer, "mp_common", "givetake1_b", 8f, -8f, 2000, 48, 0f, false, false, false);
			animRequested = false;
		}
		if (num >= 1400 && Util.Exists(bag) && Function.Call<bool>(Hash.IS_ENTITY_ATTACHED_TO_ENTITY, bag, player))
		{
			Function.Call(Hash.DETACH_ENTITY, bag, true, true);
			Function.Call(Hash.SET_ENTITY_VISIBLE, bag, true, false);
			AttachToHand(bag, customer);
		}
		if (num >= 2600)
		{
			Function.Call(Hash.REMOVE_ANIM_DICT, "mp_common");
			Complete(now);
		}
	}
}
