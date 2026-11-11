using HarmonyLib;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(Airbase.Runway))]
public static class RunwayPatches
{
	[HarmonyPatch(nameof(Airbase.Runway.OtherAircraftUsingRunway))]
	[HarmonyPrefix]
	private static bool OtherAircraftUsingRunway_Prefix(Airbase.Runway __instance, ref bool __result)
	{
		__instance.airbase.TryGetAttachedUnit(out var attachedUnit);
		if (attachedUnit?.definition?.jsonKey == "P_SuperCarrier1")
		{
			__result = false;
			return false;
		}
		return true;
	}

	[HarmonyPatch(nameof(Airbase.Runway.AircraftApproachingRunway))]
	[HarmonyPrefix]
	private static bool AircraftApproachingRunway_Prefix(Airbase.Runway __instance, Aircraft aircraft, float distance, ref bool __result)
	{
		__instance.airbase.TryGetAttachedUnit(out var attachedUnit);
		if (attachedUnit?.definition?.jsonKey == "P_SuperCarrier1")
		{
			__result = false;
			return false;
		}
		return true;
	}
}
