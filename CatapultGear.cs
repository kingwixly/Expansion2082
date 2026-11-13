using System.Collections.Generic;
using System.Reflection;
using Rewired;
using UnityEngine;

namespace Blueprinter.shippack1;

public class CatapultGear : MonoBehaviour
{
	private enum CatapultState
	{
		Idle,
		Positioning,
		PreLaunch,
		Launching,
		Resetting
	}

	private const string PILOT_STATE_TAKEOFF = "taking off";

	[Header("References")]
	[SerializeField]
	private BoxCollider triggerCollider;

	[SerializeField]
	private Transform blastDeflector;

	[SerializeField]
	private GameObject gearShuttle;

	[SerializeField]
	private ParticleSystem catapultParticles;

	[SerializeField]
	private AudioSource catapultAudioSource;

	[SerializeField]
	private AudioSource deflectorAudioSource;

	[SerializeField]
	private AudioClip deflectorOpenClip;

	[SerializeField]
	private AudioClip deflectorCloseClip;

	[SerializeField]
	private AudioClip catapultStartClip;

	[SerializeField]
	private Rigidbody catapultRigidbody;

	[Header("Catapult Settings")]
	[SerializeField]
	private float launchForceMultiplier = 1000f;

	[SerializeField]
	private float centeringForceMultiplier = 100f;

	[SerializeField]
	private float centeringRotationMultiplier = 100f;

	[SerializeField]
	private float startDelay = 3f;

	[SerializeField]
	private float preLaunchDelay = 5f;

	[SerializeField]
	private float launchDistance = 50f;

	[SerializeField]
	private float resetDelay = 2f;

	[SerializeField]
	private float throttleThreshold = 0.9f;

	[SerializeField]
	private float playerThrottleDelay = 1f;

	[SerializeField]
	private float textDuration = 2f;

	[SerializeField]
	private float lateralOffsetMax = 0.05f;

	[SerializeField]
	private float angularOffsetMax = 0.5f;

	[SerializeField]
	private float lowFreqShake = 0.5f;

	[SerializeField]
	private float highFreqShake = 0.5f;

	[Header("Blast Deflector Settings")]
	[SerializeField]
	private Vector3 deflectorOriginalAngles = Vector3.zero;

	[SerializeField]
	private Vector3 deflectorRaisedAngles = new Vector3(60f, 0f, 0f);

	[SerializeField]
	private float deflectorRotationSpeed = 90f;

	internal static readonly HashSet<Aircraft> Attached = new HashSet<Aircraft>();

	private static readonly HashSet<CatapultGear> Live = new HashSet<CatapultGear>();

	private CatapultState currentState;

	private Aircraft currentAircraft;

	private AeroPart currentAeroPart;

	private Rigidbody currentRigidbody;

	private List<AeroPart> allAeroParts = new List<AeroPart>();

	private List<Rigidbody> allRigidbodies = new List<Rigidbody>();

	private List<float> partMasses = new List<float>();

	private float positioningTimer;

	private float preLaunchTimer;

	private float resetTimer;

	private float playerThrottleTimer;

	private bool playerThrottleReady;

	private bool playerThrottleDelayComplete;

	private bool hasAnnouncedDeflectorRaised;

	private bool isDeflectorMoving;

	private bool isLockedIn;

	private bool deflectorFullyRaised;

	private Vector3 launchDirection;

	private float aircraftMass;

	private bool hasValidOffset;

	private Rigidbody shuttleRigidbody;

	private Transform selectedGearTransform;

	private float resetLerpTimer;

	private Vector3 resetStartLocalPos;

	private bool awaitingGearInput;

	private Aircraft pendingAircraft;

	private AeroPart pendingAeroPart;

	private Rigidbody pendingRigidbody;

	private Transform pendingGearTransform;

	private float pendingShuttleOffset;

	private static readonly FieldInfo PartsWithAeroField = typeof(Aircraft).GetField("partsWithAero", BindingFlags.Instance | BindingFlags.NonPublic);

