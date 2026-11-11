using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(Spawner))]
internal class Spawner_SpawnAircraft_Patch_FastBomberOffset
{
	[HarmonyPrefix]
	[HarmonyPatch(nameof(Spawner.SpawnAircraft))]
	private static void SpawnAircraft_Prefix(GameObject prefab, ref GlobalPosition globalPosition, Quaternion rotation, Hangar spawningHangar)
	{
		Aircraft component = prefab.GetComponent<Aircraft>();
		if (component != null)
		{
			bool fastBomber = component.definition?.jsonKey == "FastBomber1";
			bool superCarrier = spawningHangar?.attachedUnit?.definition?.jsonKey == "P_SuperCarrier1";
			if (fastBomber & superCarrier)
			{
				Vector3 back = rotation * Vector3.back * 2.75f;
				Vector3 globalBack = globalPosition.AsVector3() + back;
				globalPosition = new GlobalPosition(globalBack.x, globalBack.y, globalBack.z);
			}
		}
	}
}
