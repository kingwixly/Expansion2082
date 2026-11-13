using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(CombatAI), "AnalyzeTarget")]

internal static class SkimmerSpeedPatch
{
	static readonly Dictionary<Unit, bool> _gev = new Dictionary<Unit, bool>();
	static Unit _unit;
	static float _speed;

	static void Prefix(WeaponStation weaponStation, TrackingInfo trackingInfo)
	{
		_unit = null;
		if (weaponStation?.WeaponInfo == null || trackingInfo == null || !trackingInfo.TryGetUnit(out Unit u) || !(u is Ship)) return;
		if (_gev.Count > 256) _gev.Clear();
		if (!_gev.TryGetValue(u, out bool gev)) _gev[u] = gev = u.GetComponent<GroundEffectPart>() != null;
		float max = weaponStation.WeaponInfo.targetRequirements.maxSpeed;
		if (!gev || u.speed <= max) return;
		_unit = u;
		_speed = u.speed;
		u.speed = max;
	}

	static void Finalizer()
	{
		if (_unit != null) _unit.speed = _speed;
		_unit = null;
	}
}

[HarmonyPatch(typeof(Missile), "Detonate", new[] { typeof(Vector3), typeof(bool), typeof(bool) })]

internal static class LaunchGracePatch
{
	static bool Prefix(Missile __instance, bool hitArmor, bool hitTerrain)
	{
		if (hitArmor || hitTerrain || __instance.timeSinceSpawn > 2f || !(__instance.owner is Ship ship) || __instance.transform.position.y < Datum.LocalSeaY) return true;
		return ship.GetComponent<GroundEffectPart>() == null || (ship.transform.position - __instance.transform.position).sqrMagnitude > 14400f;
	}
}

[HarmonyPatch(typeof(Ship), "CheckShipBuoyancy")]

internal static class SplitKillPatch
{
	static void Postfix(Ship __instance)
	{
		if (__instance.disabled || __instance.criticalParts.Count == 0 || __instance.GetComponent<GroundEffectPart>() == null || __instance.GetComponent<DontDie>() != null) return;
		int n = 0;
		foreach (ShipPart p in __instance.criticalParts) if (p != null && p.IsCriticallyDamaged()) n++;
		if (n < __instance.criticalRatio * __instance.criticalParts.Count) return;
		__instance.Networkdisabled = true;
		__instance.ReportKilled();
	}
}
