using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CFAssault;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CFMapRuntimeAudit : MonoBehaviour
{
	[Serializable]
	public class Entry
	{
		public string scene;

		public int frames;

		public Vector3 start;

		public Vector3 end;

		public bool grounded;

		public bool finite;

		public bool axesAvailable;
	}

	[Serializable]
	public class Result
	{
		public Entry[] scenes;

		public string[] errors;
	}

	private List<string> errors = new List<string>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Init()
	{
		if (Environment.GetCommandLineArgs().Contains("-cfMapAudit"))
		{
			GameObject obj = new GameObject("Runtime port audit");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			obj.AddComponent<CFMapRuntimeAudit>();
		}
	}

	private void OnEnable()
	{
		Application.logMessageReceived += Log;
	}

	private void OnDisable()
	{
		Application.logMessageReceived -= Log;
	}

	private void Log(string message, string trace, LogType type)
	{
		if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
		{
			errors.Add(message);
		}
	}

	private IEnumerator Start()
	{
		Application.runInBackground = true;
		QualitySettings.vSyncCount = 0;
		Application.targetFrameRate = 60;
		List<Entry> results = new List<Entry>();
		for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
		{
			if (index > 0)
			{
				yield return SceneManager.LoadSceneAsync(index);
			}
			yield return null;
			CFMapExplorer cFMapExplorer = UnityEngine.Object.FindFirstObjectByType<CFMapExplorer>();
			cFMapExplorer.enabled = false;
			CharacterController motor = cFMapExplorer.GetComponent<CharacterController>();
			Vector3 start = motor.transform.position;
			bool axes = false;
			try
			{
				Input.GetAxisRaw("Horizontal");
				Input.GetAxisRaw("Vertical");
				Input.GetAxisRaw("Mouse X");
				axes = true;
			}
			catch (Exception ex)
			{
				errors.Add(ex.Message);
			}
			int first = Time.frameCount;
			float vertical = -2f;
			for (int frame = 0; frame < 180; frame++)
			{
				if (motor.isGrounded && vertical < 0f)
				{
					vertical = -2f;
				}
				vertical -= 19.6f * Time.deltaTime;
				motor.Move((Vector3.up * vertical + ((frame > 30 && frame < 90) ? (motor.transform.forward * 2f) : Vector3.zero)) * Time.deltaTime);
				yield return null;
			}
			Vector3 position = motor.transform.position;
			results.Add(new Entry
			{
				scene = SceneManager.GetActiveScene().name,
				frames = Time.frameCount - first,
				start = start,
				end = position,
				grounded = motor.isGrounded,
				finite = (float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z)),
				axesAvailable = axes
			});
		}
		string[] commandLineArgs = Environment.GetCommandLineArgs();
		int num = Array.IndexOf(commandLineArgs, "-cfMapAuditOutput");
		File.WriteAllText((num >= 0) ? commandLineArgs[num + 1] : Path.Combine(Application.persistentDataPath, "CFMapRuntimeAudit.json"), JsonUtility.ToJson(new Result
		{
			scenes = results.ToArray(),
			errors = errors.ToArray()
		}, prettyPrint: true));
		Application.Quit((errors.Count != 0 || !results.All((Entry x) => x.finite && x.grounded && x.frames >= 180 && x.axesAvailable)) ? 1 : 0);
	}
}
