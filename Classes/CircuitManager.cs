using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ArchHorizonsMod;

public class CircuitPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(UI_Minimap), nameof(UI_Minimap.SetCircuitImage))]
    public static void UI_Minimap_SetCircuitImage(ref int n)
    {
        if (UI_SinglePlay.ins.CircuitSprites.Count < n || SinglePlayData.AllCircuitsImgData.Count < n)
        {
            Plugin.LogWarning($"Attempted to load minimap image with index {n}, which is out of bounds. Defaulting to none.");
            n = -1;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CircuitManager), nameof(CircuitManager.EnableBattleOnlyGOs))]
    [HarmonyPatch(typeof(CircuitManager), nameof(CircuitManager.EnableRacingOnlyGOs))]
    public static void EnableBattleOnlyGOs(CircuitManager __instance)
    {
        if (__instance.battleOnlys.Any(e => e == null))
        {
            Plugin.LogWarning("Found null objects in the stage's <CircuitManager.battleOnlys> or <CircuitManager.racingOnlys>. This is harmful and must be removed.");
            List<GameObject> GOs = [];
            foreach (var item in __instance.battleOnlys)
                if (item != null) GOs.Add(item);
            __instance.battleOnlys = GOs.ToArray();
        }
        if (__instance.racingOnlys.Any(e => e == null))
        {
            Plugin.LogWarning("Found empty slots in the stage's <CircuitManager.battleOnlys> or <CircuitManager.racingOnlys>. This is harmful and must be removed.");
            List<GameObject> GOs = [];
            foreach (var item in __instance.racingOnlys)
                if (item != null) GOs.Add(item);
            __instance.racingOnlys = GOs.ToArray();
        }
    }
}