	private void Awake()
	{
		if (PartsWithAeroField == null)
		{
			Debug.LogError("[CatapultGear] Failed to cache 'partsWithAero' FieldInfo. Catapult disabled.", this);
			base.enabled = false;
			return;
		}
		if (gearShuttle == null)
		{
			Debug.LogError("[CatapultGear] gearShuttle is null on " + base.gameObject.name + ". Catapult disabled.", this);
			base.enabled = false;
			return;
		}
		gearShuttle.transform.localPosition = Vector3.zero;
		gearShuttle.transform.localEulerAngles = Vector3.zero;
		shuttleRigidbody = gearShuttle.GetComponent<Rigidbody>();
		if (shuttleRigidbody == null)
		{
			shuttleRigidbody = gearShuttle.AddComponent<Rigidbody>();
		}
		shuttleRigidbody.isKinematic = true;
		shuttleRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		shuttleRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
		if (blastDeflector != null)
		{
			blastDeflector.localEulerAngles = deflectorOriginalAngles;
		}
		if (triggerCollider != null && !triggerCollider.isTrigger)
		{
			triggerCollider.isTrigger = true;
		}
		if (catapultRigidbody == null)
		{
			catapultRigidbody = GetComponentInParent<Rigidbody>();
		}
	}

	private void Start()
	{
		Live.Add(this);
		launchDirection = base.transform.forward;
		Player playerInput = GameManager.playerInput;
		if (playerInput != null)
		{
			playerInput.AddInputEventDelegate(OnGearButtonDown, UpdateLoopType.Update, InputActionEventType.ButtonJustPressed, "Gear");
		}
		else
		{
			Debug.LogWarning("[CatapultGear] GameManager.playerInput is null on " + base.gameObject.name + "; gear key will not work.", this);
		}
	}

	private void OnDestroy()
	{
		Live.Remove(this);
		GameManager.playerInput?.RemoveInputEventDelegate(OnGearButtonDown, UpdateLoopType.Update, InputActionEventType.ButtonJustPressed, "Gear");
	}

	private void FixedUpdate()
	{
		if (!ValidateReferences())
		{
			CleanupState();
			return;
		}
		UpdateTimers();
		switch (currentState)
		{
		case CatapultState.Positioning:
			if (positioningTimer >= startDelay)
			{
				BeginPreLaunch();
			}
			break;
		case CatapultState.PreLaunch:
			isLockedIn = true;
			ApplyPreLaunchForces();
			UpdateShuttlePreLaunch();
			if (deflectorFullyRaised && !hasAnnouncedDeflectorRaised)
			{
				hasAnnouncedDeflectorRaised = true;
				if (GameManager.IsLocalAircraft(currentAircraft))
				{
					ReportStatus("Set Max Throttle to Launch");
				}
			}
			HandlePreLaunchInput();
			break;
		case CatapultState.Launching:
			ApplyLaunchForces();
			UpdateShuttleLaunch();
			currentAircraft.ApplySetInputs(new CompressedInputs(new ControlInputs
			{
				pitch = 0f,
				roll = 0f,
				yaw = 0f,
				brake = 0f,
				customAxis1 = 1f,
				throttle = 1f
			}));
			if (gearShuttle != null && gearShuttle.transform.localPosition.z >= launchDistance)
			{
				EndLaunch();
			}
			break;
		case CatapultState.Resetting:
			UpdateShuttleReset();
			HandleResettingInput();
			if (resetTimer >= resetDelay)
			{
				CompleteReset();
			}
			break;
		}
		UpdateVisuals();
	}

