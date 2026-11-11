using HarmonyLib;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(DuctedThrustSystem), "Swivel")]
internal static class CatapultNozzlePatch
{
	private static void Prefix(DuctedThrustSystem __instance)
	{
		if (CatapultGear.Attached.Contains(__instance.aircraft))
		{
			__instance.inputs.customAxis1 = 1f;
			__instance.angle = 0f;
		}
	}
}
