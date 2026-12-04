using System;
using GTA.Math;

public static class Tips
{
	public const int Max = 50;

	public const int DelayMs = 3000;

	public const float SlowMs = 14f;

	public const float FastMs = 45f;

	private static readonly float[] BandScore = new float[5] { 0.15f, 0.5f, 0.8f, 0.95f, 1f };

	private static readonly float[] BandShare = new float[5] { 0f, 0.1f, 0.2f, 0.3f, 1f };

	public static float Speed(float routeMeters, int tookMs)
	{
		if (routeMeters <= 0f || tookMs <= 0)
		{
			return 0f;
		}
		float num = routeMeters / ((float)tookMs / 1000f);
		return Clamp01((num - 14f) / 31f);
	}

	public static float Care(float bodyLost)
	{
		return Clamp01(1f - bodyLost / 300f);
	}

	public static float Share(float speed, float care, float speedWeight)
	{
		return Share(speed, care, speedWeight, BandScore, BandShare);
	}

	public static float Share(float speed, float care, float speedWeight, float[] bandScore, float[] bandShare)
	{
		float num = Clamp01(speedWeight * speed + (1f - speedWeight) * care);
		if (num <= bandScore[0])
		{
			return 0f;
		}
		for (int i = 1; i < bandScore.Length; i++)
		{
			if (num <= bandScore[i])
			{
				return bandShare[i - 1] + (bandShare[i] - bandShare[i - 1]) * (num - bandScore[i - 1]) / (bandScore[i] - bandScore[i - 1]);
			}
		}
		return bandShare[bandShare.Length - 1];
	}

	public static int Amount(int fare, float share)
	{
		return Math.Max(0, Math.Min(50, (int)Math.Floor((float)fare * share)));
	}

	public static float RouteForTip(float routeMeters, Vector3 from, Vector3 to)
	{
		float num = Util.Dist2(from, to) * 1.6f;
		return (!(num > 0f) || !(routeMeters > num)) ? routeMeters : num;
	}

	private static float Clamp01(float v)
	{
		return (v < 0f) ? 0f : ((!(v > 1f)) ? v : 1f);
	}
}