	private void HandlePreLaunchInput()
	{
		if (GameManager.IsLocalAircraft(currentAircraft))
		{
			ControlInputs inputs = currentAircraft.GetInputs();
			currentAircraft.ApplySetInputs(new CompressedInputs(new ControlInputs
			{
				pitch = inputs.pitch,
				roll = inputs.roll,
				yaw = inputs.yaw,
				brake = 0f,
				customAxis1 = 1f,
				throttle = inputs.throttle
			}));
			if (!playerThrottleReady)
			{
				if (inputs.throttle >= throttleThreshold)
				{
					playerThrottleReady = true;
					playerThrottleTimer = 0f;
					playerThrottleDelayComplete = false;
				}
			}
			else if (!playerThrottleDelayComplete && playerThrottleTimer >= playerThrottleDelay)
			{
				playerThrottleDelayComplete = true;
				BeginLaunch();
			}
		}
		else
		{
			float throttle = (deflectorFullyRaised ? 1f : 0.5f);
			currentAircraft.ApplySetInputs(new CompressedInputs(new ControlInputs
			{
				pitch = 0f,
				roll = 0f,
				yaw = 0f,
				brake = 0f,
				customAxis1 = 1f,
				throttle = throttle
			}));
			if (preLaunchTimer >= preLaunchDelay)
			{
				BeginLaunch();
			}
		}
	}

	private void HandleResettingInput()
	{
		if (GameManager.IsLocalAircraft(currentAircraft))
		{
			ControlInputs inputs = currentAircraft.GetInputs();
			currentAircraft.ApplySetInputs(new CompressedInputs(new ControlInputs
			{
				pitch = inputs.pitch,
				roll = inputs.roll,
				yaw = inputs.yaw,
				brake = inputs.brake,
				customAxis1 = 1f,
				throttle = inputs.throttle
			}));
		}
		else
		{
			ControlInputs inputs2 = currentAircraft.GetInputs();
			currentAircraft.ApplySetInputs(new CompressedInputs(new ControlInputs
			{
				pitch = Mathf.Min(0f, inputs2.pitch * 0.25f),
				roll = inputs2.roll * 0.5f,
				yaw = inputs2.yaw * 0.5f,
				brake = 0f,
				customAxis1 = 1f,
				throttle = 1f
			}));
		}
	}

	internal static void GearPressed()
	{
		foreach (CatapultGear catapult in new List<CatapultGear>(Live))
		{
			if (catapult != null)
			{
				catapult.OnGear();
			}
		}
	}

	internal static bool Holds(Aircraft aircraft)
	{
		foreach (CatapultGear catapult in Live)
		{
			if (catapult == null)
			{
				continue;
			}
			if (catapult.currentAircraft == aircraft && (catapult.currentState == CatapultState.Positioning || catapult.currentState == CatapultState.PreLaunch))
			{
				return true;
			}
			if (catapult.awaitingGearInput && catapult.pendingAircraft == aircraft && catapult.InTrigger(catapult.pendingGearTransform))
			{
				return true;
			}
		}
		return false;
	}

	private bool InTrigger(Transform t)
	{
		if (t == null || triggerCollider == null)
		{
			return false;
		}
		Vector3 position = t.position;
		return (triggerCollider.ClosestPoint(position) - position).sqrMagnitude < 9f;
	}

	private bool TrackIntact()
	{
		if (catapultRigidbody == null)
		{
			return true;
		}
		for (int i = 0; i < 3; i++)
		{
			Vector3 origin = base.transform.TransformPoint(0f, 5f, launchDistance * (0.2f + 0.3f * (float)i));
			bool flag = false;
			RaycastHit[] array = Physics.RaycastAll(origin, -base.transform.up, 15f, -1, QueryTriggerInteraction.Ignore);
			foreach (RaycastHit raycastHit in array)
			{
				if (raycastHit.rigidbody == catapultRigidbody)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return false;
			}
		}
		return true;
	}

	private void OnGearButtonDown(InputActionEventData data)
	{
		OnGear();
	}

	private void OnGear()
	{
		if (awaitingGearInput)
		{
			if ((Object)(object)pendingAircraft != null && InTrigger(pendingGearTransform) && TrackIntact())
			{
				BeginPositioning(pendingAircraft, pendingAeroPart, pendingRigidbody, pendingShuttleOffset, pendingGearTransform);
			}
			ClearPending();
		}
		else if ((Object)(object)currentAircraft != null && GameManager.IsLocalAircraft(currentAircraft) && (currentState == CatapultState.Positioning || currentState == CatapultState.PreLaunch))
		{
			ReportStatus("Cancelled Catapult");
			CancelCatapult();
		}
	}

