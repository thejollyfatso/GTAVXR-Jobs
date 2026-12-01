using System;
using System.Collections.Generic;

public class GaugePuzzle : RepairPuzzle
{
	public static readonly string[] OpNames = new string[4] { "Boost (+)", "Bleed (-)", "Gear up (x)", "Gear down (/)" };

	private static readonly string[] OpVerbs = new string[4] { "boosted by", "bled by", "geared up by", "geared down by" };

	public readonly int[] G = new int[3];

	public static readonly int[] Targets = new int[2] { 12, 24 };

	private readonly bool[] used = new bool[3];

	private int phase;

	private int op1;

	private int first;

	private int second;

	private Frac value;

	public override string Kind => "Gauges";

	public GaugePuzzle(string side, Random rng)
		: base(side, rng)
	{
		for (int i = 0; i < 3; i++)
		{
			G[i] = 1 + rng.Next(6);
		}
		Answer = SolveText(G) ?? "no answer";
	}

	private static bool Clears(Frac v)
	{
		int[] targets = Targets;
		foreach (int num in targets)
		{
			if (v.Is(num))
			{
				return true;
			}
		}
		return false;
	}

	public static string SolveText(int[] g)
	{
		int[][] array = new int[6][]
		{
			new int[3] { 0, 1, 2 },
			new int[3] { 0, 2, 1 },
			new int[3] { 1, 0, 2 },
			new int[3] { 1, 2, 0 },
			new int[3] { 2, 0, 1 },
			new int[3] { 2, 1, 0 }
		};
		string[] array2 = new string[4] { "+", "-", "x", "/" };
		int[][] array3 = array;
		foreach (int[] array4 in array3)
		{
			for (int j = 0; j < 4; j++)
			{
				for (int k = 0; k < 4; k++)
				{
					Frac frac = Frac.Apply(Frac.Apply(Frac.Of(g[array4[0]]), j, Frac.Of(g[array4[1]])), k, Frac.Of(g[array4[2]]));
					if (Clears(frac))
					{
						return "(" + g[array4[0]] + array2[j] + g[array4[1]] + ")" + array2[k] + g[array4[2]] + "=" + frac;
					}
				}
			}
		}
		return null;
	}

	public override void Begin()
	{
		Msg("busted gauges", "Gauges read " + G[0] + ", " + G[1] + " and " + G[2] + ". System clears at 12 or 24. Call a gauge to start.");
	}

	public override void Contacts(List<PuzzleContact> list)
	{
		if (Over)
		{
			return;
		}
		if (phase == 0 || phase == 2)
		{
			for (int i = 0; i < 3; i++)
			{
				if (!used[i])
				{
					list.Add(new PuzzleContact(i, "Gauge " + G[i]));
				}
			}
		}
		else
		{
			for (int j = 0; j < 4; j++)
			{
				list.Add(new PuzzleContact(10 + j, OpNames[j]));
			}
		}
	}

	public override void Call(int id)
	{
		if (Over)
		{
			return;
		}
		if (phase == 0 && id >= 0 && id < 3 && !used[id])
		{
			used[id] = true;
			first = id;
			value = Frac.Of(G[id]);
			phase = 1;
			Msg("gauges", string.Concat("Reading ", value, ". Now an adjustment."));
		}
		else if (phase == 1 && id >= 10 && id < 14)
		{
			op1 = id - 10;
			phase = 2;
			Msg("gauges", string.Concat("Reading ", value, ", ", OpVerbs[op1], "... which gauge?"));
		}
		else if (phase == 2 && id >= 0 && id < 3 && !used[id])
		{
			used[id] = true;
			second = id;
			value = Frac.Apply(value, op1, Frac.Of(G[id]));
			phase = 3;
			int num = 3 - first - second;
			Msg("gauges", string.Concat("Reading ", value, ". Last adjustment, by gauge ", G[num], "."));
		}
		else if (phase == 3 && id >= 10 && id < 14)
		{
			int num2 = 3 - first - second;
			used[num2] = true;
			value = Frac.Apply(value, id - 10, Frac.Of(G[num2]));
			if (Clears(value))
			{
				Win(string.Concat("Reading ", value, ". System clear."));
			}
			else
			{
				Lose(string.Concat("Reading ", value, ", needed 12 or 24. It needs a shop."));
			}
		}
	}
}
