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
			string path = Path.Combine(Dir, "RydeMe.ini");
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "; RydeMe settings. Edit and restart the game to apply.\r\n[Settings]\r\n; ----- RydeMe (rideshare) -----\r\n; name shown in the phone's contacts\r\nContactName=RydeMe\r\n; contact slot; change only if another phone mod uses the same slot\r\nContactIndex=40\r\n; optional key that does the same as calling the contact (None = off).\r\n; Any key name from System.Windows.Forms.Keys: F10, NumPad7, Insert, ...\r\nRequestKey=None\r\n; fare = BaseFare + PerKm x route km (pickup to dropoff)\r\nBaseFare=15\r\nPerKm=10\r\n; how far away riders wait, and how far they want to go (metres, straight line)\r\nPickupMin=150\r\nPickupMax=800\r\nDropoffMin=600\r\nDropoffMax=3000\r\n; job fails after this long out of the car\r\nOutOfCarSeconds=20\r\n; write job events to RydeMe.log in this folder\r\nLog=true\r\n\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer)\r\nBaseFare=10\r\nPerKm=8\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n");
			}
			string text = "settings";
			bool flag = false;
			string[] array = File.ReadAllLines(path);
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i].Trim();
				if (text2.Length == 0 || text2[0] == ';')
				{
					continue;
				}
				if (text2[0] == '[')
				{
					text = text2.Trim('[', ']').Trim().ToLowerInvariant();
					if (text == "rydemeat")
					{
						flag = true;
					}
				}
				else
				{
					int num = text2.IndexOf('=');
					if (num > 0)
					{
						values[text + "." + text2.Substring(0, num).Trim().ToLowerInvariant()] = text2.Substring(num + 1).Trim();
					}
				}
			}
			if (!flag)
			{
				File.AppendAllText(path, "\r\n[RydeMeat]\r\n; ----- RydeMeat (food delivery) -----\r\nContactName=RydeMeat\r\nContactIndex=41\r\nRequestKey=None\r\n; pay = BaseFare + PerKm x route km (restaurant to customer)\r\nBaseFare=10\r\nPerKm=8\r\n; how far away the restaurant is, and how far the customer is from it (metres, straight line)\r\nPickupMin=100\r\nPickupMax=2500\r\nDropoffMin=500\r\nDropoffMax=3500\r\n; job fails if you're this far from both your car and the current marker...\r\nAwayMetres=60\r\n; ...for this long\r\nAwaySeconds=20\r\n; a spot is skipped if no road is this close to it\r\nMaxCurbMetres=60\r\n");
			}
		}
		catch (Exception)
		{
		}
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
