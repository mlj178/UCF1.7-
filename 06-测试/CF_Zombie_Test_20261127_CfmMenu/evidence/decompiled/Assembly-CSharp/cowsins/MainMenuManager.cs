using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace cowsins;

public class MainMenuManager : MonoBehaviour
{
	[Serializable]
	public class MainMenuSection
	{
		public string sectionName;

		public CanvasGroup section;
	}

	[SerializeField]
	[Header("Sections")]
	private MainMenuSection[] mainMenuSections;

	private CanvasGroup objectToLerp;

	private AudioSource audioSource;

	public static MainMenuManager Instance { get; private set; }

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
		}
		else if (Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	private void Start()
	{
		mainMenuSections[0].section.gameObject.SetActive(value: true);
		mainMenuSections[0].section.alpha = 1f;
		for (int i = 1; i < mainMenuSections.Length; i++)
		{
			mainMenuSections[i].section.gameObject.SetActive(value: false);
			mainMenuSections[i].section.alpha = 0f;
		}
		audioSource = GetComponent<AudioSource>();
	}

	private void Update()
	{
		if ((bool)objectToLerp)
		{
			CanvasGroup canvasGroup = objectToLerp;
			if ((object)canvasGroup == null || !(canvasGroup.alpha >= 1f))
			{
				objectToLerp.gameObject.SetActive(value: true);
				objectToLerp.alpha += Time.deltaTime * 3f;
			}
		}
	}

	public void SetObjectToLerp(CanvasGroup To)
	{
		objectToLerp = To;
	}

	public void ChangeScene(int scene)
	{
		SceneManager.LoadScene(scene);
	}

	public void LoadScene(int sceneIndex)
	{
		SceneManager.LoadSceneAsync(sceneIndex);
	}
}
