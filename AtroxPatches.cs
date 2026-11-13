using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(WeaponStation), "Fire", new[] { typeof(Unit), typeof(Unit) })]

internal static class OneShotPerMissilePatch
{
	static readonly Dictionary<Unit, float> _last = new Dictionary<Unit, float>();

	static bool Prefix(WeaponStation __instance, Unit owner, Unit target)
	{
		if (!Plugin.OneShotPerMissile.Value || !(owner is Ship) || !(target is Missile) || __instance.WeaponInfo == null || !__instance.WeaponInfo.missile || __instance.WeaponInfo.gun) return true;
		if (_last.TryGetValue(target, out float t) && Time.time - t < 3f) return false;
		if (owner.NetworkHQ != null && owner.NetworkHQ.trackingDatabase.TryGetValue(target.persistentID, out TrackingInfo info) && info.missileAttacks > 0) return false;
		if (_last.Count > 128) _last.Clear();
		_last[target] = Time.time;
		return true;
	}
}

[HarmonyPatch(typeof(Hangar), "TrySpawnAircraft")]

internal static class NoRunwayPlanesPatch
{
	static readonly Dictionary<AircraftDefinition, bool> _plane = new Dictionary<AircraftDefinition, bool>();

	static bool Prefix(Hangar __instance, Player player, AircraftDefinition definition, ref Airbase.TrySpawnResult __result)
	{
		if (player != null || definition == null || definition.unitPrefab == null || !(__instance.attachedUnit is Ship) || __instance.parentAirbase == null || (__instance.parentAirbase.runways != null && __instance.parentAirbase.runways.Length > 0)) return true;
		if (!_plane.TryGetValue(definition, out bool plane))
		{
			Pilot pilot = definition.unitPrefab.GetComponentInChildren<Pilot>(true);
			_plane[definition] = plane = pilot != null && pilot.pilotType == Pilot.PilotType.Plane;
		}
		if (!plane) return true;
		__result = default;
		return false;
	}
}
