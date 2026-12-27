using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ArchEmperorLib;
using BepInEx;
using Fusion;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.IO;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace ArchHorizonsMod;

public class BundleParser
{
	public static Dictionary<int, ModDataStructs.ModDefinition> pendingLoadModDefs = [];
	public static Dictionary<int, ModDataStructs.ModDefinition> loadedModDefs = [];
	public static List<BundleRecord> pendingLoadedModRecords = [];
	public static List<BundleRecord> loadedModRecords = [];
	public static Dictionary<int, string> GPIDtoBundleName = [];
	public static Dictionary<int, List<int>> BundleIDtoGPIDs = []; // Bundle ID : [GP IDs]
	public static Dictionary<int, GrandprixDef> GPIDtoGPDef = []; //  GP ID : GP Def
	public static Dictionary<int, ModDataStructs.CustomGPData> GPIDtoCustomGPData = []; //  GP ID : GP Def
	public static Dictionary<ModDataStructs.PlaceDef, int> placeDefToBundleID = [];
	private static Dictionary<string, SceneRef> sceneNameToPath = [];
	private static List<IResourceLocator> allResourceLocators = [];
	public static Dictionary<string, int> modTrackPlaceIDs = new()
	{
		{"Grass_Day", 0},
		{"Grass_Night", 1},
		{"Canyon_Day_Layout01", 2},
		{"Canyon_Day_Layout02", 3},
		{"Canyon_Day_Battle", 4},
		{"Cyber_Racing01", 5},
		{"Cyber_Racing02", 6},
		{"Cyber_Battle", 7},
		{"Sky_Racing01", 8},
		{"Sky_Battle", 9},
		{"Ocean_Racing01", 10},
		{"Ocean_Racing02", 11},
		{"Ocean_Battle", 12},
		{"Ocean_Battle_Night", 13},
		{"Canyon_Night_Layout01", 14},
		{"Canyon_Night_Layout02", 15},
		{"Canyon_Night_Battle", 16},
		{"Moon_Battle", 17},
		{"Labo", 18},
		{"Sky_Racing02", 19}, // Buffer, unused.
		{"Test", 20}, // Buffer, unused.
	};
	public static Dictionary<string, int> modTrackLandIDs = new()
	{
		{"TestPlay", 0},
		{"Grass", 1},
		{"Canyon", 2},
		{"CloudSea", 3},
		{"Sea", 4},
		{"Cyber", 5},
		{"Moon", 6},
		{"Labo", 7},
	};
	public static Dictionary<string, int> trackImageIDs = new()
	{
		{"c01", 0},
		{"c02", 1},
		{"c03", 2},
		{"c04", 3},
		{"c05", 4},
		{"c06", 5},
		{"c07", 6},
		{"c08", 7},
		{"c09", 8},
		{"Unused_Test", 9},
	};
	public static Dictionary<string, int> fieldImageIDs = new()
	{
		{"Lands_Grass_Day", 0},
		{"Lands_Canyon", 1},
		{"Lands_Cloud", 2},
		{"Lands_Sea", 3},
		{"Lands_Cyber", 4},
		{"Lands_Moon", 5},
		{"Unused_Test", 6},
	};
	public static Dictionary<string, int> musicIDs = new()
	{
		{"GARAGE_A", 0},
		{"GARAGE_B", 1},
		{"RACE_A", 2},
		{"RACE_B", 3},
		{"BATTLE_A", 4},
		{"BATTLE_B", 5},
		{"BATTLERACE_A", 6},
		{"BATTLERACE_B", 7},
		{"Buffer1", 8},
		{"Buffer2", 9},
		{"MainTheme", 10},
		{"Buffer3", 11},
		{"JKR", 12},
	};

	private const int PLACE_ID_OFFSET = 9;
	private const int TRACK_THUMB_ID_OFFSET = 20;
	private const int FIELD_THUMB_ID_OFFSET = 23;
	private const int D_CIRCUIT_IMAGE_ID_OFFSET = 19;
	private const int MUSIC_ID_OFFSET = 17;

	public static Dictionary<int, ModDataStructs.TranslationTable> GPDescriptionTranslations = [];
	public static Dictionary<int, ModDataStructs.TranslationTable> PlaceNameTranslations = [];

	private static bool bundlesParsed = false;
	public static List<string> allManifestPaths = [];

