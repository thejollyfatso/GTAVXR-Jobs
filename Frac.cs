using System;

public struct Frac
{
	public readonly long N;

	public readonly long D;

	public Frac(long n, long d)
	{
		if (d < 0)
		{
			n = -n;
			d = -d;
		}
		long num = Gcd(Math.Abs(n), d);
		if (num == 0L)
		{
			num = 1L;
		}
		N = n / num;
		D = d / num;
	}

	private static long Gcd(long a, long b)
	{
		while (b != 0L)
		{
			long num = a % b;
			a = b;
			b = num;
		}
		return a;
	}

	public static Frac Of(long n)
	{
		return new Frac(n, 1L);
	}

	public bool Is(long n)
	{
		if (D == 1)
		{
			return N == n;
		}
		return false;
	}

	public override string ToString()
	{
		if (D != 1)
		{
			return N + "/" + D;
		}
		return N.ToString();
	}

	public static Frac Apply(Frac a, int op, Frac b)
	{
		return op switch
		{
			0 => new Frac(a.N * b.D + b.N * a.D, a.D * b.D), 
			1 => new Frac(a.N * b.D - b.N * a.D, a.D * b.D), 
			2 => new Frac(a.N * b.N, a.D * b.D), 
			_ => new Frac(a.N * b.D, a.D * b.N), 
		};
	}
}
