using HarmonyLib;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(RadialMenuAction), "TriggerAction")]

internal static class CatapultRadialPatch
{
	static readonly AccessTools.FieldRef<RadialMenuAction, RadialMenuAction.ActionType> _type = AccessTools.FieldRefAccess<RadialMenuAction, RadialMenuAction.ActionType>("actionType");

	static void Prefix(RadialMenuAction __instance)
	{
		if (_type(__instance) == RadialMenuAction.ActionType.Gear) CatapultGear.GearPressed();
	}
}

[HarmonyPatch(typeof(Aircraft), "SetGear", new[] { typeof(bool) })]

internal static class CatapultGearLockPatch
{
	static bool Prefix(Aircraft __instance, bool deployed) => deployed || !GameManager.IsLocalAircraft(__instance) || !CatapultGear.Holds(__instance);
}
