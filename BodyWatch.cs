using GTA.Native;

public class BodyWatch
{
	private int veh;

	private float last;

	public float Lost;

	public void Reset()
	{
		veh = 0;
		last = 0f;
		Lost = 0f;
	}

	public void Step(int v)
	{
		if (v != 0 && Util.Exists(v))
		{
			float num = Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, v);
			if (v == veh && num < last)
			{
				Lost += last - num;
			}
			veh = v;
			last = num;
		}
	}
}
