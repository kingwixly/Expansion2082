using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch]

internal static class AIHoldPatch
{
	static AccessTools.FieldRef<ShipAI, Ship> _ship = AccessTools.FieldRefAccess<ShipAI, Ship>("ship");
	static AccessTools.FieldRef<ShipAI, ShipInputs> _inputs = AccessTools.FieldRefAccess<ShipAI, ShipInputs>("inputs");
	static AccessTools.FieldRef<ShipAI, bool> _commanded = AccessTools.FieldRefAccess<ShipAI, bool>("commandedDestination");

	static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(typeof(FastShipAI), "Steer");

	static void Postfix(ShipAI __instance)
	{
		if (!Plugin.AiMoveThingy.Value) return;
		Ship ship = _ship(__instance);
		if (ship == null || ship.rb == null) return;
		if (Plugin.GevOnly.Value && ship.GetComponentInChildren<GroundEffectPart>() == null) return;
		bool holding = !_commanded(__instance) && (ship.holdPosition || __instance.state == ShipAI.ShipAIState.holding);
		if (!holding) return;
		ShipInputs inputs = _inputs(__instance);
		if (inputs == null) return;
		inputs.throttle = Mathf.Clamp(Vector3.Dot(ship.rb.velocity * 0.1f, -ship.transform.forward), -1f, 1f);
		inputs.steering = 0f;
	}
}

[HarmonyPatch(typeof(Unit), "InitializeUnit")]

internal static class BoatRainPatch
{
	static void Postfix(Unit __instance)
	{
		if (!(__instance is Ship ship) || ship.definition == null) return;
		if (Array.IndexOf(Plugin.BoatRain.Value.Split(','), ship.definition.jsonKey) < 0) return;
		if (ship.startPosition.ToLocalPosition().y - Datum.LocalSeaY < 8f) return;
		if (ship.GetComponent<DontDie>() == null) ship.gameObject.AddComponent<DontDie>();
	}
}

[HarmonyPatch(typeof(Parachute), "CheckRadarAlt")]

internal static class ChuteHeightPatch
{
	static readonly AccessTools.FieldRef<Parachute, Unit> _unit = AccessTools.FieldRefAccess<Parachute, Unit>("attachedUnit");
	static readonly AccessTools.FieldRef<Parachute, float> _alt = AccessTools.FieldRefAccess<Parachute, float>("radarAlt");

	static void Postfix(Parachute __instance)
	{
		if (!(_unit(__instance) is Ship ship) || ship.definition == null) return;
		Vector3 p = ship.transform.position;
		float off = ship.definition.spawnOffset.y;
		float a = p.y - Datum.LocalSeaY - off;
		if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, Mathf.Max(a, 0f) + off + 1f, (int)PhysicsLayers.StaticsMask)) a = Mathf.Min(a, hit.distance - off);
		_alt(__instance) = Mathf.Max(a, 0f);
	}
}

[HarmonyPatch(typeof(Ship), "CheckShipBuoyancy")]

internal static class DontDiePatch
{
	static bool Prefix(Ship __instance) => __instance.GetComponent<DontDie>() == null;
}

[HarmonyPatch(typeof(Unit), "InitializeUnit")]

internal static class SweatPatch
{
	static void Postfix(Unit __instance)
	{
		if (!Plugin.Sweat.Value || GameManager.IsHeadless || !(__instance is Ship) || __instance.GetComponent<Sweaty>() != null) return;
		__instance.gameObject.AddComponent<Sweaty>();
	}
}

[HarmonyPatch(typeof(Unit), "InitializeUnit")]

internal static class BorrowPatch
{
	static readonly AccessTools.FieldRef<Missile, WeaponInfo> _info = AccessTools.FieldRefAccess<Missile, WeaponInfo>("info");
	static readonly AccessTools.FieldRef<MissileLauncher, float> _gap = AccessTools.FieldRefAccess<MissileLauncher, float>("fireInterval");
	static readonly AccessTools.FieldRef<Weapon, float> _last = AccessTools.FieldRefAccess<Weapon, float>("lastFired");

