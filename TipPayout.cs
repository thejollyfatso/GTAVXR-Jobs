using GTA;

public class TipPayout
{
	private int due;

	private int at = -1;

	private readonly string tag;

	public TipPayout(string tag)
	{
		this.tag = tag;
	}

	public void Schedule(int amount, int now)
	{
		if (amount > 0)
		{
			due += amount;
			at = now + 3000;
		}
	}

	public void Step(int now)
	{
		if (at >= 0 && now >= at)
		{
			at = -1;
			if (due > 0)
			{
				Game.Player.Money += due;
				Util.Log(tag + " tip paid: $" + due);
				due = 0;
			}
		}
	}
}