	private void ClearPending()
	{
		awaitingGearInput = false;
		pendingAircraft = null;
		pendingAeroPart = null;
		pendingRigidbody = null;
		pendingGearTransform = null;
		pendingShuttleOffset = 0f;
	}

	private bool ValidateReferences()
	{
		if (gearShuttle == null || shuttleRigidbody == null || triggerCollider == null)
		{
			return false;
		}
		if (currentState != CatapultState.Idle && currentState != CatapultState.Resetting && ((Object)(object)currentAircraft == null || currentRigidbody == null || selectedGearTransform == null))
		{
			return false;
		}
		return true;
	}

	private void UpdateTimers()
	{
		float fixedDeltaTime = Time.fixedDeltaTime;
		switch (currentState)
		{
		case CatapultState.Positioning:
			positioningTimer += fixedDeltaTime;
			break;
		case CatapultState.PreLaunch:
			if (!GameManager.IsLocalAircraft(currentAircraft))
			{
				preLaunchTimer += fixedDeltaTime;
			}
			else if (playerThrottleReady && !playerThrottleDelayComplete)
			{
				playerThrottleTimer += fixedDeltaTime;
			}
			break;
		case CatapultState.Resetting:
			resetTimer += fixedDeltaTime;
			resetLerpTimer += fixedDeltaTime;
			break;
		case CatapultState.Launching:
			break;
		}
	}

	private void UpdateShuttlePreLaunch()
	{
		if (!(gearShuttle == null) && !(shuttleRigidbody == null) && !(selectedGearTransform == null))
		{
			float num = Mathf.Max(0f, base.transform.InverseTransformPoint(selectedGearTransform.position).z);
			Vector3 position = new Vector3(0f, 0f, num * 1.015f);
			shuttleRigidbody.MovePosition(base.transform.TransformPoint(position));
			shuttleRigidbody.MoveRotation(base.transform.rotation);
		}
	}

	private void UpdateShuttleLaunch()
	{
		if (!(gearShuttle == null) && !(shuttleRigidbody == null) && !(selectedGearTransform == null))
		{
			float num = Mathf.Max(0f, base.transform.InverseTransformPoint(selectedGearTransform.position).z);
			Vector3 position = new Vector3(0f, 0f, num * 1.015f);
			shuttleRigidbody.MovePosition(base.transform.TransformPoint(position));
			shuttleRigidbody.MoveRotation(base.transform.rotation);
		}
	}

	private void UpdateShuttleReset()
	{
		if (!(gearShuttle == null) && !(shuttleRigidbody == null))
		{
			float t = Mathf.Clamp01(resetLerpTimer / resetDelay);
			Vector3 position = Vector3.Lerp(resetStartLocalPos, Vector3.zero, t);
			shuttleRigidbody.MovePosition(base.transform.TransformPoint(position));
		}
	}

	private float ComputeForceFactor(float error, float maxError)
	{
		if (error <= 0f)
		{
			return 0f;
		}
		if (error >= maxError)
		{
			return 1f;
		}
		return error / maxError;
	}

