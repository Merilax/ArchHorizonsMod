using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ArchHorizonsMod;

public class ModDataStructs
{
	public class ImportedModDefinition
	{
		public string bundleName = "";
		public string bundleVersion = "";
		public List<string> placeNameTranslations = [];
		public List<string> placeDefs = [];
		public List<string> customGPs = [];
		public List<AssetPaths> circuitThumbs = [];
		public List<AssetPaths> circuitTracks = [];
		public List<AssetPaths> musicFiles = [];
	}

	public class ModDefinition
	{
		public string bundleName = "";
		public string bundleVersion = "";
		public List<NameTranslation> placeNameTranslations = [];
		public List<CustomGPData> customGPs = [];
		public List<PlaceDef> placeDefs = [];
		public List<AssetPaths> circuitThumbs = [];
		public List<AssetPaths> circuitTracks = [];
		public List<AssetPaths> musicFiles = [];
	}

	public class CustomGPData
	{
		public string GPName;
		public int id = 0;
		public int difficulty;
		// public float _PrizeMultiplier;
		public string[] enemyCodes;
		public float[] enemyLevels;
		public float[] enemyLevelsHard;
		public ModdedMatchData[] stages;
		public ModdedMatchData[] stagesHard;
		public string forceMachineKey;
		public TranslationTable translatedDescription;
		// public GrandprixDef GPDef = null;
	}

	public class ModdedMatchData
	{
		public CustomMatchData.d_Rules rules;
		public VenueData.Energy energy;
		public VenueData.Grav gravity;
		public VenueData.Temperature temperature;
		public VenueData.Time time;
		public VenueData.VenueLayout layoutType;
		public string placeKey;
		public string imageKey;
	}

	public class PlaceDef
	{
		public string placeKey;
		public string trackThumb;
		public string fieldThumb;
		public string musicFile;
		public Vector2 respawnCenter = new(0, 0);
		public float respawnRadius = 0;
		public Vector2 minimapPositionOffset = new(0, 0);
		public float minimapRotationOffset = 0;
		public float minimapScaleOffset = 0;
	}

	public class AssetPaths
	{
		public string name, path;
	}
	public class NameTranslation
	{
		public string key;
		public TranslationTable translatedName;
	}
	public class TranslationTable
	{
		public string English, Japanese, SimplifiedChinese, TraditionalChinese;
	}

	public static GrandprixDef ParseGP(CustomGPData gp, Dictionary<string, int> modTrackPlaceToId)
	{
		List<CustomMatchData.MatchData> stages = [];
		List<CustomMatchData.MatchData> stagesHard = [];

		foreach (var item in gp.stages)
		{
			// string landKey = GetLandByPlaceKey(landPlaces, item.placeKey);
			stages.Add(ParseStage(item, modTrackPlaceToId[item.placeKey] - 13, modTrackPlaceToId[item.placeKey])); // modTrackLandToId[landKey]
		}
		foreach (var item in gp.stagesHard)
		{
			// string landKey = GetLandByPlaceKey(landPlaces, item.placeKey);
			stagesHard.Add(ParseStage(item, modTrackPlaceToId[item.placeKey] - 13, modTrackPlaceToId[item.placeKey])); // modTrackLandToId[landKey]
		}

		GrandprixDef gpdef = ScriptableObject.CreateInstance<GrandprixDef>();
		gpdef.name = $"ArchGP_{gp.GPName}";
		gpdef._Name = gp.GPName;
		gpdef._Difficulty = gp.difficulty;
		gpdef._EnemyCodes = gp.enemyCodes;
		gpdef._EnemyLevels = gp.enemyLevels;
		gpdef._EnemyLevels_Hard = gp.enemyLevelsHard;
		gpdef._ID = gp.id;
		gpdef._PrizeMultiplier = 1; // gp._PrizeMultiplier;
			gpdef._ForceMachineKey = gp.forceMachineKey;
		// gpdef._ScoreAttackTargets = gp._ScoreAttackTargets;
		gpdef._TutorialDialogType = GrandprixDef.TutorialDialogType.None;
		gpdef._Stages = stages.ToArray();
		gpdef._Stages_Hard = stagesHard.ToArray();

		return gpdef;
	}

	public static CustomMatchData.MatchData ParseStage(ModdedMatchData data, int land, int place)
	{
		CustomMatchData.MatchData stage = new()
		{
			_Energy = data.energy,
			_Grav = data.gravity,
			_IsSet = true,
			_Layout = data.layoutType,
			_Rules = data.rules,
			_Temp = data.temperature,
			_Time = data.time,
			_Land = (VenueData.Landscape)land,
			_Place = (SinglePlayData.MatchPlace)place,
		};

		return stage;
	}
}