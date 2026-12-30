using System.Collections.Generic;
using System.IO;
using ArchEmperorLib;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace ArchHorizonsMod;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInProcess("BREAK ARTS III.exe")]
[BepInDependency("ArchEmperorLib", BepInDependency.DependencyFlags.HardDependency)]

public class Plugin : BasePlugin
{
	internal static new ManualLogSource Log;
	public static ConfigEntry<ModSettingsManager.ToggleEnum> debugMode;
	public static CycleConfigEntry<ModSettingsManager.ToggleEnum> confDebugMode;
	public static ConfigFile config;
	public static UniverseLib.AssetBundle assets;
	public override void Load()
	{
		debugMode = Config.Bind("Debug", "debugMode", ModSettingsManager.ToggleEnum.off, "Log additional events for debugging purposes.");

		Log = BepInEx.Logging.Logger.CreateLogSource("ArchHorizonsMod");
		var harmony = Harmony.CreateAndPatchAll(typeof(Main));
		harmony.PatchAll(typeof(MainPatch));
		harmony.PatchAll(typeof(UI));
		harmony.PatchAll(typeof(AddressableSceneInjection));
		harmony.PatchAll(typeof(CircuitPatch));

		string bundlePath = Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "archhorizons_ui");
		if (!File.Exists(bundlePath))
			Log.LogError($"Bundle not found at: {bundlePath}");
		else
		{
			assets = UniverseLib.AssetBundle.LoadFromFile(bundlePath);
			if (assets == null) Log.LogError("Failed to load assets!");
		}

		BundleParser.PreParseBundles();
		ModRecord record = new()
		{
			Id = MyPluginInfo.PLUGIN_GUID,
			Name = MyPluginInfo.PLUGIN_NAME,
			Version = MyPluginInfo.PLUGIN_VERSION,
			Scope = RequirementScope.Everyone,
			Strictness = VersionStrictness.Exact,
			BundleRetriever = static () => BundleParser.loadedModRecords,
			BundleFolder = Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "AddonBundles"),
			PluginLoader = SetLoadMod
		};
		ModRegistry.Register(record);
	}

	public static bool UnloadMod()
	{
		try
		{
			UI.UnloadUI();
			BundleParser.UnloadMod();
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.Unloaded);
			return true;
		}
		catch (System.Exception ex)
		{
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.Error);
			LogError(ex);
		}
		return false;
	}
	public static bool LoadMod()
	{
		try
		{
			BundleParser.PreParseBundles();
			BundleParser.ParseBundles();
			BundleParser.PopulateLocalization();
			UI.MainStart();
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.OK);
			return true;
		}
		catch (System.Exception ex)
		{
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.Error);
			LogError(ex);
		}
		return false;
	}
	public static bool ReloadMod()
	{
		try
		{
			UnloadMod();
			LoadMod();
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.OK);
			return true;
		}
		catch (System.Exception ex)
		{
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.Error);
			LogError(ex);
		}
		return false;
	}
	public static bool SetLoadMod(bool load)
	{
		try
		{
			if (load) return LoadMod();
			else return UnloadMod();
		}
		catch (System.Exception ex)
		{
			ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.Error);
			LogError(ex);
		}
		return false;
	}

	public static void LogInfo(object data) => Log.LogInfo(data);
	public static void LogWarning(object data) => Log.LogWarning(data);
	public static void LogError(object data) => Log.LogError(data);
	public static void LogDebug(object data) { if (debugMode.Value == ModSettingsManager.ToggleEnum.on) Log.LogInfo(data); }
}

