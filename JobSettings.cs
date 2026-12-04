using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

public static class JobSettings
{
	public static string Dir;

	public static string LogPath;

	private static readonly Dictionary<string, string> values = new Dictionary<string, string>();

	private const string RideDefaults = "[Settings]\r\n; ----- RydeMe (rideshare) -----\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff); the tip comes on top\r\nBaseFare=8\r\nPerKm=2\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n";

	private const string FoodDefaults = "\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer); the tip comes on top\r\nBaseFare=5\r\nPerKm=1.5\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n";

	private const string TowDefaults = "\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n";

	private const string TowPuzzles = "; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n";

	private const string TacDefaults = "\r\n[Tactical]\r\n; ----- Madrazo Special Delivery (Madrazo's driver takes you to a building full of armed guards; clear it) -----\r\nContactName=Madrazo Special Delivery\r\nContactIndex=44\r\nRequestKey=None\r\n; paid when the last guard is down\r\nPay=1500\r\n; how far away Madrazo's driver waits (metres, straight line)\r\nVanMin=400\r\nVanMax=1500\r\n; guards that stand their ground, and guards that walk around, in each building\r\nGuards=6\r\nPatrollers=2\r\n; game control id for the button at the vehicle and at the exit (51 = INPUT_CONTEXT, the usual 'E' action)\r\nControl=51\r\n";

	private const string HuntDefaults = "\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n";

	private const string HuntAwareness = "; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n";

	private const string HuntBackupComment = "; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\n";

	private const string HuntBackup = "; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n";

	private const string HuntWarn = "; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n";

	private const string HuntV5 = "; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n";

	private static bool hasWarn;

	public static bool LogOn
	{
		get
		{
			string text = Str("settings", "Log", "true").ToLowerInvariant();
			return text != "false" && text != "0";
		}
	}

	public static void Load()
	{
		try
		{
			Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTAVXR Mods");
			Directory.CreateDirectory(Dir);
			LogPath = Path.Combine(Dir, "RydeMe.log");
			string text = Path.Combine(Dir, "RydeMe.ini");
			if (!File.Exists(text))
			{
				File.WriteAllText(text, "; RydeMe settings. Edit and restart the game to apply.\r\n[Settings]\r\n; ----- RydeMe (rideshare) -----\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff); the tip comes on top\r\nBaseFare=8\r\nPerKm=2\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer); the tip comes on top\r\nBaseFare=5\r\nPerKm=1.5\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n\r\n[Tactical]\r\n; ----- Madrazo Special Delivery (Madrazo's driver takes you to a building full of armed guards; clear it) -----\r\nContactName=Madrazo Special Delivery\r\nContactIndex=44\r\nRequestKey=None\r\n; paid when the last guard is down\r\nPay=1500\r\n; how far away Madrazo's driver waits (metres, straight line)\r\nVanMin=400\r\nVanMax=1500\r\n; guards that stand their ground, and guards that walk around, in each building\r\nGuards=6\r\nPatrollers=2\r\n; game control id for the button at the vehicle and at the exit (51 = INPUT_CONTEXT, the usual 'E' action)\r\nControl=51\r\n");
			}
			Upgrade(text);
			string text2 = "settings";
			bool flag = false;
			bool flag2 = false;
			bool flag3 = false;
			bool flag4 = false;
			string[] array = File.ReadAllLines(text);
			foreach (string text3 in array)
			{
				string text4 = text3.Trim();
				if (text4.Length == 0 || text4[0] == ';')
				{
					continue;
				}
				if (text4[0] == '[')
				{
					text2 = text4.Trim('[', ']').Trim().ToLowerInvariant();
					if (text2 == "rydemeat")
					{
						flag = true;
					}
					if (text2 == "rydemetow")
					{
						flag2 = true;
					}
					if (text2 == "headhunter")
					{
						flag3 = true;
					}
					if (text2 == "tactical")
					{
						flag4 = true;
					}
				}
				else
				{
					int num = text4.IndexOf('=');
					if (num > 0)
					{
						values[text2 + "." + text4.Substring(0, num).Trim().ToLowerInvariant()] = text4.Substring(num + 1).Trim();
					}
				}
			}
			if (!flag)
			{
				File.AppendAllText(text, "\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer); the tip comes on top\r\nBaseFare=5\r\nPerKm=1.5\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n");
			}
			if (!flag2)
			{
				File.AppendAllText(text, "\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n");
			}
			if (!flag3)
			{
				File.AppendAllText(text, "\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n");
			}
			if (!flag4)
			{
				File.AppendAllText(text, "\r\n[Tactical]\r\n; ----- Madrazo Special Delivery (Madrazo's driver takes you to a building full of armed guards; clear it) -----\r\nContactName=Madrazo Special Delivery\r\nContactIndex=44\r\nRequestKey=None\r\n; paid when the last guard is down\r\nPay=1500\r\n; how far away Madrazo's driver waits (metres, straight line)\r\nVanMin=400\r\nVanMax=1500\r\n; guards that stand their ground, and guards that walk around, in each building\r\nGuards=6\r\nPatrollers=2\r\n; game control id for the button at the vehicle and at the exit (51 = INPUT_CONTEXT, the usual 'E' action)\r\nControl=51\r\n");
			}
		}
		catch (Exception)
		{
		}
	}