	private void ApplyPreLaunchForces()
	{
		if ((Object)(object)currentAircraft == null || allRigidbodies.Count == 0)
		{
			return;
		}
		Vector3 zero = Vector3.zero;
		Vector3 zero2 = Vector3.zero;
		float fixedDeltaTime = Time.fixedDeltaTime;
		if (catapultRigidbody != null && currentRigidbody != null)
		{
			Vector3 vector = base.transform.InverseTransformDirection(catapultRigidbody.velocity);
			Vector3 vector2 = base.transform.InverseTransformDirection(currentRigidbody.velocity);
			float num = vector.z - vector2.z;
			currentRigidbody.velocity += base.transform.forward * num;
		}
		Vector3 vector3 = base.transform.InverseTransformPoint(((Component)(object)currentAircraft).transform.position);
		float error = Mathf.Abs(vector3.x);
		float num2 = ComputeForceFactor(error, lateralOffsetMax);
		if (num2 > 0f)
		{
			Vector3 vector4 = -base.transform.right * Mathf.Sign(vector3.x);
			zero += vector4 * centeringForceMultiplier * fixedDeltaTime * num2;
		}
		if (Mathf.Abs(vector3.z) > 0.01f)
		{
			Vector3 vector5 = -base.transform.forward * Mathf.Sign(vector3.z);
			float num3 = ((vector5.z > 0f) ? 0.5f : 1.5f);
			zero += vector5 * centeringForceMultiplier * fixedDeltaTime * num3;
		}
		Vector3 eulerAngles = (Quaternion.Inverse(base.transform.rotation) * ((Component)(object)currentAircraft).transform.rotation).eulerAngles;
		float num4 = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
		float num5 = ((eulerAngles.y > 180f) ? (eulerAngles.y - 360f) : eulerAngles.y);
		float num6 = ((eulerAngles.z > 180f) ? (eulerAngles.z - 360f) : eulerAngles.z);
		float num7 = centeringRotationMultiplier * 5f * fixedDeltaTime;
		float num8 = ComputeForceFactor(Mathf.Abs(num5), angularOffsetMax);
		float num9 = ComputeForceFactor(Mathf.Abs(num4), angularOffsetMax);
		float num10 = ComputeForceFactor(Mathf.Abs(num6), angularOffsetMax);
		if (num8 > 0f)
		{
			zero2 += base.transform.up * (0f - num5) * num7 * num8;
		}
		if (num9 > 0f)
		{
			zero2 += base.transform.right * (0f - num4) * num7 * num9;
		}
		if (num10 > 0f)
		{
			zero2 += base.transform.forward * (0f - num6) * num7 * num10;
		}
		for (int i = 0; i < allRigidbodies.Count; i++)
		{
			Rigidbody rigidbody = allRigidbodies[i];
			if (rigidbody != null)
			{
				rigidbody.AddForce(zero * partMasses[i], ForceMode.Force);
				rigidbody.AddTorque(zero2 * partMasses[i], ForceMode.Force);
			}
		}
	}

	private void ApplyLaunchForces()
	{
		if ((Object)(object)currentAircraft == null || allRigidbodies.Count == 0)
		{
			return;
		}
		Vector3 vector = base.transform.forward * launchForceMultiplier * Time.fixedDeltaTime;
		Vector3 zero = Vector3.zero;
		float fixedDeltaTime = Time.fixedDeltaTime;
		Vector3 vector2 = base.transform.InverseTransformPoint(((Component)(object)currentAircraft).transform.position);
		float error = Mathf.Abs(vector2.x);
		float num = ComputeForceFactor(error, lateralOffsetMax);
		if (num > 0f)
		{
			Vector3 vector3 = -base.transform.right * Mathf.Sign(vector2.x);
			vector += vector3 * centeringForceMultiplier * fixedDeltaTime * num;
		}
		Vector3 eulerAngles = (Quaternion.Inverse(base.transform.rotation) * ((Component)(object)currentAircraft).transform.rotation).eulerAngles;
		float num2 = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
		float num3 = ((eulerAngles.y > 180f) ? (eulerAngles.y - 360f) : eulerAngles.y);
		float num4 = ((eulerAngles.z > 180f) ? (eulerAngles.z - 360f) : eulerAngles.z);
		float num5 = centeringRotationMultiplier * 5f * fixedDeltaTime;
		float num6 = ComputeForceFactor(Mathf.Abs(num3), angularOffsetMax);
		float num7 = ComputeForceFactor(Mathf.Abs(num2), angularOffsetMax);
		float num8 = ComputeForceFactor(Mathf.Abs(num4), angularOffsetMax);
		if (num6 > 0f)
		{
			zero += base.transform.up * (0f - num3) * num5 * num6;
		}
		if (num7 > 0f)
		{
			zero += base.transform.right * (0f - num2) * num5 * num7;
		}
		if (num8 > 0f)
		{
			zero += base.transform.forward * (0f - num4) * num5 * num8;
		}
		currentAircraft.ShakeAircraft(lowFreqShake, highFreqShake);
		for (int i = 0; i < allRigidbodies.Count; i++)
		{
			Rigidbody rigidbody = allRigidbodies[i];
			if (rigidbody != null)
			{
				rigidbody.AddForce(vector * partMasses[i], ForceMode.Force);
				rigidbody.AddTorque(zero * partMasses[i], ForceMode.Force);
			}
		}
	}

