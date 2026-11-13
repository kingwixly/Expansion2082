using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1;

public static class MyPluginInfo
{
	public const string PLUGIN_GUID = "Blueprinter.shippack1";
	public const string PLUGIN_NAME = "Blueprinter.shippack1";
	public const string PLUGIN_VERSION = "1.0.1";
}

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class Plugin : BaseUnityPlugin
{
	internal static new ManualLogSource Logger;
	internal static ConfigEntry<bool> AiMoveThingy;
	internal static ConfigEntry<bool> GevOnly;
	internal static ConfigEntry<string> BoatRain;
	internal static ConfigEntry<bool> Sweat;
	internal static ConfigEntry<float> SweatSpeed;
	internal static ConfigEntry<int> Overthinking;
	internal static ConfigEntry<string> Hasm;
	internal static ConfigEntry<string> R6;
	internal static ConfigEntry<string> NoClimbers;
	internal static ConfigEntry<float> ClimbSpeed;
	internal static ConfigEntry<float> ChillHasm;
	internal static ConfigEntry<float> ChillTbm;
	internal static ConfigEntry<bool> MindYourOwn;
	internal static ConfigEntry<bool> ShellsArentMissiles;
	internal static ConfigEntry<bool> OneShotPerMissile;

	private void Awake()
	{
		Logger = base.Logger;
		AiMoveThingy = Config.Bind("AI", "AiMoveThingy", true, "");
		GevOnly = Config.Bind("AI", "GevOnly", true, "");
		BoatRain = Config.Bind("Airdrop", "BoatRain", "P_DroneBoat1", "");
		Sweat = Config.Bind("Haze", "Sweat", true, "");
		SweatSpeed = Config.Bind("Haze", "SweatSpeed", 2f, "");
		Overthinking = Config.Bind("Haze", "Overthinking", 3, "");
		Hasm = Config.Bind("Borrow", "Hasm", "HASM-600", "");
		R6 = Config.Bind("Borrow", "R6", "R6", "");
		NoClimbers = Config.Bind("Targeting", "NoClimbers", "R6", "");
		ClimbSpeed = Config.Bind("Targeting", "ClimbSpeed", 100f, "");
		ChillHasm = Config.Bind("Chill", "ChillHasm", 30f, "");
		ChillTbm = Config.Bind("Chill", "ChillTbm", 45f, "");
		MindYourOwn = Config.Bind("Targeting", "MindYourOwn", true, "");
		ShellsArentMissiles = Config.Bind("Targeting", "ShellsArentMissiles", true, "");
		OneShotPerMissile = Config.Bind("Targeting", "OneShotPerMissile", true, "");
		Harmony harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
		harmony.PatchAll();

		Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} loaded!");
	}
}