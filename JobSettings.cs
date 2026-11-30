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

	private const string RideDefaults = "[Settings]\r\n; ----- RydeMe (rideshare) -----\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff)\r\nBaseFare=15\r\nPerKm=10\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n";

	private const string FoodDefaults = "\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer)\r\nBaseFare=10\r\nPerKm=8\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n";

	private const string TowDefaults = "\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n";

	private const string TowPuzzles = "; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n";

	private const string HuntDefaults = "\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=30\r\nUnawareMetres=5\r\n; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n";

	private const string HuntAwareness = "; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=30\r\nUnawareMetres=5\r\n; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n";

	private const string HuntBackup = "; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n";

	public static bool LogOn
	{
		get
		{
			string text = Str("settings", "Log", "true").ToLowerInvariant();
			if (text != "false")
			{
				return text != "0";
			}
			return false;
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
				File.WriteAllText(text, "; RydeMe settings. Edit and restart the game to apply.\r\n[Settings]\r\n; ----- RydeMe (rideshare) -----\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff)\r\nBaseFare=15\r\nPerKm=10\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer)\r\nBaseFare=10\r\nPerKm=8\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=30\r\nUnawareMetres=5\r\n; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n");
			}
			Upgrade(text);
			string text2 = "settings";
			bool flag = false;
			bool flag2 = false;
			bool flag3 = false;
			string[] array = File.ReadAllLines(text);
			for (int i = 0; i < array.Length; i++)
			{
				string text3 = array[i].Trim();
				if (text3.Length == 0 || text3[0] == ';')
				{
					continue;
				}
				if (text3[0] == '[')
				{
					text2 = text3.Trim('[', ']').Trim().ToLowerInvariant();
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
				}
				else
				{
					int num = text3.IndexOf('=');
					if (num > 0)
					{
						values[text2 + "." + text3.Substring(0, num).Trim().ToLowerInvariant()] = text3.Substring(num + 1).Trim();
					}
				}
			}
			if (!flag)
			{
				File.AppendAllText(text, "\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer)\r\nBaseFare=10\r\nPerKm=8\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n");
			}
			if (!flag2)
			{
				File.AppendAllText(text, "\r\n[RydeMeTow]\r\n; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----\r\nContactName=TowRyde Co.\r\nContactIndex=42\r\nRequestKey=None\r\n; odds of each job type (relative weights)\r\nWeightTow=1\r\nWeightRepair=1\r\n; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed\r\nTowBase=25\r\nTowPerKm=12\r\nRepairPayMin=150\r\nRepairPayMax=250\r\n; how far away calls come from (metres, straight line)\r\nCallMin=200\r\nCallMax=1500\r\n; Button = press the context button at each marker; Stand = just stand there\r\nRepairMode=Button\r\n; game control id for the button (51 = INPUT_CONTEXT, the usual 'E' action)\r\nRepairControl=51\r\n; seconds of work at each marker\r\nRepairSeconds=3\r\nAwayMetres=60\r\nAwaySeconds=20\r\n");
			}
			if (!flag3)
			{
				File.AppendAllText(text, "\r\n[Headhunter]\r\n; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----\r\nContactName=Madrazo Cleanup Service\r\nContactIndex=43\r\nRequestKey=None\r\n; paid when the target dies\r\nPay=1000\r\nTimeLimitSeconds=360\r\n; how far away the target is (metres, straight line)\r\nTargetMin=400\r\nTargetMax=1200\r\n; percent of targets that fight (the rest flee)\r\nFightChance=50\r\n; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=30\r\nUnawareMetres=5\r\n; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n");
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
		bool flag2 = false;
		foreach (string item in list)
		{
			if (item.Trim().StartsWith("BackupBonus="))
			{
				flag2 = true;
			}
		}
		foreach (string item2 in list)
		{
			string text2 = item2.Trim();
			if (text2.StartsWith("["))
			{
				if (text == "headhunter" && !flag2)
				{
					AddBlock(list2, "; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n");
					flag2 = true;
					flag = true;
				}
				text = text2.Trim('[', ']').Trim().ToLowerInvariant();
			}
			if (text == "rydemetow")
			{
				if (text2 == "ContactName=RydeMeTow")
				{
					list2.Add("ContactName=TowRyde Co.");
					flag = true;
					continue;
				}
				if (text2.StartsWith("; ----- RydeMeTow "))
				{
					list2.Add("; ----- TowRyde Co. (tow truck: tow, repair, or repair that ends in a tow) -----");
					flag = true;
					continue;
				}
				if (text2.StartsWith("; tow pay = TowBase"))
				{
					list2.Add("; tow-only jobs pay TowBase + TowPerKm x route km; repair jobs pay RepairPayMin to RepairPayMax, fixed or towed");
					flag = true;
					continue;
				}
				if (text2.StartsWith("RepairPay="))
				{
					list2.Add("RepairPayMin=150");
					list2.Add("RepairPayMax=250");
					flag = true;
					continue;
				}
				if (text2.StartsWith("InspectFee=") || text2.StartsWith("GaugeSolvable=") || text2.StartsWith("; percent of gauge puzzles that have an answer"))
				{
					flag = true;
					continue;
				}
				if (text2.StartsWith("; failing a puzzle turns the job into a tow (tow pay plus InspectFee)"))
				{
					list2.Add("; failing a puzzle turns the job into a tow (still paid as a repair job)");
					flag = true;
					continue;
				}
				if (text2.StartsWith("WeightRepairThenTow="))
				{
					list2.AddRange("; repair jobs: the front and the back each get one of these (relative weights); never both all clear.\r\n; failing a puzzle turns the job into a tow (still paid as a repair job)\r\nWeightGauges=1\r\nWeightTuning=1\r\nWeightDiagnosis=1\r\nWeightAllClear=1\r\n; tuning tries (3 slots, 4 settings; perfect play never needs more than 4)\r\nTuningTries=5\r\n; cost of running diagnostics in a diagnosis puzzle\r\nDiagnosticsFee=15\r\n".Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
					flag = true;
					continue;
				}
			}
			if (text == "headhunter")
			{
				if (text2 == "ContactName=Headhunter")
				{
					list2.Add("ContactName=Madrazo Cleanup Service");
					flag = true;
					continue;
				}
				if (text2.StartsWith("; ----- Headhunter "))
				{
					list2.Add("; ----- Madrazo Cleanup Service (a contract on one target who fights or flees) -----");
					flag = true;
					continue;
				}
				if (text2.StartsWith("; percent of targets already alerted") || text2.StartsWith("; unaware targets also react") || text2.StartsWith("NoticeMetres="))
				{
					flag = true;
					continue;
				}
				if (text2.StartsWith("AlertedChance="))
				{
					list2.AddRange("; odds of each awareness type (relative weights)\r\n;   alerted: reacts as soon as they load in near you\r\n;   ready:   reacts when you come within ReadyMetres (or hurt them)\r\n;   unaware: reacts only when you come within UnawareMetres (or hurt them)\r\nWeightAlerted=2\r\nWeightReady=1\r\nWeightUnaware=1\r\nReadyMetres=30\r\nUnawareMetres=5\r\n; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n".Split(new string[1] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries));
					flag = true;
					continue;
				}
			}
			list2.Add(item2);
		}
		if (text == "headhunter" && !flag2)
		{
			AddBlock(list2, "; calling the temporary \"Target\" contact during a contract (once) tips the target off and brings in\r\n; BackupMin to BackupMax armed crew on foot (8 at most); finishing the contract then pays BackupBonus extra\r\nBackupMin=1\r\nBackupMax=5\r\nBackupBonus=500\r\n");
			flag = true;
		}
		if (flag)
		{
			File.WriteAllLines(ini, list2.ToArray());
		}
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
		if (!values.TryGetValue(section + "." + key.ToLowerInvariant(), out var value) || value.Length <= 0)
		{
			return d;
		}
		return value;
	}

	public static float Num(string section, string key, float d)
	{
		if (!float.TryParse(Str(section, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return d;
		}
		return result;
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
