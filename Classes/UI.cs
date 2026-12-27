using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using DG.Tweening;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArchHorizonsMod;

public class UI
{
	private static GameObject GPButtonContainer;
	private static GameObject CustomGPContainer;
	private static GameObject GPSwitchBtn;
	private static GameObject GPButton;
	private static Dictionary<string, GameObject> GPDefButtons = [];
	public static bool viewingCustomGPs = false;

	[HarmonyPostfix]
	[HarmonyPatch(typeof(Scene_MainMenu), nameof(Scene_MainMenu.Start))]
	public static void MainStart()
	{
		if (!Plugin.assets) return;
		GPDefButtons.Clear();
		GameObject canvas = SceneManager.GetSceneByName("MainMenu").GetRootGameObjects().First(e => e.name == "Canvas_MainMenu");

		GPButtonContainer = canvas.transform.Find("SinglePlay").Find("SelectArea").gameObject;
		GPButton = GameObject.Instantiate(GPButtonContainer.transform.GetChild(0).gameObject);
		Transform bottomNav = canvas.transform.Find("SinglePlay").Find("BG").Find("BottomBar");
		GPSwitchBtn = GameObject.Instantiate(bottomNav.GetChild(2).gameObject, bottomNav);
		GPSwitchBtn.transform.localPosition += new Vector3(300, 0, 0);
		GPSwitchBtn.GetComponentInChildren<TextMeshProUGUI>().text = "Custom GPs";
		GPSwitchBtn.GetComponent<Button>().onClick.m_PersistentCalls.Clear();
		GPSwitchBtn.GetComponent<Button>().onClick.AddListener((Action)(() =>
		{
			viewingCustomGPs = !viewingCustomGPs;
			GPButtonContainer.active = !viewingCustomGPs;
			CustomGPContainer.active = viewingCustomGPs;
			if (viewingCustomGPs) GPSwitchBtn.GetComponentInChildren<TextMeshProUGUI>().text = "Vanilla GPs";
			else GPSwitchBtn.GetComponentInChildren<TextMeshProUGUI>().text = "Custom GPs";
		}));
		/*
		var customBtn = GameObject.Instantiate(bottomNav.GetChild(2).gameObject, bottomNav);
		customBtn.transform.localPosition += new Vector3(600, 0, 0);
		customBtn.GetComponentInChildren<TextMeshProUGUI>().text = "Open mod folder";
		customBtn.GetComponent<Button>().onClick.m_PersistentCalls.Clear();
		customBtn.GetComponent<Button>().onClick.AddListener((Action)(() =>
		{
			Directory.CreateDirectory(Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "AddonBundles"));
			Application.OpenURL("file:///" + Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "AddonBundles"));
		}));
		*/

		SetupButtons();
	}

	public static void SetupButtons()
	{
		CustomGPContainer = GameObject.Instantiate(Plugin.assets.LoadAsset<GameObject>("ArchHorizonsCustomGPs"));
		CustomGPContainer.transform.SetParent(GPButtonContainer.transform.parent);
		CustomGPContainer.active = false;
		ArchEmperorLib.Utils.RescaleUI(CustomGPContainer);

		var rect = CustomGPContainer.GetComponent<RectTransform>();
		rect.pivot = new(0, .5f);
		rect.anchorMin = new(0, 0);
		rect.anchorMax = new(0, 1);
		rect.sizeDelta = new(800, -300);
		rect.anchoredPosition = new(100, 0);

		foreach (var bundleIdDef in BundleParser.loadedModDefs)
		{
			// Bundle container for GPs
			var bundleObj = GameObject.Instantiate(Plugin.assets.LoadAsset<GameObject>("ArchHorizonsBundle"));
			bundleObj.transform.SetParent(CustomGPContainer.transform.GetChild(0).GetChild(0).GetChild(0));
			ArchEmperorLib.Utils.RescaleUI(bundleObj);

			Button campaignBtn = bundleObj.transform.GetChild(0).GetComponent<Button>();
			campaignBtn.transform.GetChild(0).GetComponent<TextMeshProUGUI>().text = bundleIdDef.Value.bundleName;
			campaignBtn.onClick.AddListener((Action)(() => { bundleObj.transform.GetChild(1).gameObject.active = !bundleObj.transform.GetChild(1).gameObject.active; }));

			List<GrandprixDef> gpDefs = [];
			foreach (var GPUUID in BundleParser.BundleIDtoGPIDs[bundleIdDef.Key])
				gpDefs.Add(BundleParser.GPIDtoGPDef[GPUUID]);
			gpDefs.Sort((a, b) => a._Difficulty.CompareTo(b._Difficulty));

			bool odd = false;
			foreach (var gpDef in gpDefs)
			{
				// GP row
				GameObject gpObj = GameObject.Instantiate(Plugin.assets.LoadAsset<GameObject>($"ArchHorizonsGP_{(odd ? "L" : "R")}"), bundleObj.transform.GetChild(1));
				ArchEmperorLib.Utils.RescaleUI(gpObj);

				// GP data
				gpObj.transform.GetChild(1).GetChild(1).GetComponent<TextMeshProUGUI>().text = gpDef._Name;
				gpObj.transform.GetChild(1).GetChild(2).GetComponent<TextMeshProUGUI>().text = $"[ Class {gpDef._Difficulty} ]";

				gpObj.GetComponent<UI_ButtonID>()._id = gpDef._ID;
				gpObj.GetComponent<UI_ButtonID>()._class = gpDef._Difficulty;
				gpObj.GetComponent<Button>().onClick.AddListener((Action)(() => UI_SinglePlay.ins.Main_Single_Decide()));

				// Hover animations
				var eventTrigger = gpObj.AddComponent<EventTrigger>();
				var triggerEntry = new EventTrigger.Entry() { eventID = EventTriggerType.PointerEnter };
				triggerEntry.callback.AddListener((Action<BaseEventData>)((data) => GPButtonPointerEnter(eventTrigger.gameObject)));
				eventTrigger.delegates.Add(triggerEntry);
				triggerEntry = new EventTrigger.Entry() { eventID = EventTriggerType.PointerExit };
				triggerEntry.callback.AddListener((Action<BaseEventData>)((data) => GPButtonPointerExit(eventTrigger.gameObject)));
				eventTrigger.delegates.Add(triggerEntry);

				odd = !odd;

				if (!GPDefButtons.ContainsKey($"ArchGP_{bundleIdDef.Value.bundleName}_{gpDef._Name}")) GPDefButtons.Add($"ArchGP_{bundleIdDef.Value.bundleName}_{gpDef._Name}", gpObj);
			}
		}

		RefreshRanks();
	}