	public static bool PreParseBundles()
	{
		if (bundlesParsed) return false;
		CheckFolderIntegrity();

		GatherManifests(Path.Combine(Paths.PluginPath, "ArchHorizonsMod")); // , "AddonBundles"

		foreach (string manifestPath in allManifestPaths)
		{
			Plugin.LogInfo("Pre parsing bundle: " + manifestPath);

			if (!File.Exists(manifestPath))
			{
				Plugin.LogError("Could not find a manifest.json file in path: " + manifestPath);
				continue;
			}

			var folder = Path.GetDirectoryName(manifestPath);

			try
			{
				string jsonStr = File.ReadAllText(manifestPath);
				ModDataStructs.ImportedModDefinition modDef = JsonSerializer.Deserialize<ModDataStructs.ImportedModDefinition>(jsonStr, new JsonSerializerOptions() { IncludeFields = true });

				if (modDef.bundleName == null || modDef.bundleName.Length <= 0)
				{
					Plugin.LogError("Manifest error: bundleName is empty.");
					continue;
				}
				if (modDef.customGPs == null || modDef.customGPs.Count <= 0)
				{
					Plugin.LogError("Manifest error: grandprixDefs is empty.");
					continue;
				}
				if (!File.Exists(Path.Combine(folder, modDef.bundleName + "_assets")))
				{
					Plugin.LogError("Could not find mod bundle file at: " + Path.Combine(folder, modDef.bundleName + "_assets"));
					continue;
				}
				if (!File.Exists(Path.Combine(folder, modDef.bundleName + "_scenes")))
				{
					Plugin.LogError("Could not find mod bundle file at: " + Path.Combine(folder, modDef.bundleName + "_scenes"));
					continue;
				}

				pendingLoadedModRecords.Add(new(modDef.bundleName, modDef.bundleVersion));
			}
			catch (System.Exception ex)
			{
				Plugin.LogError("Unexpected error while pre-parsing bundle: " + manifestPath);
				Plugin.LogError(ex);
			}
		}

		Plugin.LogInfo($"Detected {pendingLoadedModRecords.Count} circuit bundles.");

		return true;
	}

