using System;

public static class Tips
{
	public const int Max = 50;

	public const int DelayMs = 3000;

	public static float Speed(int tookMs, int estimateMs)
	{
		if (estimateMs <= 0 || tookMs <= 0)
		{
			return 0f;
		}
		float num = (float)tookMs / (float)estimateMs;
		return Clamp01((1.5f - num) / 1.15f);
	}

	public static float Care(float bodyLost)
	{
		return Clamp01(1f - bodyLost / 300f);
	}

	public static int Amount(float speed, float care, float speedWeight)
	{
		float num = Clamp01(speedWeight * speed + (1f - speedWeight) * care);
		return Math.Max(0, Math.Min(50, (int)Math.Floor(50f * num * num * num)));
	}

	private static float Clamp01(float v)
	{
		return (v < 0f) ? 0f : ((!(v > 1f)) ? v : 1f);
	}
}
