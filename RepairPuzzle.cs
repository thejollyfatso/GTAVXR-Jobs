using System;
using System.Collections.Generic;

public abstract class RepairPuzzle
{
	public string Side;

	public bool Over;

	public bool Solved;

	public Action<string, string> Send;

	public Func<int, bool> TryPay;

	protected Random Rng;

	public string Answer = string.Empty;

	public abstract string Kind { get; }

	protected RepairPuzzle(string side, Random rng)
	{
		Side = side;
		Rng = rng;
	}

	public abstract void Begin();

	public abstract void Contacts(List<PuzzleContact> list);

	public abstract void Call(int id);

	protected void Msg(string subject, string text)
	{
		if (Send != null)
		{
			Send(Side + ": " + subject, text);
		}
	}

	protected void Win(string text)
	{
		Over = true;
		Solved = true;
		Msg("fixed", text);
	}

	protected void Lose(string text)
	{
		Over = true;
		Solved = false;
		Msg("can't fix it here", text);
	}
}