	private void OnTriggerStay(Collider other)
	{
		OnTriggerEnter(other);
	}

	private void OnTriggerEnter(Collider other)
	{
		if (currentState != CatapultState.Idle || other == null)
		{
			return;
		}
		AeroPart componentInParent = other.GetComponentInParent<AeroPart>();
		if (componentInParent == null)
		{
			return;
		}
		UnitPart unitPart = componentInParent;
		if (unitPart == null || (Object)(object)unitPart.parentUnit == null)
		{
			return;
		}
		Aircraft aircraft = unitPart.parentUnit as Aircraft;
		if ((Object)(object)aircraft == null || (awaitingGearInput && (Object)(object)pendingAircraft == (Object)(object)aircraft) || !TrackIntact())
		{
			return;
		}
		bool flag = GameManager.IsLocalAircraft(aircraft);
		if (!flag)
		{
			bool flag2 = false;
			if (aircraft.pilots != null)
			{
				Pilot[] pilots = aircraft.pilots;
				foreach (Pilot pilot in pilots)
				{
					if (pilot != null && pilot.GetCurrentState() == "taking off")
					{
						flag2 = true;
						break;
					}
				}
			}
			if (!flag2)
			{
				return;
			}
		}
		Rigidbody component = ((Component)(object)aircraft).GetComponent<Rigidbody>();
		if (component == null)
		{
			return;
		}
		float num = float.MinValue;
		Transform transform = null;
		if (PartsWithAeroField != null && PartsWithAeroField.GetValue(aircraft) is List<AeroPart> list)
		{
			foreach (AeroPart item in list)
			{
				if (item == null)
				{
					continue;
				}
				LandingGear[] componentsInChildren = item.GetComponentsInChildren<LandingGear>();
				foreach (LandingGear landingGear in componentsInChildren)
				{
					if (!(landingGear == null))
					{
						Vector3 vector = base.transform.InverseTransformPoint(landingGear.transform.position);
						if (vector.z > num)
						{
							num = vector.z;
							transform = landingGear.transform;
						}
					}
				}
			}
		}
		if (transform == null)
		{
			transform = ((Component)(object)aircraft).transform;
			num = base.transform.InverseTransformPoint(((Component)(object)aircraft).transform.position).z;
		}
		if (flag)
		{
			if (!awaitingGearInput || !((Object)(object)pendingAircraft == (Object)(object)aircraft))
			{
				pendingAircraft = aircraft;
				pendingAeroPart = componentInParent;
				pendingRigidbody = component;
				pendingShuttleOffset = num;
				pendingGearTransform = transform;
				awaitingGearInput = true;
				ReportStatus("Press Gear to Attach Catapult");
			}
		}
		else
		{
			BeginPositioning(aircraft, componentInParent, component, num, transform);
		}
	}

