using System;
using System.Collections.Generic;

public class TuningPuzzle : RepairPuzzle
{
	public static readonly string[] Settings = new string[4] { "Idle", "Timing", "Fuel mix", "Choke" };

	public const int Slots = 3;

	public readonly int[] Code = new int[3];

	private readonly List<int> guess = new List<int>();

	public int TriesLeft;

	public override string Kind => "Tuning";

	public TuningPuzzle(string side, Random rng, int tries)
		: base(side, rng)
	{
		for (int i = 0; i < 3; i++)
		{
			Code[i] = rng.Next(Settings.Length);
		}
		TriesLeft = Math.Max(1, tries);
		Answer = Settings[Code[0]] + ", " + Settings[Code[1]] + ", " + Settings[Code[2]];
	}

	public override void Begin()
	{
		Msg("running rough", "Set 3 adjustments in the right order. Settings: Idle, Timing, Fuel mix, Choke (repeats allowed). " + TriesLeft + " tries.");
	}

	public override void Contacts(List<PuzzleContact> list)
	{
		if (!Over)
		{
			for (int i = 0; i < Settings.Length; i++)
			{
				list.Add(new PuzzleContact(i, "Tune: " + Settings[i]));
			}
		}
	}

	public static void Score(int[] code, IList<int> g, out int exact, out int misplaced)
	{
		exact = 0;
		int[] array = new int[Settings.Length];
		int[] array2 = new int[Settings.Length];
		for (int i = 0; i < code.Length; i++)
		{
			if (code[i] == g[i])
			{
				exact++;
			}
			array[code[i]]++;
			array2[g[i]]++;
		}
		int num = 0;
		for (int j = 0; j < array.Length; j++)
		{
			num += Math.Min(array[j], array2[j]);
		}
		misplaced = num - exact;
	}

	public override void Call(int id)
	{
		if (Over || id < 0 || id >= Settings.Length)
		{
			return;
		}
		guess.Add(id);
		if (guess.Count < 3)
		{
			Msg("tuning", "Slot " + guess.Count + ": " + Settings[id] + ".");
			return;
		}
		Score(Code, guess, out var exact, out var misplaced);
		string text = Settings[guess[0]] + ", " + Settings[guess[1]] + ", " + Settings[guess[2]];
		guess.Clear();
		if (exact == 3)
		{
			Win(text + ". Purring now.");
			return;
		}
		TriesLeft--;
		string text2 = text + ": " + exact + " spot on, " + misplaced + " right but in the wrong slot.";
		if (TriesLeft <= 0)
		{
			Lose(text2 + " Out of tries.");
			return;
		}
		Msg("tuning", text2 + " " + TriesLeft + ((TriesLeft != 1) ? " tries" : " try") + " left.");
	}
}
