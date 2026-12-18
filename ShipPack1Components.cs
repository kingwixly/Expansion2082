using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Blueprinter.shippack1;

public class GroundEffectPart : ShipPart
{
	public float buoyancyHeight;
	public float liftShare;
	public AnimationCurve liftBySpeed = new AnimationCurve(new Keyframe(0, 0), new Keyframe(30, 0.1f), new Keyframe(90, 0.8f), new Keyframe(130, 1));
	public AnimationCurve liftByHeight = new AnimationCurve(new Keyframe(0, 1), new Keyframe(4, 0.75f), new Keyframe(8, 0.35f), new Keyframe(14, 0));
	public Transform liftPoint;
	public float airDrag;
	public float sideDrag;
	public Transform[] extraFloats;
	public float extraFloatDisplacement;
	public float extraFloatHeight = 2.5f;
	public float extraFloatMass;
	public Vector3 extraFloatDrag = new Vector3(1f, 1f, 0.005f);

	[NonSerialized] public float lastHeight, lastLift;
	static FieldInfo _heightField, _areaField;

	public override void Awake()
	{
		base.Awake();
		if (_heightField == null) _heightField = typeof(ShipPart).GetField("height", BindingFlags.NonPublic | BindingFlags.Instance);
		if (_areaField == null) _areaField = typeof(ShipPart).GetField("surfaceArea", BindingFlags.NonPublic | BindingFlags.Instance);
		Collider[] colliders = GetComponents<Collider>();
		if (colliders.Length > 1)
		{
			Bounds all = colliders[0].bounds;
			foreach (Collider c in colliders) all.Encapsulate(c.bounds);
			bounds = all;
			collisionExtents = all.extents;
			_areaField?.SetValue(this, all.extents.x * all.extents.z);
			_heightField?.SetValue(this, all.extents.y);
		}
		if (buoyancyHeight > 0f) _heightField?.SetValue(this, buoyancyHeight);
		enabled = liftShare > 0f || airDrag > 0f || sideDrag > 0f || (extraFloats != null && extraFloats.Length > 0);
	}

	void FixedUpdate()
	{
		if (rb == null || rb.isKinematic || IsDetached() || parentUnit == null || !parentUnit.LocalSim) return;
		Transform root = parentUnit.transform;
		Vector3 p = liftPoint != null ? liftPoint.position : transform.position;
		Vector3 v = rb.GetPointVelocity(p);
		Vector3 force = Vector3.zero;

		float h = p.y - Datum.LocalSeaY;
		lastHeight = h; lastLift = 0f;
		float fwd = Vector3.Dot(rb.linearVelocity, root.forward);
		if (liftShare > 0f && fwd > 0f && h > 0f)
		{
			float lift = liftShare * rb.mass * Physics.gravity.magnitude * Mathf.Max(liftBySpeed.Evaluate(fwd), 0f) * Mathf.Max(liftByHeight.Evaluate(h), 0f);
			force += transform.up * lift; lastLift = lift;
		}
		if (airDrag > 0f) force -= v * v.magnitude * airDrag;
		if (sideDrag > 0f)
		{
			float vs = Vector3.Dot(v, root.right);
			force -= root.right * (vs * Mathf.Abs(vs) * sideDrag);
		}
		if (force.sqrMagnitude > 0f && !float.IsNaN(force.x)) rb.AddForceAtPosition(force, p);
		if (extraFloats == null) return;
		foreach (Transform t in extraFloats)
		{
			if (t == null) continue;
			Vector3 fp = t.position;
			float s = Mathf.Clamp01((extraFloatHeight * 0.5f - (fp.y - Datum.LocalSeaY)) / extraFloatHeight);
			if (s <= 0f) continue;
			Vector3 fv = rb.GetPointVelocity(fp);
			float u = Vector3.Dot(fv, t.forward), r = Vector3.Dot(fv, t.right), w = Vector3.Dot(fv, t.up);
			Vector3 drag = -(t.forward * u * Mathf.Abs(u) * extraFloatDrag.z + t.right * r * Mathf.Abs(r) * extraFloatDrag.x + t.up * w * Mathf.Abs(w) * extraFloatDrag.y) * extraFloatMass * s;
			drag = Vector3.ClampMagnitude(drag, extraFloatMass * 500f);
			Vector3 f = Vector3.up * (Mathf.Lerp(1.2f, 1000f, s) * 9.81f * extraFloatDisplacement) + drag;
			if (!float.IsNaN(f.x)) rb.AddForceAtPosition(f, fp);
		}
	}
}