	private void BeginPositioning(Aircraft aircraft, AeroPart aeroPart, Rigidbody rb, float shuttleOffset, Transform gearTransform)
	{
		if (currentState != CatapultState.Idle || (Object)(object)aircraft == null || aeroPart == null || rb == null || gearTransform == null)
		{
			return;
		}
		ClearPending();
		currentAircraft = aircraft;
		currentAeroPart = aeroPart;
		currentRigidbody = rb;
		Attached.Add(aircraft);
		currentState = CatapultState.Positioning;
		positioningTimer = 0f;
		hasAnnouncedDeflectorRaised = false;
		isLockedIn = false;
		playerThrottleReady = false;
		playerThrottleTimer = 0f;
		playerThrottleDelayComplete = false;
		deflectorFullyRaised = false;
		hasValidOffset = true;
		selectedGearTransform = gearTransform;
		aircraftMass = ((aircraft.definition != null) ? aircraft.definition.mass : 10000f);
		allAeroParts.Clear();
		allRigidbodies.Clear();
		partMasses.Clear();
		if (PartsWithAeroField != null && PartsWithAeroField.GetValue(aircraft) is List<AeroPart> { Count: >0 } list)
		{
			allAeroParts = new List<AeroPart>(list);
			foreach (AeroPart allAeroPart in allAeroParts)
			{
				if (allAeroPart != null && allAeroPart.rb != null)
				{
					allRigidbodies.Add(allAeroPart.rb);
					partMasses.Add(allAeroPart.rb.mass);
				}
			}
		}
		if (allRigidbodies.Count == 0)
		{
			allRigidbodies.Add(rb);
			partMasses.Add(rb.mass);
		}
		if (GameManager.IsLocalAircraft(aircraft))
		{
			return;
		}
		bool flag = false;
		if (aircraft.pilots != null)
		{
			Pilot[] pilots = aircraft.pilots;
			foreach (Pilot pilot in pilots)
			{
				if (pilot != null && pilot.GetCurrentState() == "taking off")
				{
					flag = true;
					break;
				}
			}
		}
		if (flag)
		{
			BeginPreLaunch();
		}
	}

	private void BeginPreLaunch()
	{
		if (currentState == CatapultState.Positioning)
		{
			currentState = CatapultState.PreLaunch;
			preLaunchTimer = 0f;
			isLockedIn = true;
			playerThrottleReady = false;
			playerThrottleTimer = 0f;
			playerThrottleDelayComplete = false;
			hasAnnouncedDeflectorRaised = false;
			deflectorFullyRaised = false;
			if (GameManager.IsLocalAircraft(currentAircraft))
			{
				ReportStatus("Readying Catapult");
				ReportStatus("Press Gear to Detach Catapult");
			}
		}
	}

	private void BeginLaunch()
	{
		if (currentState == CatapultState.PreLaunch && !TrackIntact())
		{
			if (GameManager.IsLocalAircraft(currentAircraft))
			{
				ReportStatus("Catapult Damaged");
			}
			CancelCatapult();
		}
		else if (currentState == CatapultState.PreLaunch)
		{
			currentState = CatapultState.Launching;
			deflectorFullyRaised = false;
			if (catapultParticles != null && !catapultParticles.isPlaying)
			{
				catapultParticles.Play();
			}
			if (catapultAudioSource != null && catapultStartClip != null)
			{
				catapultAudioSource.clip = catapultStartClip;
				catapultAudioSource.Play();
			}
			if (GameManager.IsLocalAircraft(currentAircraft))
			{
				ReportStatus("Launching Catapult");
			}
		}
	}

	private void EndLaunch()
	{
		if (currentState == CatapultState.Launching)
		{
			if (GameManager.IsLocalAircraft(currentAircraft))
			{
				ReportStatus("Launch Complete");
			}
			currentState = CatapultState.Resetting;
			resetTimer = 0f;
			resetLerpTimer = 0f;
			if (gearShuttle != null)
			{
				resetStartLocalPos = gearShuttle.transform.localPosition;
				resetStartLocalPos.x = 0f;
				resetStartLocalPos.y = 0f;
			}
			else
			{
				resetStartLocalPos = Vector3.zero;
			}
			if (catapultParticles != null && catapultParticles.isPlaying)
			{
				catapultParticles.Stop();
			}
			if (catapultAudioSource != null && catapultAudioSource.isPlaying)
			{
				catapultAudioSource.Stop();
			}
		}
	}

