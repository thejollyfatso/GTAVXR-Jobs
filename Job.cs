using System.Collections.Generic;
using System.Windows.Forms;

public abstract class Job
{
	public string ContactName;

	public int ContactIndex;

	public Keys RequestKey;

	public abstract bool Active { get; }

	public abstract string Request();

	public abstract void Update(int now);

	public virtual void Frame()
	{
	}

	public virtual void Background()
	{
	}

	public abstract void Abort();

	public virtual void Extras(List<PuzzleContact> list)
	{
	}

	public virtual void CallExtra(int id)
	{
	}
}