	public static bool ParseBundles()
	{
		if (bundlesParsed)
		{
			InjectAssets();
			return false;
		}

		allResourceLocators.Clear();

		CheckFolderIntegrity();

		string trackFolder = Path.Combine(Paths.PluginPath, "ArchHorizonsMod"); // , "AddonBundles"

		int modDefId = 10; // GP ID. Each bundle gets its own ID. Difficulty is then used to sort the GPs per-bundle.
		int GPID = 100;

		foreach (var manifestPath in allManifestPaths)
		{
			Plugin.LogInfo("Parsing bundle: " + manifestPath);

			if (!File.Exists(manifestPath))
			{
				Plugin.LogError("Could not find a manifest.json file in path: " + manifestPath);
				continue;
			}

			var folder = Path.GetDirectoryName(manifestPath);

			try
			{
				// Check integrity.

				string jsonStr = File.ReadAllText(manifestPath);
				ModDataStructs.ImportedModDefinition modDef = JsonSerializer.Deserialize<ModDataStructs.ImportedModDefinition>(jsonStr, new JsonSerializerOptions() { IncludeFields = true });

				if (modDef.bundleName == null || modDef.bundleName.Length <= 0)
				{
					Plugin.LogError("Manifest error: bundleName is empty.");
					continue;
				}
				if (!pendingLoadedModRecords.Any((e) => e.Name == modDef.bundleName))
				{
					Plugin.LogWarning("Bundle failed preloading earlier, skipping.");
					continue;
				}
				if (modDef.customGPs == null || modDef.customGPs.Count <= 0)
				{
					Plugin.LogError("Manifest error: grandprixDefs is empty.");
					continue;
				}
				if (!File.Exists(Path.Combine(folder, modDef.bundleName + "_assets")))
				{
					Plugin.LogError("Could not find mod bundle file at: " + Path.Combine(folder, modDef.bundleName + "_assets"));
					continue;
				}
				if (!File.Exists(Path.Combine(folder, modDef.bundleName + "_scenes")))
				{
					Plugin.LogError("Could not find mod bundle file at: " + Path.Combine(folder, modDef.bundleName + "_scenes"));
					continue;
				}

				// Register Addressables.

				var mapAssets = new ResourceLocationMap($"{modDef.bundleName}ContentCatalogAssets", 300);
				var bundleLoc = new ResourceLocationBase(
					modDef.bundleName + "_assets",
					Path.Combine(folder, modDef.bundleName + "_assets"),
					typeof(AssetBundleProvider).FullName,
					Il2CppType.From(typeof(IAssetBundleResource)));

				mapAssets.Add(modDef.bundleName + "_assets", bundleLoc.Cast<IResourceLocation>());
				var deps = new Il2CppReferenceArray<IResourceLocation>([bundleLoc.Cast<IResourceLocation>()]);

				var mapScenes = new ResourceLocationMap($"{modDef.bundleName}ContentCatalogScenes", 100);
				var sceneLoc = new ResourceLocationBase(
					modDef.bundleName + "_scenes",
					Path.Combine(folder, modDef.bundleName + "_scenes"),
					typeof(AssetBundleProvider).FullName,
					Il2CppType.From(typeof(IAssetBundleResource)));

				mapScenes.Add(modDef.bundleName + "_scenes", sceneLoc.Cast<IResourceLocation>());
				var sceneDeps = new Il2CppReferenceArray<IResourceLocation>([sceneLoc.Cast<IResourceLocation>()]);//bundleLoc.Cast<IResourceLocation>(), 

				// Start parsing imported Mod Defs.

				ModDataStructs.ModDefinition parsedModDef = new()
				{
					bundleName = modDef.bundleName,
					bundleVersion = modDef.bundleVersion,
					circuitThumbs = modDef.circuitThumbs,
					circuitTracks = modDef.circuitTracks
				};

				// Parse Place definitions.
				Plugin.LogDebug("Parsing Place definitions...");

				foreach (var item in modDef.placeDefs)
				{
					var placeDef = JsonSerializer.Deserialize<ModDataStructs.PlaceDef>(item, new JsonSerializerOptions() { IncludeFields = true });

					Plugin.LogDebug($"> {placeDef.placeKey}");

					if (modTrackPlaceIDs.ContainsKey(placeDef.placeKey))
					{
						Plugin.LogWarning($"Duplicate key {placeDef.placeKey} was already registered, skipping.");
						continue;
					}

					int stageId = modTrackPlaceIDs.Count + PLACE_ID_OFFSET;
					Plugin.LogDebug($"> Assigned Place ID: {stageId}");
					modTrackPlaceIDs.Add(placeDef.placeKey, stageId);

					if (!fieldImageIDs.ContainsKey(placeDef.fieldThumb))
					{
						if (!modDef.circuitThumbs.Any(e => e.name == placeDef.fieldThumb))
							Plugin.LogWarning($"Field thumbnail {placeDef.fieldThumb} was not found in the assets, default will be used.");
						else
						{
							RegisterAsset<Sprite>($"{modDefId}_thumb_{placeDef.fieldThumb}", modDef.circuitThumbs.Find(e => e.name == placeDef.fieldThumb).path, typeof(BundledAssetProvider), mapAssets, deps);
							fieldImageIDs.Add(placeDef.fieldThumb, stageId - 13);
						}
					}

					int trackThumbId = 0;
					if (!trackImageIDs.ContainsKey(placeDef.trackThumb))
					{
						if (!modDef.circuitTracks.Any(e => e.name == placeDef.trackThumb))
							Plugin.LogWarning($"Track thumbnail {placeDef.trackThumb} was not found in the assets, default will be used.");
						else
						{
							RegisterAsset<Sprite>($"{modDefId}_track_{placeDef.trackThumb}", modDef.circuitTracks.Find(e => e.name == placeDef.trackThumb).path, typeof(BundledAssetProvider), mapAssets, deps);
							trackThumbId = stageId;
							trackImageIDs.Add(placeDef.trackThumb, stageId);
						}
					}
					else
						trackThumbId = trackImageIDs[placeDef.trackThumb];

					if (!musicIDs.ContainsKey(placeDef.musicFile))
					{
						if (!modDef.musicFiles.Any(e => e.name == placeDef.musicFile))
							Plugin.LogWarning($"Music file {placeDef.musicFile} was not found in the assets, vanilla will be used.");
						else
						{
							RegisterAsset<AudioClip>($"{modDefId}_music_{placeDef.musicFile}", modDef.musicFiles.Find(e => e.name == placeDef.musicFile).path, typeof(BundledAssetProvider), mapAssets, deps);
							musicIDs.Add(placeDef.musicFile, stageId);
						}
					}

					string scenePath = $"Assets/{modDef.bundleName}/Maps/{placeDef.placeKey}/{placeDef.placeKey}.unity";
					RegisterAsset<SceneInstance>(placeDef.placeKey, scenePath, typeof(BundledAssetProvider), mapScenes, sceneDeps);
					RegisterAsset<SceneInstance>(scenePath, scenePath, typeof(BundledAssetProvider), mapScenes, sceneDeps);
					AddressableSceneInjection.ScenePaths.Add(scenePath);

					var scenePathRef = SceneRef.FromPath(scenePath);
					sceneNameToPath.Add(placeDef.placeKey, scenePathRef);

					// TODO Why does non-0 for circuitLayout cause the track to not load? // circuitLayout -> fieldImageToId[stage.CircuitThumbnail], OR fieldImageToId[stage.CircuitThumbnail] + 2??
					AddCustomPlace(SinglePlayData.AllMatchPlace, placeDef.placeKey, modTrackPlaceIDs[placeDef.placeKey], 0, trackThumbId, placeDef.respawnCenter, placeDef.respawnRadius);

					placeDefToBundleID.Add(placeDef, modDefId);
				}

				// Parse GP definitions.
				Plugin.LogDebug($"Parsing GPs...");

				BundleIDtoGPIDs.Add(modDefId, []);
				foreach (var item in modDef.customGPs)
				{
					var gpdef = JsonSerializer.Deserialize<ModDataStructs.CustomGPData>(item, new JsonSerializerOptions() { IncludeFields = true });
					Plugin.LogDebug($"Parsing GP Stages: {gpdef.GPName}");

					ModDataStructs.ModdedMatchData[] stages = gpdef.stages.Concat(gpdef.stagesHard).ToArray();
					foreach (var stage in stages)
					{
						Plugin.LogDebug($"> {stage.placeKey}");

						int trackThumbId = 0;
						if (trackImageIDs.ContainsKey(stage.imageKey)) trackThumbId = trackImageIDs[stage.imageKey];

						if (stage.rules._Type == (GameVariable.MatchType)4 && !CustomMatchData.CustomFields_Battle.Any((e) => e._NameKey == modTrackPlaceIDs[stage.placeKey]))
						{
							Plugin.LogDebug($"> Registering new Battle Stage online.");
							var customFieldData = CustomMatchData.CustomFields_Battle.ToList();
							customFieldData.Add(new()
							{
								_NameKey = modTrackPlaceIDs[stage.placeKey], // ok (-1 is Labo "???")
								_CircuitSpriteNumber = trackThumbId + 1, // There's a missing circuitImage, so we inject it earlier.
								_Land = (VenueData.Landscape)modTrackPlaceIDs[stage.placeKey] - 13, //modTrackLandIDs[ModDataStructs.GetLandByPlaceKey(parsedModDef.landGroups, stage.placeKey)], // Same here. This way we don't need a -1 here, which would set the GP to the wrong Land.
								_Place = (SinglePlayData.MatchPlace)modTrackPlaceIDs[stage.placeKey], // Again.
								_Time = stage.time,
								_Suffix = 0, // Adds a number to the map name (Plains 1, Plains 2...) // TODO, find a way to automate this.
							});
							CustomMatchData.CustomFields_Battle = customFieldData.ToArray();
						}
						// Must be duplicated to avoid pointer magic
						if (stage.rules._Type != (GameVariable.MatchType)4 && !CustomMatchData.CustomFields_Racing.Any((e) => e._NameKey == modTrackPlaceIDs[stage.placeKey]))
						{
							Plugin.LogDebug($"> Registering new B/Racing Stage online.");
							var customFieldData = CustomMatchData.CustomFields_Racing.ToList();
							customFieldData.Add(new()
							{
								_NameKey = modTrackPlaceIDs[stage.placeKey],
								_CircuitSpriteNumber = trackThumbId + 1,
								_Land = (VenueData.Landscape)modTrackPlaceIDs[stage.placeKey] - 13, //modTrackLandIDs[ModDataStructs.GetLandByPlaceKey(parsedModDef.landGroups, stage.placeKey)],
								_Place = (SinglePlayData.MatchPlace)modTrackPlaceIDs[stage.placeKey],
								_Time = stage.time,
								_Suffix = 0,
							});
							CustomMatchData.CustomFields_Racing = customFieldData.ToArray();
						}
					}

					Plugin.LogDebug("Assigned GrandPrix ID: " + GPID);
					gpdef.id = GPID;
					GPDescriptionTranslations.Add(GPID + 1, gpdef.translatedDescription);

					var grandprixDef = ModDataStructs.ParseGP(gpdef, modTrackPlaceIDs);

					GPIDtoBundleName.Add(GPID, modDef.bundleName);
					GPIDtoGPDef.Add(GPID, grandprixDef);
					GPIDtoCustomGPData.Add(GPID, gpdef);
					BundleIDtoGPIDs[modDefId].Add(GPID);
					GPID++;
				}

				BundleIDtoGPIDs[modDefId].Sort();

				Plugin.LogDebug("Looking up Place translations...");

				List<ModDataStructs.NameTranslation> tempPlaceTranslations = [];
				List<string> translatedPlaces = [];
				foreach (var item in modDef.placeNameTranslations)
				{
					var placeNameTranslation = JsonSerializer.Deserialize<ModDataStructs.NameTranslation>(item, new JsonSerializerOptions() { IncludeFields = true });
					if (modTrackPlaceIDs.ContainsKey(placeNameTranslation.key))
					{
						PlaceNameTranslations.Add(modTrackPlaceIDs[placeNameTranslation.key], placeNameTranslation.translatedName);
						Plugin.LogDebug("> " + placeNameTranslation.key);
					}
				}

				pendingLoadModDefs.Add(modDefId, parsedModDef);
				loadedModRecords.Add(new(modDef.bundleName, modDef.bundleVersion));
				Addressables.AddResourceLocator(mapAssets.Cast<IResourceLocator>());
				Addressables.AddResourceLocator(mapScenes.Cast<IResourceLocator>());
				allResourceLocators.Add(mapAssets.Cast<IResourceLocator>());
				allResourceLocators.Add(mapScenes.Cast<IResourceLocator>());
				modDefId++;
			}
			catch (Exception ex)
			{
				Plugin.LogError("Unexpected error while loading mod bundle: " + folder);
				Plugin.LogError(ex);
				continue;
			}
		}

		InjectAssets();

		Plugin.LogInfo($"Loaded {loadedModDefs.Count} circuit bundles.");
		bundlesParsed = true;
		return true;
	}