public class DontDie : MonoBehaviour
{
	float _landed = -1f, _level, _drag = -1f;
	Rigidbody _rb;

	void Awake()
	{
		_rb = GetComponent<Rigidbody>();
		if (_rb != null) _drag = _rb.angularDamping;
	}

	void FixedUpdate()
	{
		if (_landed < 0f && transform.position.y - Datum.LocalSeaY < 3f) _landed = Time.time;
		if (_landed < 0f) return;
		bool level = Vector3.Dot(transform.up, Vector3.up) > 0.85f && Mathf.Abs(Vector3.Dot(transform.forward, Vector3.up)) < 0.15f;
		if (_rb != null && !_rb.isKinematic && Time.time - _landed > 1f)
		{
			if (_drag >= 0f) _rb.angularDamping = _drag;
			if (!level)
			{
				Vector3 w = _rb.angularVelocity; w.y = 0f;
				_rb.AddTorque(Vector3.Cross(transform.up, Vector3.up) * 6f - w * 2f, ForceMode.Acceleration);
			}
		}
		_level = level ? _level + Time.fixedDeltaTime : 0f;
		if ((_level > 3f && Time.time - _landed > 6f) || Time.time - _landed > 60f)
		{
			if (_rb != null && _drag >= 0f) _rb.angularDamping = _drag;
			Destroy(this);
		}
	}
}

public class Sweaty : MonoBehaviour
{
	static readonly AccessTools.FieldRef<Radar, float> _jam = AccessTools.FieldRefAccess<Radar, float>("jamAccumulation");
	static readonly AccessTools.FieldRef<Radar, List<Missile>> _guiding = AccessTools.FieldRefAccess<Radar, List<Missile>>("guidedMissiles");
	readonly List<ParticleSystem> _butt = new List<ParticleSystem>(), _head = new List<ParticleSystem>();
	Ship _ship;
	float _next, _panic, _was;
	Vector3 _lastPos;

	void Start()
	{
		_ship = GetComponent<Ship>();
		foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
			if (ps.name.StartsWith("haze_")) (ps.name.StartsWith("haze_mast") ? _head : _butt).Add(ps);
		if (_ship == null || _butt.Count + _head.Count == 0) { Destroy(this); return; }
		_lastPos = transform.position; _was = Time.time;
	}

	void Update()
	{
		if (Time.time < _next) return;
		_next = Time.time + 0.25f;
		float dt = Mathf.Max(Time.time - _was, 0.01f);
		Vector3 d = transform.position - _lastPos; d.y = 0f;
		float spd = d.magnitude / dt;
		_lastPos = transform.position; _was = Time.time;
		bool alive = !_ship.disabled;
		Cry(_butt, alive && spd > Plugin.SweatSpeed);
		Radar r = _ship.radar as Radar;
		bool sus = r != null && (_jam(r) > 0.05f || _guiding(r)?.Count > 0 || Baddies(r) >= Plugin.Overthinking);
		if (alive && (sus || Busy() >= Plugin.Overthinking)) _panic = Time.time + 8f;
		Cry(_head, alive && Time.time < _panic);
	}

	int Busy()
	{
		int n = 0;
		foreach (WeaponStation ws in _ship.weaponStations) if (ws != null && ws.GetStationTarget() != null) n++;
		return n;
	}

	int Baddies(Radar r)
	{
		int n = 0;
		foreach (Unit u in r.detectedTargets) if (u != null && !u.disabled && u.NetworkHQ != _ship.NetworkHQ) n++;
		return n;
	}

	static void Cry(List<ParticleSystem> l, bool on)
	{
		foreach (ParticleSystem ps in l)
		{
			if (ps == null) continue;
			if (on && !ps.isEmitting) ps.Play();
			else if (!on && ps.isEmitting) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
		}
	}
}