public class Main
{
	[HarmonyPrefix]
	[HarmonyPatch(typeof(SceneManager), nameof(SceneManager.LoadSceneAsync), [typeof(string), typeof(LoadSceneMode)])]
	public static void LoadSceneAsync(string sceneName, ref AsyncOperation __result, ref bool __runOriginal)
	{
		if (sceneName != "Labo" && BundleParser.modTrackPlaceIDs.ContainsKey(sceneName))
		{
			__runOriginal = false;
			__result = Addressables.LoadSceneAsync(sceneName, LoadSceneMode.Additive, activateOnLoad: false).WaitForCompletion().m_Operation;
		}
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetGpKey))]
	public static void GetGpKey(GrandprixDataContainer __instance, int index, ref bool __runOriginal, ref string __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (!BundleParser.GPIDtoGPDef.ContainsKey(index))
				Plugin.LogError($"Tried retrieving GPDef for GP UUID {index}, but couldn't find it.");
			else
			{
				string gpName = BundleParser.GPIDtoGPDef[index]._Name;
				string bundleName = BundleParser.GPIDtoBundleName[index];
				__result = $"ArchGP{(GameVariable.IsHardMode ? "H" : "")}_{bundleName}_{gpName}";
			}
		}
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetDef))]
	public static void GetDef(GrandprixDataContainer __instance, int index, ref bool __runOriginal, ref GrandprixDef __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (BundleParser.GPIDtoGPDef.ContainsKey(index))
				__result = BundleParser.GPIDtoGPDef[index];
			else
				Plugin.LogError($"Tried retrieving GPDef for GP UUID {index}, but couldn't find it.");
		}
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetDifficulty))]
	public static void GetDifficulty(GrandprixDataContainer __instance, int index, ref bool __runOriginal, ref int __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (BundleParser.GPIDtoGPDef.ContainsKey(index))
				__result = BundleParser.GPIDtoGPDef[index]._Difficulty;
			else
				Plugin.LogError($"Tried retrieving difficulty for GP UUID {index}, but couldn't find it.");
		}
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetMatch))]
	public static void GetMatch(GrandprixDataContainer __instance, int index, bool IsHard, ref bool __runOriginal, ref Il2CppStructArray<CustomMatchData.MatchData> __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (BundleParser.GPIDtoGPDef.ContainsKey(index))

				__result = IsHard ? BundleParser.GPIDtoGPDef[index]._Stages_Hard : BundleParser.GPIDtoGPDef[index]._Stages;
			else
				Plugin.LogError($"Tried retrieving stages for GP UUID {index}, but couldn't find it.");
		}
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetEnemyCodes))]
	public static void GetEnemyCodes(GrandprixDataContainer __instance, int index, ref bool __runOriginal, ref Il2CppStringArray __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (BundleParser.GPIDtoGPDef.ContainsKey(index))
				__result = BundleParser.GPIDtoGPDef[index]._EnemyCodes;
			else
				Plugin.LogError($"Tried retrieving enemy codes for GP UUID {index}, but couldn't find it.");
		}
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GrandprixDataContainer), nameof(GrandprixDataContainer.GetEnemyLevels))]
	public static void GetEnemyLevels(GrandprixDataContainer __instance, int index, bool IsHard, ref bool __runOriginal, ref Il2CppStructArray<float> __result)
	{
		if (__instance.grandprixDatas.Length < index)
		{
			__runOriginal = false;
			if (BundleParser.GPIDtoGPDef.ContainsKey(index))
				__result = IsHard ? BundleParser.GPIDtoGPDef[index]._EnemyLevels_Hard : BundleParser.GPIDtoGPDef[index]._EnemyLevels;
			else
				Plugin.LogError($"Tried retrieving enemy levels for GP UUID {index}, but couldn't find it.");
		}
	}
}

public class MainPatch
{
	private static bool init = false;
	private static CreditBlock MakeCredits()
	{
		CreditBlock creditData = new();
		if (Plugin.assets)
			creditData.AddLogo(Plugin.assets.LoadAsset<Sprite>("HorizonsModLogo"));
		creditData.AddText(CreditBlock.FONT_SIZE.TITLE, "ARCHITECT'S HORIZONS MOD");
		creditData.AddSeparator();
		creditData.AddText(CreditBlock.FONT_SIZE.ROLE, "DEVELOPER");
		creditData.AddText(CreditBlock.FONT_SIZE.NORMAL, "Merilax");
		return creditData;
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(Scene_MainMenu), nameof(Scene_MainMenu.Start))]
	public static void MainStart()
	{
		BundleParser.ParseBundles();
		if (!init)
		{
			Plugin.confDebugMode = new(ArchEmperorLib.MyPluginInfo.PLUGIN_GUID, Plugin.debugMode, ModSettingsManager.ConfigEnums.toggleEnums);

			BundleParser.PopulateLocalization();
			LocalizationSettings.add_SelectedLocaleChanged((Il2CppSystem.Action<UnityEngine.Localization.Locale>)((locale) => BundleParser.PopulateLocalization()));
			Localization.AddTranslation(MyPluginInfo.PLUGIN_GUID, new() { { Localization.Locales.DEFAULT, Locale.englishDict } });

			ModManager.SetCredits(MyPluginInfo.PLUGIN_GUID, MakeCredits());

			SettingBlock settingBlock = new();
			settingBlock.AddSetting(Locale.Items.DEBUG_MODE, Plugin.confDebugMode);
			ModManager.SetSettings(MyPluginInfo.PLUGIN_GUID, settingBlock);

			ModManager.OnModSettignsApply += static (guid) => { if (MyPluginInfo.PLUGIN_GUID == guid) Plugin.confDebugMode.Confirm(); };
			ModManager.OnModSettignsCancel += static (guid) => { if (MyPluginInfo.PLUGIN_GUID == guid) Plugin.confDebugMode.Cancel(); };
			ModManager.OnModSettignsRefresh += static (guid) => { if (MyPluginInfo.PLUGIN_GUID == guid) Plugin.confDebugMode.Cancel(); };
		}

		ModManager.SetModStatus(MyPluginInfo.PLUGIN_GUID, ModManager.ModStatusEnum.OK);
		init = true;
	}
}

public class Locale()
{
	public static class Items
	{
		public const string DEBUG_MODE = "DEBUG_MODE";
	}
	public readonly static Dictionary<string, string> englishDict = new()
	{ {Items.DEBUG_MODE, "Debug mode"} };
}