	static void Prefix(Unit __instance)
	{
		if (!(__instance is Ship) || Encyclopedia.Lookup == null) return;
		foreach (MissileLauncher ml in __instance.GetComponentsInChildren<MissileLauncher>(true))
		{
			string n = ml.transform.parent != null ? ml.transform.parent.name : "";
			float gap = n.StartsWith("VLS_HASM600") ? Plugin.ChillHasm.Value : n.StartsWith("VLS_TBM3") ? Plugin.ChillTbm.Value : 0f;
			if (gap > 0f) { _gap(ml) = gap; _last(ml) = -gap; }
			string key = n.StartsWith("VLS_HASM600") ? Plugin.Hasm.Value : n.StartsWith("VLS_R6") ? Plugin.R6.Value : null;
			if (key == null || !Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition d) || !(d is MissileDefinition md) || md.unitPrefab == null) continue;
			Missile m = md.unitPrefab.GetComponent<Missile>();
			WeaponInfo wi = m != null ? _info(m) : null;
			if (wi == null) continue;
			ml.missile = md;
			ml.info = wi;
		}
	}
}

[HarmonyPatch(typeof(CombatAI), "AnalyzeTarget")]

internal static class NoClimbersPatch
{
	static string _raw;
	static string[] _list = new string[0];

	static void Postfix(WeaponStation weaponStation, TrackingInfo trackingInfo, ref OpportunityThreat __result)
	{
		WeaponInfo wi = weaponStation?.WeaponInfo;
		if (wi == null || trackingInfo == null || __result.opportunity <= 0f) return;
		if (!ReferenceEquals(_raw, Plugin.NoClimbers.Value)) { _raw = Plugin.NoClimbers.Value; _list = _raw.Split(','); }
		if (Array.IndexOf(_list, wi.shortName) < 0) return;
		if (trackingInfo.TryGetUnit(out Unit u) && u is Missile m && m.rb != null && m.rb.velocity.y > Plugin.ClimbSpeed.Value) __result = new OpportunityThreat(0f, 0f);
	}
}

[HarmonyPatch(typeof(FireControl), "TargetHasInboundMissiles")]

internal static class MindYourOwnPatch
{
	static readonly AccessTools.FieldRef<FireControl, List<Missile>> _flying = AccessTools.FieldRefAccess<FireControl, List<Missile>>("currentMissiles");
	static readonly AccessTools.FieldRef<FireControl, List<WeaponStation>> _mine = AccessTools.FieldRefAccess<FireControl, List<WeaponStation>>("subscribedWeaponStations");

	static void Postfix(FireControl __instance, Unit target, ref bool __result)
	{
		if (!__result || !Plugin.MindYourOwn.Value || target == null) return;
		__result = false;
		foreach (Missile m in _flying(__instance))
		{
			if (m == null || m.targetID != target.persistentID) continue;
			foreach (WeaponStation ws in _mine(__instance))
				foreach (Weapon w in ws.Weapons)
					if (w is MissileLauncher ml && ml.missile == m.definition) { __result = true; return; }
		}
	}
}

[HarmonyPatch(typeof(Missile), "TargetIDChanged")]

internal static class ShellsArentMissilesPatch
{
	static void Postfix(Missile __instance, PersistentID oldValue, PersistentID newValue)
	{
		if (!Plugin.ShellsArentMissiles.Value || __instance.NetworkHQ == null) return;
		WeaponInfo wi = __instance.GetWeaponInfo();
		if (wi == null || !wi.gun) return;
		if (oldValue.IsValid && __instance.NetworkHQ.trackingDatabase.TryGetValue(oldValue, out TrackingInfo a)) a.missileAttacks++;
		if (newValue.IsValid && UnitRegistry.TryGetUnit(newValue, out Unit _) && __instance.NetworkHQ.trackingDatabase.TryGetValue(newValue, out TrackingInfo b)) b.missileAttacks--;
	}
}
