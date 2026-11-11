using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(ConstantSpeedProp.PropBlade), nameof(ConstantSpeedProp.PropBlade.CheckCollision))]
internal static class PropBladeTriggerPatch
{
	private static bool Prefix(ConstantSpeedProp.PropBlade __instance, ref bool __result, ref float strikeLength, GameObject fragmentPrefab, Vector3 tipVelocity)
	{
		strikeLength = 0f;
		if (Physics.Linecast(__instance.transform.position, __instance.liftTransform.position, out RaycastHit hitInfo, ~(int)PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.Ignore))
		{
			__instance.ApplyDamage(hitInfo.distance, out strikeLength, hitInfo.point, hitInfo.normal, fragmentPrefab, tipVelocity);
		}
		__result = strikeLength > 0f;
		return false;
	}
}

[HarmonyPatch(typeof(ConstantSpeedProp), "ConstantSpeedProp_OnPropStrike")]
internal static class CatapultPropStrikePatch
{
	private static bool Prefix(ConstantSpeedProp __instance)
	{
		return !CatapultGear.Attached.Contains(__instance.aircraft);
	}
}

[HarmonyPatch(typeof(PropFan), "PropFan_OnPropStrike")]
internal static class CatapultPropFanStrikePatch
{
	private static bool Prefix(PropFan __instance)
	{
		return !CatapultGear.Attached.Contains(__instance.aircraft);
	}
}
