using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;


[HarmonyPatch(typeof(Aircraft))]

internal class AircraftPatches
{
	private static WeaponMount cachedTailhookMount;

	[HarmonyPatch(nameof(Aircraft.SpawnedInPosition))]
	[HarmonyPostfix]
	private static void Postfix(Aircraft __instance)
	{
		if (__instance == null || __instance.definition == null || __instance.NetworkspawningHangar?.attachedUnit?.definition == null)
		{
			return;
		}
		if (!(__instance.definition.jsonKey == "FastBomber1" && __instance.NetworkspawningHangar.attachedUnit.definition.jsonKey == "P_SuperCarrier1"))
		{
			return;
		}
		if (cachedTailhookMount == null)
		{
			cachedTailhookMount = Resources.FindObjectsOfTypeAll<WeaponMount>().FirstOrDefault((WeaponMount mount) => mount.jsonKey == "TailHook_Multirole1");
		}
		if (cachedTailhookMount != null && cachedTailhookMount.prefab != null)
		{
			GameObject gameObject = Object.Instantiate(cachedTailhookMount.prefab);
			gameObject.transform.SetParent(__instance.transform);
			gameObject.transform.localPosition = new Vector3(0f, -1.15f, -7.7f);
			gameObject.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
		}
	}
}
