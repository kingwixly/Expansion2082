using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(FireControl))]
internal static class FireControl_StrategicTargetCheck_ShipSpeedPatch
{
	[HarmonyPatch(nameof(FireControl.StrategicTargetCheck))]
	private static bool Prefix(FireControl __instance, ref UniTask __result)
	{
		__result = StrategicTargetCheckPatched(__instance);
		return false;
	}

	private static async UniTask StrategicTargetCheckPatched(FireControl fireControl)
	{
		CancellationToken cancel = fireControl.destroyCancellationToken;
		List<Turret> list = fireControl.turrets;
		Weapon weapon = list[0].GetWeapon();
		await UniTask.Delay(Random.Range(5000, 10000), cancellationToken: cancel);
		while (!cancel.IsCancellationRequested)
		{
			Unit unit = fireControl.attachedUnit;
			if (unit.speed < 1f || unit is Ship)
			{
				if (weapon.ammo > 0 && NetworkSceneSingleton<MissionManager>.i.currentEscalation > NetworkSceneSingleton<MissionManager>.i.strategicThreshold && !fireControl.planningSalvo)
				{
					fireControl.HQTargetAssessment();
				}
			}
			await UniTask.Delay(10000, cancellationToken: cancel);
		}
	}
}