	private void CompleteReset()
	{
		if (currentState == CatapultState.Resetting)
		{
			CleanupState();
		}
	}

	private void CancelCatapult()
	{
		if (currentState != CatapultState.Idle && currentState != CatapultState.Resetting)
		{
			CleanupState();
		}
	}

	public void ResetCatapult()
	{
		CleanupState();
	}

	private void CleanupState()
	{
		if ((Object)(object)currentAircraft != null)
		{
			Attached.Remove(currentAircraft);
		}
		Attached.RemoveWhere((Aircraft a) => (Object)(object)a == null);
		currentState = CatapultState.Idle;
		currentAircraft = null;
		currentAeroPart = null;
		currentRigidbody = null;
		allAeroParts.Clear();
		allRigidbodies.Clear();
		partMasses.Clear();
		isLockedIn = false;
		playerThrottleReady = false;
		playerThrottleTimer = 0f;
		playerThrottleDelayComplete = false;
		deflectorFullyRaised = false;
		hasAnnouncedDeflectorRaised = false;
		hasValidOffset = false;
		selectedGearTransform = null;
		ClearPending();
		if (gearShuttle != null)
		{
			gearShuttle.transform.localPosition = Vector3.zero;
			gearShuttle.transform.localEulerAngles = Vector3.zero;
		}
		if (catapultParticles != null && catapultParticles.isPlaying)
		{
			catapultParticles.Stop();
		}
		if (catapultAudioSource != null && catapultAudioSource.isPlaying)
		{
			catapultAudioSource.Stop();
		}
		if (deflectorAudioSource != null && deflectorAudioSource.isPlaying)
		{
			deflectorAudioSource.Stop();
		}
	}

	private void UpdateVisuals()
	{
		if (blastDeflector == null)
		{
			return;
		}
		bool flag = ((currentState != CatapultState.Resetting) ? (currentState == CatapultState.PreLaunch || currentState == CatapultState.Launching) : (((resetDelay > 0f) ? (resetTimer / resetDelay) : 1f) < 0.5f));
		Vector3 vector = (flag ? deflectorRaisedAngles : deflectorOriginalAngles);
		Quaternion quaternion = Quaternion.Euler(vector);
		Quaternion quaternion2 = Quaternion.Euler(blastDeflector.localEulerAngles);
		float maxDegreesDelta = deflectorRotationSpeed * Time.deltaTime;
		Quaternion quaternion3 = Quaternion.RotateTowards(quaternion2, quaternion, maxDegreesDelta);
		blastDeflector.localEulerAngles = quaternion3.eulerAngles;
		float num = Quaternion.Angle(quaternion2, quaternion);
		bool flag2 = isDeflectorMoving;
		isDeflectorMoving = num > 0.5f;
		if (isDeflectorMoving && !flag2 && deflectorAudioSource != null && deflectorOpenClip != null)
		{
			deflectorAudioSource.clip = deflectorOpenClip;
			deflectorAudioSource.loop = false;
			deflectorAudioSource.Play();
		}
		else if ((!isDeflectorMoving & flag2) && deflectorAudioSource != null)
		{
			if (deflectorAudioSource.isPlaying)
			{
				deflectorAudioSource.Stop();
			}
			if (deflectorCloseClip != null)
			{
				deflectorAudioSource.PlayOneShot(deflectorCloseClip);
			}
		}
		if (num < 0.5f)
		{
			blastDeflector.localEulerAngles = vector;
			isDeflectorMoving = false;
		}
		if (flag && num < 0.5f && !deflectorFullyRaised)
		{
			deflectorFullyRaised = true;
		}
	}

	private void ReportStatus(string text)
	{
		if (SceneSingleton<AircraftActionsReport>.i != null)
		{
			SceneSingleton<AircraftActionsReport>.i.ReportText(text, textDuration);
		}
	}
}
