using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA.UI;

public class RydeMeJobs : Script
{
	public const string Version = "v6.1.1";

	public const int ExtraBase = 45;

	private readonly List<Job> jobs = new List<Job>();

	private readonly List<PuzzleContact> extras = new List<PuzzleContact>();

	private Job extrasOwner;

	private int nextJobTick;

	private static readonly int HashFlashhand = Util.Joaat("cellphone_flashhand");

	private static readonly int HashAppContacts = Util.Joaat("appcontacts");

	private const int CONTROL_PHONE_SELECT = 176;

	private int movieModel;

	private int movieHandle;

	private bool selectWasDown;

	private int selectQuery = -1;

	private int dialSound = -1;

	private int answerAt = -1;

	private int closeAt = -1;

	private int hideNoteAt = -1;

	private int callScaleform;

	private Job calling;

	private string callName = string.Empty;

	private int callingExtra = -1;

	public RydeMeJobs()
	{
		base.Interval = 0;
		JobSettings.Load();
		jobs.Add(new RideJob());
		jobs.Add(new FoodJob());
		jobs.Add(new TowJob());
		jobs.Add(new HuntJob());
		jobs.Add(new TacJob());
		base.Tick += OnTick;
		base.KeyDown += OnKeyDown;
		base.Aborted += OnAborted;
		string text = string.Empty;
		for (int i = 0; i < jobs.Count; i++)
		{
			string text2 = text;
			text = text2 + ((i <= 0) ? string.Empty : ", ") + "'" + jobs[i].ContactName + "' at " + jobs[i].ContactIndex;
		}
		Util.Log("loaded v6.1.1, contacts " + text);
	}

	private Job ActiveJob()
	{
		for (int i = 0; i < jobs.Count; i++)
		{
			if (jobs[i].Active)
			{
				return jobs[i];
			}
		}
		return null;
	}

	private string RequestFrom(Job job)
	{
		Job job2 = ActiveJob();
		if (job2 != null && job2 != job)
		{
			return "Finish your " + job2.ContactName + " job first.";
		}
		return job.Request();
	}

	private void OnTick(object sender, EventArgs e)
	{
		try
		{
			PhoneUpdate();
		}
		catch (Exception ex)
		{
			Util.Log("phone error: " + ex.GetType().Name + ": " + ex.Message);
		}
		Job job = ActiveJob();
		if (job != null)
		{
			try
			{
				job.Frame();
			}
			catch (Exception ex2)
			{
				Util.Log(job.ContactName + " frame error: " + ex2.GetType().Name + ": " + ex2.Message);
			}
		}
		int gameTime = Game.GameTime;
		if (gameTime < nextJobTick)
		{
			return;
		}
		nextJobTick = gameTime + 200;
		for (int i = 0; i < jobs.Count; i++)
		{
			try
			{
				jobs[i].Background();
			}
			catch (Exception ex3)
			{
				Util.Log(jobs[i].ContactName + " background error: " + ex3.Message);
			}
		}
		if (job == null)
		{
			return;
		}
		try
		{
			job.Update(gameTime);
		}
		catch (Exception ex4)
		{
			Util.Log(job.ContactName + " error: " + ex4.GetType().Name + ": " + ex4.Message);
		}
	}

	private void OnKeyDown(object sender, KeyEventArgs e)
	{
		for (int i = 0; i < jobs.Count; i++)
		{
			Job job = jobs[i];
			if (job.RequestKey == Keys.None || e.KeyCode != job.RequestKey)
			{
				continue;
			}
			try
			{
				string text = RequestFrom(job);
				if (text != null)
				{
					Util.Msg(job.ContactName, (!job.Active) ? "Request" : "Job accepted", text);
				}
			}
			catch (Exception ex)
			{
				Util.Log("request error: " + ex.Message);
			}
		}
	}

	private void OnAborted(object sender, EventArgs e)
	{
		for (int i = 0; i < jobs.Count; i++)
		{
			try
			{
				jobs[i].Abort();
			}
			catch (Exception)
			{
			}
		}
	}

