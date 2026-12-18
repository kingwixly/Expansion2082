using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

[HarmonyPatch(typeof(EncyclopediaBrowser), "SpawnUnit")]
internal static class KairosEncyclopediaPatch
{
	private static void Postfix(EncyclopediaBrowser __instance)
	{
		Unit unit = __instance.spawnedUnit;
		if (unit == null || unit.definition == null || unit.definition.jsonKey != "P_Ekranoplan1")
		{
			return;
		}

		Vector3 position = unit.transform.position + unit.transform.right * 20f;
		unit.transform.position = position;
		if (unit.rb != null)
		{
			unit.rb.position = position;
			unit.rb.MovePosition(position);
			unit.rb.linearVelocity = Vector3.zero;
			unit.rb.angularVelocity = Vector3.zero;
		}
	}
}

[HarmonyPatch(typeof(EncyclopediaBrowser), "UpdateWeaponDisplay")]
internal static class WeaponDisplaySlotsPatch
{
	private static void Prefix(EncyclopediaBrowser __instance, Unit unit)
	{
		EncyclopediaBrowser.WeaponStationDisplay[] displays = __instance.weaponStationDisplays;
		if (unit == null || displays == null || displays.Length == 0)
		{
			return;
		}

		int needed = unit.weaponStations.Select((WeaponStation ws) => ws.WeaponInfo).Distinct().Count();
		if (needed <= displays.Length)
		{
			return;
		}

		List<EncyclopediaBrowser.WeaponStationDisplay> list = new List<EncyclopediaBrowser.WeaponStationDisplay>(displays);
		EncyclopediaBrowser.WeaponStationDisplay template = displays[displays.Length - 1];
		while (list.Count < needed)
		{
			GameObject panel = Object.Instantiate(template.panel, template.panel.transform.parent);
			list.Add(new EncyclopediaBrowser.WeaponStationDisplay
			{
				panel = panel,
				nameText = Match(template.panel.transform, panel.transform, template.nameText),
				ammoText = Match(template.panel.transform, panel.transform, template.ammoText)
			});
		}
		__instance.weaponStationDisplays = list.ToArray();
	}

	private static TMP_Text Match(Transform source, Transform clone, TMP_Text text)
	{
		if (text == null || !text.transform.IsChildOf(source))
		{
			return text;
		}

		List<int> path = new List<int>();
		for (Transform t = text.transform; t != source; t = t.parent)
		{
			path.Insert(0, t.GetSiblingIndex());
		}
		Transform result = clone;
		foreach (int index in path)
		{
			result = result.GetChild(index);
		}
		return result.GetComponent<TMP_Text>();
	}
}