	public static void UnloadUI()
	{
		CustomGPContainer.active = false;
		GPSwitchBtn.active = false;
		CustomGPContainer = null;
		GPSwitchBtn = null;
		GPDefButtons.Clear();

		GPButtonContainer.active = true;
		viewingCustomGPs = false;
		UI_SinglePlay.ins.Main_Single_LoadInfo(0, new(-1000, -1000));
	}

	private static void GPButtonPointerEnter(GameObject obj)
	{
		obj.transform.GetChild(0).GetChild(0).GetChild(0).DOLocalMoveY(0, .2f);
		UI_SinglePlay.ins.Main_Single_LoadInfo(obj.GetComponent<UI_ButtonID>()._id, new(-1000, -1000));

	}
	private static void GPButtonPointerExit(GameObject obj)
	{
		var target = obj.transform.GetChild(0).GetChild(0).GetChild(0);
		target.DOLocalMoveY(-5, .2f).OnComplete((Action)(() => target.localPosition = new(0, 5, 0)));
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(MatchmakingUI), nameof(MatchmakingUI.InitCreateSession))]
	public static void MatchmakingUI_InitCreateSession(MatchmakingUI __instance)
	{
		__instance.Create_Field.transform.GetChild(2).GetComponent<ScrollRect>().vertical = true;
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(MatchmakingUI), nameof(MatchmakingUI.GetLandText))]
	public static void GetLandText(VenueData.Landscape land, ref string __result)
	{
		if (land > (VenueData.Landscape)7)
		{
			string str = LocalizationSettings.Instance.GetStringDatabase().GetTable("Single", LocalizationSettings.SelectedLocale).GetEntry("spm" + ((int)land + 13))?.Value;
			if (str != null) __result = str;
			else Plugin.LogWarning("Couldn't find a translation for Land ID " + ((int)land + 13));
		}
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(UI_SinglePlay), nameof(UI_SinglePlay.Main_Single_ShowUI))]
	[HarmonyPatch(typeof(UI_SinglePlay), nameof(UI_SinglePlay.ToggleHardMode))]
	public static void RefreshRanks()
	{
		foreach (var GPDefButton in GPDefButtons)
		{
			string key = GPDefButton.Key;
			if (GameVariable.IsHardMode)
				key = key.Insert(6, "H");

			int rank = DataManager.ins.GetSinglePlayResult(key);
			Plugin.LogDebug(key + " : " + rank);
			Image bg = GPDefButton.Value?.transform.GetChild(0).GetChild(0).GetComponent<Image>();
			if (bg == null) continue;
			switch (rank)
			{
				case 1:
					bg.color = UI_SinglePlay.ins._GrandprixMenu.btnColors[0]; break;
				case 2:
					bg.color = UI_SinglePlay.ins._GrandprixMenu.btnColors[1]; break;
				case 3:
					bg.color = UI_SinglePlay.ins._GrandprixMenu.btnColors[2]; break;
				case 0:
				default:
					bg.color = UI_SinglePlay.ins._GrandprixMenu.btnColors[3]; break;
			}
		}
	}
}