	public static bool InjectAssets()
	{
		loadedModDefs.Clear();

		// Inject instance data.

		List<GrandprixDef> gpDatas = MatchManager.ins._GrandprixData.grandprixDatas.ToList();
		foreach (var gpdef in GPIDtoGPDef)
			gpDatas.Add(gpdef.Value);
		MatchManager.ins._GrandprixData.grandprixDatas = new Il2CppReferenceArray<GrandprixDef>(gpDatas.ToArray());

		foreach (var scene in sceneNameToPath)
			MatchManager.ins.networkScenes.Add(scene.Key, scene.Value);

		// Load assets.

		var fieldImages = MatchmakingUI.ins.fieldImages.ToList();
		var circuitImages = MatchmakingUI.ins.circuitImages.ToList();
		var circuitSprites = UI_SinglePlay.ins.CircuitSprites.ToList();
		var d_circuitImages = SinglePlayData.AllCircuitsImgData.ToList();
		var bgmDatas = AuMa.ins.Data_BGM.ToList();

		for (int i = 0; i < FIELD_THUMB_ID_OFFSET - 13 + 1; i++)
		{
			fieldImages.Add(null);
		}
		for (int i = 0; i < TRACK_THUMB_ID_OFFSET + 1; i++)
		{
			circuitImages.Add(null);
			circuitSprites.Add(null);
		}
		for (int i = 0; i < D_CIRCUIT_IMAGE_ID_OFFSET + 1; i++)
		{
			d_circuitImages.Add(null);
		}
		for (int i = 0; i < MUSIC_ID_OFFSET + 1; i++)
		{
			bgmDatas.Add(null);
		}

		int totalCustomPlaces = modTrackPlaceIDs.Count - 21;
		for (int i = 0; i < totalCustomPlaces; i++)
		{
			fieldImages.Add(null);
			circuitImages.Add(null);
			circuitSprites.Add(null);
			d_circuitImages.Add(null);
			bgmDatas.Add(null);
		}

		foreach (var item in placeDefToBundleID)
		{
			int modId = item.Value;
			var placeDef = item.Key;

			int placeId = modTrackPlaceIDs[placeDef.placeKey];

			Plugin.LogDebug($"Injecting assets for {placeDef.placeKey}, thumb ID: {placeId}");

			if (placeDef.trackThumb.Length != 0)
			{
				try
				{
					Sprite sprite = Addressables.LoadAssetAsync<Sprite>($"{modId}_track_{placeDef.trackThumb}").WaitForCompletion();
					if (!sprite)
						Plugin.LogError($"Incorrect asset path for Track thumbnail \"{placeDef.trackThumb}\" in mod manifest.");
					else
					{
						circuitImages[placeId] = sprite;
						circuitSprites[placeId] = sprite;
					}
				}
				catch (System.Exception ex)
				{
					Plugin.LogError(ex);
					Sprite sprite = new();
					circuitImages[placeId] = sprite;
					circuitSprites[placeId] = sprite;
				}
			}
			else
			{
				Sprite sprite = new();
				circuitImages[placeId] = sprite;
				circuitSprites[placeId] = sprite;
			}

			if (placeDef.fieldThumb.Length != 0)
			{
				try
				{
					Sprite sprite = Addressables.LoadAssetAsync<Sprite>($"{modId}_thumb_{placeDef.fieldThumb}").WaitForCompletion();
					if (!sprite)
						Plugin.LogError($"Incorrect asset path for Field thumbnail \"{placeDef.fieldThumb}\" in mod manifest.");
					else
						fieldImages[placeId - 14] = sprite;
				}
				catch (System.Exception ex)
				{
					Plugin.LogError(ex);
					Sprite sprite = new();
					fieldImages[placeId - 14] = sprite;
				}
			}
			else
			{
				Sprite sprite = new();
				fieldImages[placeId - 14] = sprite;
			}

			if (placeDef.musicFile.Length != 0)
			{
				try
				{
					AudioClip clip = Addressables.LoadAssetAsync<AudioClip>($"{modId}_music_{placeDef.musicFile}").WaitForCompletion();
					if (!clip)
						Plugin.LogError($"Incorrect asset path for Music file \"{placeDef.musicFile}\" in mod manifest.");
					else
						bgmDatas[placeId] = clip;
				}
				catch (System.Exception ex)
				{
					Plugin.LogError(ex);
				}
			}

			d_circuitImages[placeId] = new()
			{
				offset = placeDef.minimapPositionOffset,
				rot = placeDef.minimapRotationOffset,
				scale = placeDef.minimapScaleOffset
			};
		}

		foreach (var modDef in pendingLoadModDefs)
		{
			loadedModDefs.Add(modDef.Key, modDef.Value);
		}

		MatchmakingUI.ins.fieldImages = new(fieldImages.ToArray());
		UI_SinglePlay.ins.CircuitSprites = new(circuitSprites.ToArray());
		MatchmakingUI.ins.circuitImages = new(circuitImages.ToArray());
		SinglePlayData.AllCircuitsImgData = new(d_circuitImages.ToArray());
		AuMa.ins.Data_BGM = new(bgmDatas.ToArray());

		return true;
	}

