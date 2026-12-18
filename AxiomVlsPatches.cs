using System;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1.Patches;

internal static class AxiomVlsState
{
	internal const string AxiomJsonKey = "HASM-600";

	internal static bool IsAircraftLaunchedAxiom(Missile missile)
	{
		if (missile == null || !(missile.owner is Aircraft) || missile.definition == null)
		{
			return false;
		}

		return string.Equals(missile.definition.jsonKey, AxiomJsonKey, StringComparison.OrdinalIgnoreCase);
	}
}

[HarmonyPatch(typeof(VLSBooster), "VLSBooster_OnInitialize")]
internal static class AxiomVlsInitializePatch
{
	private static bool Prefix(Missile ___missile)
	{
		if (!AxiomVlsState.IsAircraftLaunchedAxiom(___missile))
		{
			return true;
		}

		___missile.boosterIsAttached = true;
		Plugin.Logger.LogInfo("Kept VLS booster for an aircraft-launched Axiom.");
		return false;
	}
}

[HarmonyPatch(typeof(VLSBooster), "Burnout")]
internal static class AxiomVlsBurnoutPatch
{
	private static bool Prefix(VLSBooster __instance, Missile ___missile)
	{
		if (!AxiomVlsState.IsAircraftLaunchedAxiom(___missile))
		{
			return true;
		}

		try
		{
			ParticleSystem[] particleSystems = Traverse.Create(__instance).Field("particleSystems").GetValue<ParticleSystem[]>();
			if (particleSystems != null)
			{
				foreach (ParticleSystem particleSystem in particleSystems)
				{
					if (particleSystem != null)
					{
						particleSystem.Stop();
					}
				}
			}

			AudioSource[] audioSources = Traverse.Create(__instance).Field("audioSources").GetValue<AudioSource[]>();
			if (audioSources != null)
			{
				foreach (AudioSource audioSource in audioSources)
				{
					if (audioSource != null && audioSource.loop)
					{
						audioSource.Stop();
					}
				}
			}

			Light[] lights = Traverse.Create(__instance).Field("lights").GetValue<Light[]>();
			if (lights != null)
			{
				foreach (Light light in lights)
				{
					if (light != null)
					{
						light.enabled = false;
					}
				}
			}

			Traverse.Create(__instance).Field("separated").SetValue(true);
			___missile.boosterIsAttached = false;
			__instance.transform.SetParent(null, true);

			Rigidbody boosterBody = __instance.GetComponent<Rigidbody>();
			if (boosterBody == null)
			{
				boosterBody = __instance.gameObject.AddComponent<Rigidbody>();
			}

			boosterBody.mass = Traverse.Create(__instance).Field("dryMass").GetValue<float>();
			boosterBody.linearDamping = 0.1f;
			boosterBody.angularDamping = 0.01f;
			boosterBody.isKinematic = false;
			boosterBody.interpolation = RigidbodyInterpolation.Interpolate;
			boosterBody.linearVelocity = ___missile.rb == null || ___missile.rb.isKinematic ? Vector3.zero : ___missile.rb.linearVelocity;
			Traverse.Create(__instance).Field("rb").SetValue(boosterBody);

			UnityEngine.Object.Destroy(__instance.gameObject, 10f);
			Plugin.Logger.LogInfo("Separated VLS booster for an aircraft-launched Axiom.");
			return false;
		}
		catch (Exception exception)
		{
			Plugin.Logger.LogError("Axiom VLS burnout fallback failed: " + exception);
			return true;
		}
	}
}
