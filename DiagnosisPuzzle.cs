using System;
using System.Collections.Generic;

public class DiagnosisPuzzle : RepairPuzzle
{
	public class Fault
	{
		public string Part;

		public string[] Symptoms;

		public Fault(string part, params string[] symptoms)
		{
			Part = part;
			Symptoms = symptoms;
		}
	}

	public static readonly Fault[] Front = new Fault[6]
	{
		new Fault("Battery", "Dash lights are dim", "Clicks but won't crank", "Corroded battery terminals"),
		new Fault("Starter", "One loud click, no crank", "Dash lights are bright", "Grinding when you turn the key"),
		new Fault("Alternator", "Battery warning light on", "Headlights flicker", "Died while driving"),
		new Fault("Spark plugs", "Cranks but won't start", "Rough, shaky idle", "Popping misfires"),
		new Fault("Radiator", "Steam from under the hood", "Sweet smell", "Temperature gauge in the red"),
		new Fault("Serpentine belt", "Loud squeal, then silence", "Battery warning light on", "Temperature gauge in the red")
	};

	public static readonly Fault[] Back = new Fault[6]
	{
		new Fault("Fuel pump", "Cranks but won't start", "No hum from the fuel tank", "Died while driving"),
		new Fault("Fuel filter", "Sputters when accelerating", "Died while driving", "Weak power uphill"),
		new Fault("Exhaust pipe", "Loud rumble from underneath", "Exhaust smell inside", "Rattle under the car"),
		new Fault("Catalytic converter", "Rotten egg smell", "Weak power uphill", "Glowing red underneath"),
		new Fault("Rear tire", "Pulls to one side", "Thumping at speed", "Bulge in the sidewall"),
		new Fault("Brake caliper", "Pulls to one side", "Burning smell at a wheel", "Wheel too hot to touch")
	};

	public readonly Fault Real;

	public readonly string[] Shown = new string[2];

	public readonly string Hidden;

	public readonly List<string> Parts = new List<string>();

	private readonly int fee;

	private bool diagnosed;

	public override string Kind => "Diagnosis";

	public DiagnosisPuzzle(string side, Random rng, int diagnosticsFee)
		: base(side, rng)
	{
		Fault[] array = ((!(side == "Front")) ? Back : Front);
		fee = Math.Max(0, diagnosticsFee);
		Real = array[rng.Next(array.Length)];
		int num = rng.Next(3);
		int num2 = 0;
		for (int i = 0; i < 3; i++)
		{
			if (i != num)
			{
				Shown[num2++] = Real.Symptoms[i];
			}
		}
		Hidden = Real.Symptoms[num];
		List<Fault> list = new List<Fault>();
		List<Fault> list2 = new List<Fault>();
		Fault[] array2 = array;
		foreach (Fault fault in array2)
		{
			if (fault == Real)
			{
				continue;
			}
			bool flag = false;
			string[] symptoms = fault.Symptoms;
			foreach (string text in symptoms)
			{
				string[] symptoms2 = Real.Symptoms;
				foreach (string text2 in symptoms2)
				{
					if (text == text2)
					{
						flag = true;
					}
				}
			}
			((!flag) ? list2 : list).Add(fault);
		}
		ShuffleFaults(list);
		ShuffleFaults(list2);
		list.AddRange(list2);
		Parts.Add(Real.Part);
		for (int m = 0; m < 3 && m < list.Count; m++)
		{
			Parts.Add(list[m].Part);
		}
		ShuffleParts(Parts);
		Answer = Real.Part;
	}

	private void ShuffleFaults(List<Fault> list)
	{
		for (int num = list.Count - 1; num > 0; num--)
		{
			int index = Rng.Next(num + 1);
			Fault value = list[num];
			list[num] = list[index];
			list[index] = value;
		}
	}

	private void ShuffleParts(List<string> list)
	{
		for (int num = list.Count - 1; num > 0; num--)
		{
			int index = Rng.Next(num + 1);
			string value = list[num];
			list[num] = list[index];
			list[index] = value;
		}
	}

	public override void Begin()
	{
		Msg("won't run", Shown[0] + ". " + Shown[1] + ". Call the part to replace.");
	}

	public override void Contacts(List<PuzzleContact> list)
	{
		if (!Over)
		{
			for (int i = 0; i < Parts.Count; i++)
			{
				list.Add(new PuzzleContact(i, "Part: " + Parts[i]));
			}
			if (!diagnosed)
			{
				list.Add(new PuzzleContact(9, "Run diagnostics ($" + fee + ")"));
			}
		}
	}

	public override void Call(int id)
	{
		if (Over)
		{
			return;
		}
		if (id == 9 && !diagnosed)
		{
			if (TryPay != null && !TryPay(fee))
			{
				Msg("diagnostics", "You can't cover the $" + fee + " for diagnostics.");
				return;
			}
			diagnosed = true;
			Msg("diagnostics", "Also: " + Hidden + ".");
		}
		else if (id >= 0 && id < Parts.Count)
		{
			string text = Parts[id];
			if (text == Real.Part)
			{
				Win("Replaced the " + text.ToLowerInvariant() + ". It runs.");
			}
			else
			{
				Lose("Replaced the " + text.ToLowerInvariant() + ". No change. It needs a shop.");
			}
		}
	}
}