	private static bool CheckFolderIntegrity()
	{
		bool flag = true;
		if (!Directory.Exists(Path.Combine(Paths.PluginPath, "ArchHorizonsMod")))
		{
			try { Directory.CreateDirectory(Path.Combine(Paths.PluginPath, "ArchHorizonsMod")); }
			catch (System.Exception ex) { Plugin.LogError(ex); }
			flag = false;
		}
		if (!Directory.Exists(Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "AddonBundles")))
		{
			try { Directory.CreateDirectory(Path.Combine(Paths.PluginPath, "ArchHorizonsMod", "AddonBundles")); }
			catch (System.Exception ex) { Plugin.LogError(ex); }
			flag = false;
		}

		return flag;
	}

	private static bool GatherManifests(string searchPath)
	{
		if (bundlesParsed) return false;
		if (!Directory.Exists(searchPath)) return false;

		if (File.Exists(System.IO.Path.Join(searchPath, "manifest.json")))
			if (Directory.GetFiles(searchPath).Length >= 3)
				allManifestPaths.Add(System.IO.Path.Join(searchPath, "manifest.json"));
			else
				Plugin.LogWarning($"There were not enough files found at bundle path: {searchPath}");

		foreach (var folder in Directory.GetDirectories(searchPath))
			if (GatherManifests(folder) == false)
				return false;

		return true;
	}

	private static void RegisterAsset<T>(string key, string path, Type provider, ResourceLocationMap map, Il2CppReferenceArray<IResourceLocation> deps = null)
	{
		var assetLoc = new ResourceLocationBase(
			key,
			path,
			provider.FullName,
			Il2CppType.Of<T>(),
			deps);

		map.Add(key, assetLoc.Cast<IResourceLocation>());
	}

	private static void AddCustomPlace(object dictionary, string sceneName, int trackNumber, int circuitLayout, int circuitImage, Vector2 respawnCenter, float respawnRadius)
	{
		IntPtr klassPtr = Il2CppClassPointerStore<d_MatchPlace>.NativeClassPtr;
		IntPtr rawObj = IL2CPP.il2cpp_object_new(klassPtr);

		unsafe
		{
			byte* p = (byte*)rawObj;
			// _SceneName, struct offset 0x0 -> absolute 16
			*(int*)(p + 16) = sceneName.Length;
			uint* chars = (uint*)(p + 20);
			for (int i = 0; i < 32; i++)
				chars[i] = i < sceneName.Length ? sceneName[i] : 0u;
			// _CircuitLayoutNumber, 0x84 -> absolute 148
			*(int*)(p + 148) = circuitLayout;
			// _CircuitImgNumber, 0x88 -> absolute 152
			*(int*)(p + 152) = circuitImage;
			// _RespawnCenter, 0x8C -> absolute 156 / 160
			*(float*)(p + 156) = respawnCenter.x;
			*(float*)(p + 160) = respawnCenter.y;
			// _RespawnRadius, 0x94 -> absolute 164
			*(float*)(p + 164) = respawnRadius;
		}

		AddMatchPlaceRaw(dictionary, (SinglePlayData.MatchPlace)trackNumber, rawObj);
	}
	private static void AddCustomPlace(object dictionary, int trackNumber, d_MatchPlace sceneRef)
	{
		var ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)sceneRef);

		AddMatchPlaceRaw(dictionary, (SinglePlayData.MatchPlace)trackNumber, ptr);
	}

	private static unsafe void AddMatchPlaceRaw(object dictionary, SinglePlayData.MatchPlace key, IntPtr valueRawObj)
	{
		IntPtr dictNative = ((Il2CppObjectBase)dictionary).Pointer;
		IntPtr dictKlass = IL2CPP.il2cpp_object_get_class(dictNative);
		IntPtr addMethod = IL2CPP.il2cpp_class_get_method_from_name(dictKlass, "Add", 2);

		int keyVal = (int)key;
		void* valuePtr = (void*)(valueRawObj + 16);

		void*[] args = [&keyVal, valuePtr];
		fixed (void** argsPin = args)
		{
			IntPtr exc = IntPtr.Zero;
			IL2CPP.il2cpp_runtime_invoke(addMethod, dictNative, argsPin, ref exc);
			if (exc != IntPtr.Zero)
				Il2CppException.RaiseExceptionIfNecessary(exc);
		}
	}

	public static void PopulateLocalization()
	{
		Plugin.LogInfo("Registering translations...");
		var strDB = LocalizationSettings.Instance.GetStringDatabase();
		var tableChineseSimplified = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[0]);
		var tableChineseTraditional = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[1]);
		var tableEnglish = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[2]);
		var tableJapanese = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[3]);

		foreach (var desc in GPDescriptionTranslations)
		{
			string id = "spd" + desc.Key;
			Plugin.LogDebug("> GP desc. key: " + id);

			tableChineseSimplified.AddEntry(id, desc.Value.SimplifiedChinese);
			tableChineseTraditional.AddEntry(id, desc.Value.TraditionalChinese);
			tableEnglish.AddEntry(id, desc.Value.English);
			tableJapanese.AddEntry(id, desc.Value.Japanese);
		}
		foreach (var place in PlaceNameTranslations)
		{
			string id = "spm" + place.Key;
			Plugin.LogDebug("> Place key: " + id);

			tableChineseSimplified.AddEntry(id, place.Value.SimplifiedChinese);
			tableChineseTraditional.AddEntry(id, place.Value.TraditionalChinese);
			tableEnglish.AddEntry(id, place.Value.English);
			tableJapanese.AddEntry(id, place.Value.Japanese);
		}
	}
	public static void ClearLocalization()
	{
		var strDB = LocalizationSettings.Instance.GetStringDatabase();
		var tableChineseSimplified = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[0]);
		var tableChineseTraditional = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[1]);
		var tableEnglish = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[2]);
		var tableJapanese = strDB.GetTable("Single", LocalizationSettings.AvailableLocales.Locales[3]);

		foreach (var desc in GPDescriptionTranslations)
		{
			string id = "spd" + desc.Key;
			tableChineseSimplified.RemoveEntry(id);
			tableChineseTraditional.RemoveEntry(id);
			tableEnglish.RemoveEntry(id);
			tableJapanese.RemoveEntry(id);
		}
		foreach (var place in PlaceNameTranslations)
		{
			string id = "spm" + place.Key;
			tableChineseSimplified.RemoveEntry(id);
			tableChineseTraditional.RemoveEntry(id);
			tableEnglish.RemoveEntry(id);
			tableJapanese.RemoveEntry(id);
		}
	}

	public static void UnloadMod()
	{
		ClearLocalization();

		MatchmakingUI.ins.fieldImages = MatchmakingUI.ins.fieldImages.ToList().GetRange(0, 6).ToArray();
		MatchmakingUI.ins.circuitImages = MatchmakingUI.ins.circuitImages.ToList().GetRange(0, 9).ToArray();
		UI_SinglePlay.ins.CircuitSprites = UI_SinglePlay.ins.CircuitSprites.ToList().GetRange(0, 9).ToArray();
		SinglePlayData.AllCircuitsImgData = SinglePlayData.AllCircuitsImgData.ToList().GetRange(0, 11).ToArray();
		AuMa.ins.Data_BGM = AuMa.ins.Data_BGM.ToList().GetRange(0, 15).ToArray();

		MatchManager.ins._GrandprixData.grandprixDatas = MatchManager.ins._GrandprixData.grandprixDatas.ToList().GetRange(0, 52).ToArray();
		CustomMatchData.CustomFields_Battle = CustomMatchData.CustomFields_Battle.ToList().GetRange(0, 8).ToArray();
		CustomMatchData.CustomFields_Racing = CustomMatchData.CustomFields_Racing.ToList().GetRange(0, 11).ToArray();

		Il2CppSystem.Collections.Generic.Dictionary<SinglePlayData.MatchPlace, d_MatchPlace> newPlaces = new(19);
		foreach (var place in SinglePlayData.AllMatchPlace)
			if ((int)place.Key <= 19)
				AddCustomPlace(newPlaces, (int)place.Key, place.Value);
		SinglePlayData.AllMatchPlace = newPlaces;

		string[] vanillaScenes = ["Grass_01", "Grass_02", "Canyon_01", "Cyber_01", "Sky_01", "Sea_01", "Cyber_02", "Canyon_02", "Sea_02", "Moon_01", "Labo"];
		Il2CppSystem.Collections.Generic.Dictionary<string, SceneRef> newScenes = new(11);
		foreach (var scene in MatchManager.ins.networkScenes)
			if (vanillaScenes.Contains(scene.Key))
				newScenes.Add(scene.Key, scene.Value);

		MatchManager.ins.networkScenes = newScenes;

		foreach (var ilocator in allResourceLocators) Addressables.RemoveResourceLocator(ilocator);

		pendingLoadModDefs.Clear();
		loadedModDefs.Clear();
		pendingLoadedModRecords.Clear();
		loadedModRecords.Clear();
		GPIDtoBundleName.Clear();
		BundleIDtoGPIDs.Clear();
		GPIDtoGPDef.Clear();
		GPIDtoCustomGPData.Clear();
		placeDefToBundleID.Clear();
		sceneNameToPath.Clear();
		GPDescriptionTranslations.Clear();
		PlaceNameTranslations.Clear();
		allManifestPaths.Clear();

		Dictionary<string, int> temp = [];
		int i = 0;
		foreach (var item in modTrackPlaceIDs)
		{
			if (i >= 21) { modTrackPlaceIDs = new(temp); temp.Clear(); i = 0; break; }
			temp.Add(item.Key, item.Value);
			i++;
		}
		foreach (var item in modTrackLandIDs)
		{
			if (i >= 8) { modTrackLandIDs = new(temp); temp.Clear(); i = 0; break; }
			temp.Add(item.Key, item.Value);
			i++;
		}
		foreach (var item in fieldImageIDs)
		{
			if (i >= 7) { fieldImageIDs = new(temp); temp.Clear(); i = 0; break; }
			temp.Add(item.Key, item.Value);
			i++;
		}
		foreach (var item in trackImageIDs)
		{
			if (i >= 10) { trackImageIDs = new(temp); temp.Clear(); i = 0; break; }
			temp.Add(item.Key, item.Value);
			i++;
		}
		foreach (var item in musicIDs)
		{
			if (i >= 13) { musicIDs = new(temp); temp.Clear(); i = 0; break; }
			temp.Add(item.Key, item.Value);
			i++;
		}

		bundlesParsed = false;
	}
}

internal static class AddressableSceneInjection
{
	internal static readonly HashSet<string> ScenePaths = new();

	[HarmonyPatch(typeof(NetworkSceneManagerDefault), nameof(NetworkSceneManagerDefault.TryGetAddressableScenes))]
	[HarmonyPostfix]
	private static void TryGetAddressableScenes(ref bool __result, ref Il2CppStringArray addressableScenes)
	{
		if (ScenePaths.Count == 0) return;

		var merged = new List<string>();
		if (__result && addressableScenes != null)
			foreach (var s in addressableScenes) merged.Add(s);
		foreach (var p in ScenePaths)
			if (!merged.Contains(p)) merged.Add(p);

		addressableScenes = new Il2CppStringArray(merged.ToArray());
		__result = true;
	}
}