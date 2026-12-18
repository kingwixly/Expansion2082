using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1;

public static class MyPluginInfo
{
	public const string PLUGIN_GUID = "Blueprinter.shippack1";
	public const string PLUGIN_NAME = "Blueprinter.shippack1";
	public const string PLUGIN_VERSION = "1.0.3";
}

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class Plugin : BaseUnityPlugin
{
	internal static new ManualLogSource Logger;
	internal const bool AiMoveThingy = true;
	internal const bool GevOnly = true;
	internal const string BoatRain = "P_DroneBoat1";
	internal const bool Sweat = true;
	internal const float SweatSpeed = 2f;
	internal const int Overthinking = 3;
	internal const string Hasm = "HASM-600";
	internal const string R6 = "R6";
	internal const string NoClimbers = "R6";
	internal const float ClimbSpeed = 100f;
	internal const float ChillHasm = 30f;
	internal const float ChillTbm = 45f;
	internal const bool MindYourOwn = true;
	internal const bool ShellsArentMissiles = true;
	internal const bool OneShotPerMissile = true;

	private void Awake()
	{
		Logger = base.Logger;
		Harmony harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
		harmony.PatchAll();

		Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} loaded!");
	}
}