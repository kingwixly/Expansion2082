using HarmonyLib;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(WeaponManager))]
internal class WeaponManagerPatches
{
	[HarmonyPrefix]
	[HarmonyPatch(nameof(WeaponManager.HasTailHook))]
	private static bool Prefix(WeaponManager __instance, ref bool __result)
	{
		Aircraft aircraft = __instance.aircraft;
		if (aircraft == null)
		{
			return true;
		}
		bool fastBomber = aircraft.definition?.jsonKey == "FastBomber1";
		bool superCarrier = aircraft.NetworkspawningHangar?.attachedUnit?.definition?.jsonKey == "P_SuperCarrier1";
		if (fastBomber & superCarrier)
		{
			__result = true;
			return false;
		}
		return true;
	}
}