	private int PhoneMovie()
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, Game.Player.Character.Handle);
		if (num == movieModel && movieHandle != 0)
		{
			return movieHandle;
		}
		string text = "cellphone_ifruit";
		if (num == Util.Joaat("player_one"))
		{
			text = "cellphone_badger";
		}
		else if (num == Util.Joaat("player_two"))
		{
			text = "cellphone_facade";
		}
		movieHandle = Function.Call<int>(Hash.REQUEST_SCALEFORM_MOVIE, text);
		movieModel = num;
		return movieHandle;
	}

	private void PhoneUpdate()
	{
		int gameTime = Game.GameTime;
		if (hideNoteAt >= 0 && gameTime >= hideNoteAt)
		{
			hideNoteAt = -1;
			RemoveActiveNotification();
		}
		if (answerAt >= 0 && gameTime >= answerAt)
		{
			answerAt = -1;
			StopDial();
			DisplayCallUI(callScaleform, callName, "CELL_219");
			if (callingExtra >= 0)
			{
				if (calling.Active)
				{
					calling.CallExtra(callingExtra);
				}
				callingExtra = -1;
				closeAt = gameTime + 700;
			}
			else
			{
				string text = RequestFrom(calling);
				if (text != null)
				{
					Util.Msg(calling.ContactName, (!calling.Active) ? "Request" : "Job accepted", text);
				}
				closeAt = gameTime + 1500;
			}
		}
		if (closeAt >= 0 && gameTime >= closeAt)
		{
			closeAt = -1;
			ClosePhone();
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) == 0)
		{
			selectWasDown = false;
			selectQuery = -1;
			return;
		}
		int num = PhoneMovie();
		if (num == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, num))
		{
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashAppContacts) > 0)
		{
			for (int i = 0; i < jobs.Count; i++)
			{
				DrawContact(num, jobs[i].ContactIndex, jobs[i].ContactName);
			}
			extras.Clear();
			extrasOwner = ActiveJob();
			if (extrasOwner != null)
			{
				extrasOwner.Extras(extras);
			}
			for (int j = 0; j < extras.Count; j++)
			{
				DrawContact(num, 45 + j, extras[j].Name);
			}
			bool flag = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 176);
			if (flag && !selectWasDown && selectQuery < 0 && answerAt < 0)
			{
				Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "GET_CURRENT_SELECTION");
				selectQuery = Function.Call<int>(Hash.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
			}
			selectWasDown = flag;
		}
		if (selectQuery < 0 || !Function.Call<bool>(Hash.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, selectQuery))
		{
			return;
		}
		int num2 = Function.Call<int>(Hash.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, selectQuery);
		selectQuery = -1;
		bool flag2 = false;
		for (int k = 0; k < jobs.Count; k++)
		{
			if (num2 == jobs[k].ContactIndex)
			{
				StartCall(num, jobs[k], -1, jobs[k].ContactName);
				flag2 = true;
				break;
			}
		}
		int num3 = num2 - 45;
		if (!flag2 && extrasOwner != null && num3 >= 0 && num3 < extras.Count)
		{
			StartCall(num, extrasOwner, extras[num3].Id, extras[num3].Name);
		}
	}

	private static void DrawContact(int h, int slot, string name)
	{
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 2);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, slot);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, name);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_999");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private void StartCall(int h, Job job, int extraId, string name)
	{
		Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "appcontacts");
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, true, 1);
		callScaleform = h;
		calling = job;
		callingExtra = extraId;
		callName = name;
		DisplayCallUI(h, name, "CELL_211");
		dialSound = Function.Call<int>(Hash.GET_SOUND_ID);
		Function.Call(Hash.PLAY_SOUND_FRONTEND, dialSound, "Dial_and_Remote_Ring", "Phone_SoundSet_Default", true);
		answerAt = Game.GameTime + ((extraId < 0) ? 2500 : 1000);
		hideNoteAt = Game.GameTime + 50;
		Util.Log("contact called: " + name);
	}

	private void StopDial()
	{
		if (dialSound >= 0)
		{
			Function.Call(Hash.STOP_SOUND, dialSound);
			Function.Call(Hash.RELEASE_SOUND_ID, dialSound);
			dialSound = -1;
		}
	}

	private static void DisplayCallUI(int h, string name, string statusLabel)
	{
		string text = ((!Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, statusLabel)) ? string.Empty : Function.Call<string>(Hash.GET_FILENAME_FOR_AUDIO_CONVERSATION, statusLabel));
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 3);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, name, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, text, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "DISPLAY_VIEW");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private static void RemoveActiveNotification()
	{
		try
		{
			int num = Notification.Show(string.Empty);
			Notification.Hide(num);
			Notification.Hide(num - 1);
		}
		catch (Exception)
		{
		}
	}

	private void ClosePhone()
	{
		StopDial();
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, false, 1);
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) != 0)
		{
			int num = PhoneMovie();
			Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "SHUTDOWN_MOVIE");
			Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
			Script.Wait(0);
			Function.Call(Hash.DESTROY_MOBILE_PHONE);
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_flashhand");
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_controller");
			Script.Wait(0);
			StartGameScript("cellphone_flashhand");
			StartGameScript("cellphone_controller");
			movieHandle = 0;
		}
	}

	private static void StartGameScript(string name)
	{
		Function.Call(Hash.REQUEST_SCRIPT, name);
		int num = Game.GameTime + 5000;
		while (!Function.Call<bool>(Hash.HAS_SCRIPT_LOADED, name))
		{
			if (Game.GameTime > num)
			{
				return;
			}
			Function.Call(Hash.REQUEST_SCRIPT, name);
			Script.Wait(0);
		}
		Function.Call(Hash.START_NEW_SCRIPT, name, 1424);
		Function.Call(Hash.SET_SCRIPT_AS_NO_LONGER_NEEDED, name);
	}
}
