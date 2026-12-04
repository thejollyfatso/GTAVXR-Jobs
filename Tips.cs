using System;
using GTA.Math;

public static class Tips
{
	public const int DelayMs = 3000;

	public const float SlowMs = 14f;

	public const float FastMs = 45f;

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

	public static float Score(float speed, float care, float speedWeight)
	{
		return Clamp01(speedWeight * speed + (1f - speedWeight) * care);
	}

	public static int Amount(float score, float[] scores, float[] dollars, int basePay, int cap)
	{
		float num = dollars[dollars.Length - 1];
		if (score <= scores[0])
		{
			num = dollars[0];
		}
		else
		{
			for (int i = 1; i < scores.Length; i++)
			{
				if (score <= scores[i])
				{
					num = dollars[i - 1] + (dollars[i] - dollars[i - 1]) * (score - scores[i - 1]) / (scores[i] - scores[i - 1]);
					break;
				}
			}
		}
		int val = (int)Math.Floor(num);
		return Math.Max(0, Math.Min(val, cap - basePay));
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
