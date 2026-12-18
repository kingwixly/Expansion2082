using System;
using System.Collections;
using System.Threading;
using UnityEngine;

namespace Blueprinter.shippack1;

public class FastShipAI : ShipAI
{
	void Reset() { standoffDistance = 200f; }

	[SerializeField]
	protected float continuationDistance = 500f;

	[SerializeField]
	protected float waypointCompletionRadius = 150f;

	[SerializeField]
	protected float maxAngleChange = 45f;

	[SerializeField]
	protected float obstacleAvoidanceWeight = 2.5f;

	[SerializeField]
	protected float obstacleDetectionMultiplier = 10f;

	[SerializeField]
	protected float obstacleSlowdownDistance = 300f;

	[SerializeField]
	protected float obstacleSlowdownFactor = 0.3f;

	[SerializeField]
	protected float minThrottle = 0.3f;

	[SerializeField]
	protected float maxThrottle = 1f;

	[SerializeField]
	protected float throttleTurnFactor = 0.8f;

	[SerializeField]
	protected float throttleTurnMinimum = 0.2f;

	[SerializeField]
	protected float waypointClampRadius = 500f;

	[SerializeField]
	protected float waypointMinDistance = 300f;

	protected bool isPassingObjective;

	protected GlobalPosition currentPassTarget;

	protected float lastPassAngle = -1f;

	protected float lastObstacleRefresh;

	protected new void Awake()
	{
		base.Awake();
	}

	protected new void Initialize()
	{
		destination = ship.GlobalPosition();
		lastDestination = destination;
		ship.onInitialize -= Initialize;
	}

	protected new void ChooseTarget()
	{
		if (Time.timeSinceLevelLoad - lastDestinationSelected < 30f)
		{
			return;
		}
		lastDestinationSelected = Time.timeSinceLevelLoad;
		if (ship.holdPosition || commandedDestination || (UnityEngine.Object)(object)ship.NetworkHQ == null)
		{
			return;
		}
		AssessHQTargets();
		Unit unit = currentTarget;
		GlobalPosition globalPosition = destination;
		float num = float.MaxValue;
		bool flag = false;
		if ((UnityEngine.Object)(object)unit != null && ship.NetworkHQ.TryGetKnownPosition(unit, out var knownPosition))
		{
			globalPosition = knownPosition;
			num = FastMath.Distance(ship.GlobalPosition(), globalPosition);
		}
		if (MissionPosition.TryGetClosestObjectivePosition(ship, out var result) && FastMath.Distance(ship.GlobalPosition(), result.Position) < num - standoffDistance)
		{
			globalPosition = result.Position;
			flag = true;
		}
		if (((UnityEngine.Object)(object)unit != null) | flag)
		{
			currentPassTarget = globalPosition;
			isPassingObjective = true;
			state = flag ? ShipAIState.navigating : ShipAIState.attacking;
			GlobalPosition b = GenerateCircularPassWaypoint(globalPosition, -1f);
			if (!FastMath.InRange(destination, b, 1000f))
			{
				SetDestination(b);
			}
		}
		else if (!FastMath.InRange(destination, globalPosition, 1000f))
		{
			SetDestination(new GlobalPosition(Seaward(globalPosition.AsVector3())));
			state = ShipAIState.navigating;
		}
	}

	public new void ArriveAtCommandedDestination()
	{
		state = ShipAIState.holding;
		ship.holdPosition = true;
		StartCoroutine(WaitHoldPosition(holdTime));
	}

	protected new void StartHoldPosition()
	{
		StartCoroutine(WaitHoldPosition(holdTime));
	}

	protected new IEnumerator WaitHoldPosition(float holdTime)
	{
		CancellationToken cancel = ((MonoBehaviour)this).destroyCancellationToken;
		state = ShipAIState.holding;
		yield return new WaitForSeconds(holdTime);
		if (!cancel.IsCancellationRequested)
		{
			commandedDestination = false;
		}
	}

	protected new void HoldPosition()
	{
		if (!commandedDestination)
		{
			ChooseTarget();
		}
	}

	protected new void SetDestination(GlobalPosition newDestination)
	{
		base.SetDestination(newDestination);
	}

	protected new void Update()
	{
		if (!commandedDestination && !ship.holdPosition)
		{
			ChooseTarget();
		}
		Steer();
	}