	private static void Upgrade(string ini)
	{
		List<string> list = new List<string>(File.ReadAllLines(ini));
		List<string> list2 = new List<string>();
		string text = "settings";
		bool flag = false;
		bool hasBackup = false;
		bool hasChance = false;
		bool hasV = false;
		hasWarn = false;
		foreach (string item in list)
		{
			string text2 = item.Trim();
			if (text2.StartsWith("BackupWarnChance="))
			{
				hasWarn = true;
			}
			if (text2.StartsWith("BackupBonus="))
			{
				hasBackup = true;
			}
			if (text2.StartsWith("BackupChance="))
			{
				hasChance = true;
			}
			if (text2.StartsWith("SearchRadius="))
			{
				hasV = true;
			}
		}
		foreach (string item2 in list)
		{
			string text3 = item2.Trim();
			if (text3.StartsWith("["))
			{
				if (text == "headhunter")
				{
					flag |= FinishHunt(list2, ref hasBackup, ref hasChance, ref hasV);
				}
				text = text3.Trim('[', ']').Trim().ToLowerInvariant();
			}
			if (text == "settings")
			{
				switch (text3)
				{
				case "BaseFare=15":
					list2.Add("BaseFare=8");
					flag = true;
					continue;
				case "PerKm=10":
					list2.Add("PerKm=2");
					flag = true;
					continue;
				case "; fare = BaseFare + PerKm x route km (pickup to dropoff)":
					list2.Add("; fare = BaseFare + PerKm x route km (pickup to dropoff); the tip comes on top");
					flag = true;
					continue;
				}
			}
			if (text == "rydemeat")
			{
				switch (text3)
				{
				case "BaseFare=10":
					list2.Add("BaseFare=5");
					flag = true;
					continue;
				case "PerKm=8":
					list2.Add("PerKm=1.5");
					flag = true;
					continue;
				case "; pay = BaseFare + PerKm x route km (restaurant to customer)":
					list2.Add("; pay = BaseFare + PerKm x route km (restaurant to customer); the tip comes on top");
					flag = true;
					continue;
				}
			}
			if (text == "rydemetow")
			{
				if (text3 == "ContactName=RydeMeTow")
				{
					list2.Add("ContactName=TowRyde Co.");
					flag = true;
					continue;
				}
				if (text3.StartsWith("; ----- RydeMeTow "))
				{
					list2.Add("; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----");
					flag = true;
					continue;
				}
				if (text3.StartsWith("; tow pay = TowBase"))
				{
					list2.Add("; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed");
					flag = true;
					continue;
				}
				if (text3.StartsWith("RepairPay="))
				{
					list2.Add("RepairPayMin=150");
					list2.Add("RepairPayMax=250");
					flag = true;
					continue;
				}
				if (text3.StartsWith("InspectFee=") || text3.StartsWith("GaugeSolvable=") || text3.StartsWith("; percent of gauge puzzles that have an answer"))
				{
					flag = true;
					continue;
				}
				if (text3.StartsWith("; failing a puzzle turns the job into a tow (tow pay plus InspectFee)"))
				{
					list2.Add("; failing a puzzle turns the job into a tow (still paid as a repair job)");
					flag = true;
					continue;
				}
				if (text3.StartsWith("WeightRepairThenTow="))
				{
					list2.AddRange("; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n".Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
					flag = true;
					continue;
				}
			}
			if (text == "headhunter")
			{
				if (text3 == "ContactName=Headhunter")
				{
					list2.Add("ContactName=Madrazo Cleanup Service");
					flag = true;
					continue;
				}
				if (text3.StartsWith("; ----- Headhunter "))
				{
					list2.Add("; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----");
					flag = true;
					continue;
				}
				if (text3.StartsWith("; percent of targets already alerted") || text3.StartsWith("; unaware targets also react") || text3.StartsWith("NoticeMetres="))
				{
					flag = true;
					continue;
				}
				if (text3.StartsWith("AlertedChance="))
				{
					string text4 = "; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n".Substring(0, "; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=15\r\nUnawareMetres=1\r\n; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n".IndexOf("; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\n", StringComparison.Ordinal));
					list2.AddRange(text4.Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
					flag = true;
					continue;
				}
				switch (text3)
				{
				case "ReadyMetres=30":
					list2.Add("ReadyMetres=15");
					flag = true;
					continue;
				case "UnawareMetres=5":
					list2.Add("UnawareMetres=1");
					flag = true;
					continue;
				case "BackupMin=1":
					list2.Add("BackupMin=2");
					flag = true;
					continue;
				}
				if (text3.StartsWith("; calling the temporary \"Target\" contact during a contract"))
				{
					list2.AddRange("; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\n".Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
					if (!hasChance)
					{
						list2.Add("BackupChance=35");
						hasChance = true;
					}
					flag = true;
					continue;
				}
				if (text3.StartsWith("; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract"))
				{
					flag = true;
					continue;
				}
			}
			list2.Add(item2);
		}
		if (text == "headhunter")
		{
			flag |= FinishHunt(list2, ref hasBackup, ref hasChance, ref hasV);
		}
		if (flag)
		{
			File.WriteAllLines(ini, list2.ToArray());
		}
	}

	private static bool FinishHunt(List<string> output, ref bool hasBackup, ref bool hasChance, ref bool hasV5)
	{
		bool result = false;
		if (!hasBackup)
		{
			AddBlock(output, "; percent of targets with a crew; it comes when the target is alerted: BackupMin to BackupMax armed\r\n; crew on foot (8 at most). A contract where the crew showed up pays BackupBonus extra\r\nBackupChance=35\r\nBackupMin=2\r\nBackupMax=5\r\nBackupBonus=500\r\n; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n");
			hasBackup = (hasChance = (hasWarn = true));
			result = true;
		}
		else if (!hasChance)
		{
			AddBlock(output, "BackupChance=35\r\n");
			hasChance = true;
			result = true;
		}
		if (!hasWarn)
		{
			AddBlock(output, "; percent of crews you're warned about (\"Expect company.\", \"Their crew is coming\"); the rest are a surprise\r\nBackupWarnChance=50\r\n");
			hasWarn = true;
			result = true;
		}
		if (!hasV5)
		{
			AddBlock(output, "; target type odds (relative weights): static idles in one spot, walker wanders the area, driver drives around\r\nWeightStatic=1\r\nWeightWalker=1\r\nWeightDriver=1\r\n; search circle radius in metres (the target is inside it, not at the centre)\r\nSearchRadius=50\r\n; walkers and drivers: the circle moves to where they are this often\r\nPingSeconds=40\r\n; calling the temporary \"Target\" contact rings their phone and they answer it.\r\n; Percent chance it spooks them (unaware -> ready, ready -> alerted), and the wait between calls\r\nRingSpookChance=30\r\nRingCooldownSeconds=60\r\n; killing anyone else inside the search area costs this, and sets the target off\r\nWrongKillPenalty=250\r\n; one bonus objective per contract (relative weights) and its pay:\r\n;   clean: they never react; accident: killed by a vehicle; quick: done in half the time\r\nWeightBonusClean=1\r\nWeightBonusAccident=1\r\nWeightBonusQuick=1\r\nBonusClean=300\r\nBonusAccident=500\r\nBonusQuick=250\r\n; after the kill you meet Madrazo's man for the pay, at the nearest spot in RydeMe_meetspots.txt\r\n; at least this far from the body (metres)\r\nMeetMin=500\r\n");
			hasV5 = true;
			result = true;
		}
		return result;
	}

	private static void AddBlock(List<string> output, string block)
	{
		int num = output.Count;
		while (num > 0 && output[num - 1].Trim().Length == 0)
		{
			num--;
		}
		output.InsertRange(num, block.Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
	}

	public static string Str(string section, string key, string d)
	{
		string value;
		return (!values.TryGetValue(section + "." + key.ToLowerInvariant(), out value) || value.Length <= 0) ? d : value;
	}

	public static float Num(string section, string key, float d)
	{
		float result;
		return (!float.TryParse(Str(section, key, string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? d : result;
	}

	public static Keys Key(string section, string key)
	{
		try
		{
			return (Keys)Enum.Parse(typeof(Keys), Str(section, key, "None"), ignoreCase: true);
		}
		catch (Exception)
		{
			return Keys.None;
		}
	}
}
