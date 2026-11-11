using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(UnitStorage))]
internal static class UnitStoragePatches
{
	[HarmonyPatch(nameof(UnitStorage.Awake))]
	[HarmonyPostfix]
	private static void Awake_Postfix(UnitStorage __instance)
	{
		if (__instance.deployableTypes is { } list && list.Any(def => def?.jsonKey == "LandingCraft1"))
		{
			UnitDefinition unitDefinition = Resources.FindObjectsOfTypeAll<ShipDefinition>().FirstOrDefault((ShipDefinition ship) => ship?.jsonKey == "P_DroneBoat1");
			if (unitDefinition != null)
			{
				list.Add(unitDefinition);
			}
		}
	}
}

[HarmonyPatch(typeof(Ship), nameof(Ship.Launch))]
internal static class NektonLaunchPatch
{
	private static void Prefix(Ship __instance)
	{
		if (__instance.definition == null || __instance.definition.jsonKey != "P_DroneBoat1" || !__instance.LocalSim || __instance.rb == null)
		{
			return;
		}

		Vector3 forward = Vector3.ProjectOnPlane(__instance.transform.forward, Vector3.up).normalized;
		if (forward == Vector3.zero)
		{
			forward = Vector3.forward;
		}

		Vector3 position = __instance.transform.position + forward * 20f;
		position.y -= Datum.WaterPlane().GetDistanceToPoint(position);
		Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
		__instance.transform.SetPositionAndRotation(position, rotation);
		__instance.rb.position = position;
		__instance.rb.rotation = rotation;
		__instance.rb.angularVelocity = Vector3.zero;
	}
}