	protected new void Steer()
	{
		if (Time.timeSinceLevelLoad - lastSteeringUpdate < 0.2f)
		{
			return;
		}
		lastSteeringUpdate = Time.timeSinceLevelLoad;
		if (ship.speed > 1f && Time.timeSinceLevelLoad - lastObstacleRefresh > 1f)
		{
			lastObstacleRefresh = Time.timeSinceLevelLoad;
			shoreObstacle.Transform.position = Vector3.forward * 200000f;
			UpdateObstacles();
		}
		SteeringInfo? shipSteerpoint = pathfinder.GetShipSteerpoint(ship.GlobalPosition(), base.transform.forward, ship.speed, stayOnRoad: false, keel);
		Vector3 vector = (shipSteerpoint.HasValue ? shipSteerpoint.Value.steerVector.normalized : ((Component)(object)ship).transform.forward);
		Vector3 vector2 = Vector3.zero;
		float num = float.MaxValue;
		foreach (Obstacle obstacle in obstacles)
		{
			if (obstacle.Transform == null)
			{
				continue;
			}
			float num2 = ship.maxRadius + obstacle.Radius + 50f;
			float range = num2 * obstacleDetectionMultiplier;
			if (FastMath.InRange(obstacle.Transform.position, ((Component)(object)ship).transform.position, range))
			{
				Vector3 vector3 = obstacle.Transform.position - ((Component)(object)ship).transform.position;
				float magnitude = vector3.magnitude;
				if (magnitude < num)
				{
					num = magnitude;
				}
				float num3 = 1f / (magnitude * magnitude / (num2 * num2));
				vector2 -= vector3.normalized * num3;
			}
		}
		if (vector2 != Vector3.zero)
		{
			vector2 = vector2.normalized * obstacleAvoidanceWeight;
		}
		Vector3 normalized = (vector2 + vector).normalized;
		float num4 = Mathf.Clamp(Vector3.Dot(normalized, ((Component)(object)ship).transform.forward) * throttleTurnFactor + (1f - throttleTurnFactor), throttleTurnMinimum, 1f);
		float num5 = 1f;
		if (num < obstacleSlowdownDistance)
		{
			num5 = Mathf.Clamp(num / obstacleSlowdownDistance, obstacleSlowdownFactor, 1f);
		}
		inputs.throttle = Mathf.Clamp(num4 * num5, minThrottle, maxThrottle);
		inputs.steering = Mathf.Clamp(TargetCalc.GetAngleOnAxis(((Component)(object)ship).transform.forward, normalized, ((Component)(object)ship).transform.up) * -0.1f, -1f, 1f);
		_ = PlayerSettings.debugVis;
		if (state == ShipAIState.holding && !commandedDestination)
		{
			ChooseTarget();
		}
	}

	protected void FixedUpdate()
	{
		if (isPassingObjective)
		{
			_ = currentPassTarget;
			if (!commandedDestination && FastMath.Distance(ship.GlobalPosition(), destination) < waypointCompletionRadius)
			{
				if ((UnityEngine.Object)(object)currentTarget != null && !currentTarget.disabled)
				{
					float num = UnityEngine.Random.Range(0f - maxAngleChange, maxAngleChange);
					GlobalPosition b = GenerateCircularPassWaypoint(currentPassTarget, lastPassAngle + num);
					if (!FastMath.InRange(destination, b, waypointCompletionRadius))
					{
						SetDestination(b);
					}
				}
				else
				{
					isPassingObjective = false;
					currentPassTarget = default(GlobalPosition);
					ChooseTarget();
				}
			}
		}
		if (commandedDestination && FastMath.Distance(ship.GlobalPosition(), destination) < waypointCompletionRadius)
		{
			commandedDestination = false;
			state = ShipAIState.holding;
			ship.holdPosition = true;
			StartCoroutine(WaitHoldPosition(holdTime));
		}
	}

	protected virtual GlobalPosition GenerateCircularPassWaypoint(GlobalPosition targetPosition, float previousAngle)
	{
		Vector3 vector = ship.GlobalPosition().AsVector3();
		Vector3 vector2 = targetPosition.AsVector3();
		Vector3 vector3 = vector2 - vector;
		vector3.y = 0f;
		if (vector3.magnitude < 0.1f)
		{
			vector3 = ((Component)(object)ship).transform.forward;
			vector3.y = 0f;
			vector3.Normalize();
		}
		_ = vector3.normalized;
		float num;
		if (previousAngle < 0f)
		{
			num = UnityEngine.Random.Range(0f, 360f);
		}
		else
		{
			num = previousAngle + UnityEngine.Random.Range(0f - maxAngleChange, maxAngleChange);
			num %= 360f;
			if (num < 0f)
			{
				num += 360f;
			}
		}
		lastPassAngle = num;
		float f = num * (MathF.PI / 180f);
		Vector3 vector4 = vector2 + new Vector3(Mathf.Cos(f) * continuationDistance, 0f, Mathf.Sin(f) * continuationDistance);
		Vector3 normalized = (vector2 - vector4).normalized;
		normalized.y = 0f;
		Vector3 vector5 = Vector3.Cross(normalized, Vector3.up).normalized;
		if (UnityEngine.Random.value < 0.5f)
		{
			vector5 = -vector5;
		}
		Vector3 vector6 = vector4 + vector5 * standoffDistance;
		vector6 = Seaward(vector6);
		if (FastMath.Distance(vector, vector6) < waypointMinDistance)
		{
			num += 45f;
			f = num * (MathF.PI / 180f);
			vector4 = vector2 + new Vector3(Mathf.Cos(f) * continuationDistance, 0f, Mathf.Sin(f) * continuationDistance);
			vector6 = vector4 + vector5 * standoffDistance;
			vector6 = Seaward(vector6);
		}
		return new GlobalPosition(vector6);
	}

	protected Vector3 Seaward(Vector3 point)
	{
		GlobalPosition position = new GlobalPosition(point);
		bool dry = PathfindingAgent.RaycastTerrain(position, out RaycastHit hit) && hit.point.y > Datum.LocalSeaY - 15f;
		if (NetworkSceneSingleton<LevelInfo>.i.seaLanes.TryGetNearestPoint(position, out GlobalPosition nearest, out _, out _) && (dry || FastMath.Distance(position, nearest) < waypointClampRadius))
		{
			return nearest.AsVector3();
		}
		return point;
	}

	protected new void CheckObstacles()
	{
		base.CheckObstacles();
	}

	protected new void UpdateObstacles()
	{
		base.UpdateObstacles();
	}

	protected new void AssessHQTargets()
	{
		base.AssessHQTargets();
	}

	protected new void OnDestroy()
	{
		base.OnDestroy();
	}
}
