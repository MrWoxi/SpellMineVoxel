using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyLocomotionVisual : MonoBehaviour
    {
        private const float StrideLength = 1.6f;
        private const float FullStrideSpeed = 2.5f;
        private const float PoseResponse = 16f;
        private const float LegSwing = 28f;
        private const float BodyLift = 0.045f;
        private const float BodySway = 0.025f;
        private const float HoverCycleSeconds = 2.4f;
        private const float HoverCenter = 0.0375f;
        private const float HoverAmplitude = 0.0275f;
        private const float IdleCycleSeconds = 2.7f;
        private const float FullTurn = 2f * Mathf.PI;
        private const float FlinchDuration = 0.24f;
        private const float FlinchImpact = 0.045f;

        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform body;
        [SerializeField] private Transform hoverRoot;
        [SerializeField] private EnemyWeaponMotion weaponMotion;

        private EnemyAgent enemy;
        private Quaternion leftRest;
        private Quaternion rightRest;
        private Vector3 bodyRest;
        private Quaternion bodyRestRotation;
        private Vector3 previousPosition;
        private float stridePhase;
        private float speed;
        private float airWeight;
        private float landingWeight;
        private float fuseWeight;
        private bool wasAirborne;
        private Vector3 modelRest;
        private Quaternion modelRestRotation;
        private Vector3 hoverRest;
        private Quaternion hoverRestRotation;
        private float hoverStartPhase;
        private float hoverPhase;
        private float idlePhase;
        private double hitAt = double.NegativeInfinity;
        private Vector3 localHitAway;
        private bool detached;
        public bool IsFlinching => isActiveAndEnabled && Time.timeAsDouble - hitAt < FlinchDuration;

        private void Awake()
        {
            enemy = GetComponent<EnemyAgent>();
            if (visualRoot != null)
            {
                modelRest = visualRoot.localPosition;
                modelRestRotation = visualRoot.localRotation;
            }
            if (hoverRoot != null)
            {
                hoverRest = hoverRoot.localPosition;
                hoverRestRotation = hoverRoot.localRotation;
                // Start near the bottom of the cycle with a small phase offset per instance.
                float phaseOffset = Mathf.Repeat(transform.position.x * .31f + transform.position.z * .57f, 0.5f);
                hoverStartPhase = -0.25f * FullTurn + phaseOffset;
                return;
            }

            if (leftLeg != null) leftRest = leftLeg.localRotation;
            if (rightLeg != null) rightRest = rightLeg.localRotation;
            if (body != null)
            {
                bodyRest = body.localPosition;
                bodyRestRotation = body.localRotation;
            }
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            hoverPhase = hoverStartPhase;
            idlePhase = Mathf.Repeat(transform.position.x * 0.79f + transform.position.z * 1.37f, FullTurn);
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector3 displacement = position - previousPosition;
            previousPosition = position;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            displacement.y = 0f;
            float distance = displacement.magnitude;
            float blend = 1f - Mathf.Exp(-PoseResponse * deltaTime);
            speed = Mathf.Lerp(speed, distance / deltaTime, blend);
            if (speed < 0.01f)
                speed = 0f;

            bool airborne = enemy != null && enemy.IsInitialized && (enemy.IsJumping || !enemy.IsGrounded);
            airWeight = Mathf.Lerp(airWeight, airborne ? 1f : 0f, blend);
            landingWeight = wasAirborne && !airborne ? airWeight : Mathf.MoveTowards(landingWeight, 0f, deltaTime * 6f);
            fuseWeight = Mathf.Lerp(fuseWeight, enemy != null && enemy.IsArmed ? 1f : 0f, blend);
            wasAirborne = airborne;
            idlePhase = Mathf.Repeat(idlePhase + FullTurn * deltaTime / IdleCycleSeconds, FullTurn);

            float weight = Mathf.Clamp01(speed / FullStrideSpeed);
            float attack = weaponMotion != null ? weaponMotion.BodyPose : 0f;
            if (hoverRoot != null)
            {
                AnimateHover(weight, attack, deltaTime);
                return;
            }

            if (!airborne)
                stridePhase = Mathf.Repeat(stridePhase + FullTurn * distance / StrideLength, FullTurn);
            AnimateLegsAndBody(weight, attack);
            if (visualRoot != null) SetModelPose(visualRoot, modelRest, modelRestRotation);
        }

        private void AnimateHover(float speedWeight, float attack, float deltaTime)
        {
            hoverPhase = Mathf.Repeat(hoverPhase + FullTurn * deltaTime / HoverCycleSeconds, FullTurn);
            float height = HoverCenter + HoverAmplitude * Mathf.Sin(hoverPhase);
            height += 0.055f * airWeight - 0.05f * landingWeight;
            Vector3 angle = new Vector3(3f * speedWeight - 12f * airWeight + 5f * attack,
                7f * attack, 1.7f * Mathf.Sin(idlePhase));
            SetModelPose(hoverRoot, hoverRest + Vector3.up * height,
                hoverRestRotation * Quaternion.Euler(angle));
        }

        internal void PlayHit(Vector3 point)
        {
            if (!isActiveAndEnabled || detached) return;
            localHitAway = transform.InverseTransformDirection(DirectionAwayFrom(point));
            hitAt = Time.timeAsDouble;
        }

        private void SetModelPose(Transform model, Vector3 position, Quaternion rotation)
        {
            if (IsFlinching)
            {
                float elapsed = (float)(Time.timeAsDouble - hitAt);
                float recoil = elapsed < FlinchImpact
                    ? Mathf.SmoothStep(0f, 1f, elapsed / FlinchImpact)
                    : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(FlinchImpact, FlinchDuration, elapsed));
                position += recoil * (localHitAway * 0.115f - Vector3.up * 0.045f);
                Vector3 tiltAxis = Vector3.Cross(Vector3.up, localHitAway);
                rotation = Quaternion.AngleAxis(16f * recoil, tiltAxis) * rotation;
            }
            model.SetLocalPositionAndRotation(position, rotation);
        }

        internal void DetachForDeath(Vector3 point, AudioClip deathClip)
        {
            Transform model = hoverRoot != null ? hoverRoot : visualRoot;
            if (detached || model == null || model == transform || !model.IsChildOf(transform)) return;

            detached = true;
            weaponMotion?.FreezePose();
            if (TryGetComponent(out BomberVisual bomber)) bomber.Extinguish();
            Vector3 away = DirectionAwayFrom(point);
            model.SetParent(transform.parent, worldPositionStays: true);
            var death = model.gameObject.AddComponent<EnemyDeathVisual>();
            death.Begin(away, enemy != null ? enemy.WorldMask : 0, deathClip);
        }

        private Vector3 DirectionAwayFrom(Vector3 point)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - point, Vector3.up);
            if (!float.IsFinite(away.sqrMagnitude) || away.sqrMagnitude < 0.01f) return -transform.forward;
            return away.normalized;
        }

        private void AnimateLegsAndBody(float speedWeight, float attack)
        {
            // Drive the stride by distance traveled so blocked enemies ease into their idle pose.
            float braceWeight = Mathf.Max(Mathf.Abs(attack), fuseWeight);
            float walkWeight = speedWeight * (1f - airWeight) * (1f - braceWeight);
            float idleWeight = (1f - walkWeight) * (1f - airWeight) * (1f - braceWeight);
            float wave = Mathf.Sin(stridePhase);
            float swing = wave * walkWeight * LegSwing;
            float brace = attack * 12f + fuseWeight * 14f;
            float landing = landingWeight * 13f;
            if (leftLeg != null)
                leftLeg.localRotation = leftRest * Quaternion.Euler(swing - 39f * airWeight - landing - brace, 0f, braceWeight * 5f);
            if (rightLeg != null)
                rightLeg.localRotation = rightRest * Quaternion.Euler(-swing - 23f * airWeight - landing + brace, 0f, -braceWeight * 5f);
            if (body != null)
            {
                float breath = Mathf.Sin(idlePhase);
                float height = Mathf.Abs(wave) * BodyLift * walkWeight + breath * 0.022f * idleWeight;
                height += 0.04f * airWeight - 0.09f * landingWeight - 0.07f * fuseWeight;
                var offset = new Vector3(wave * BodySway * walkWeight, height, attack * 0.055f);
                var angle = new Vector3(5f * walkWeight - 16f * airWeight + 9f * landingWeight +
                    14f * attack + 17f * fuseWeight, 17f * attack, 2f * breath * idleWeight - 4f * wave * walkWeight);
                body.SetLocalPositionAndRotation(bodyRest + offset, bodyRestRotation * Quaternion.Euler(angle));
            }
        }

        private void OnDisable()
        {
            if (detached) return;
            speed = 0f;
            stridePhase = 0f;
            airWeight = landingWeight = fuseWeight = 0f;
            wasAirborne = false;
            hitAt = double.NegativeInfinity;
            if (hoverRoot != null)
            {
                hoverRoot.SetLocalPositionAndRotation(hoverRest, hoverRestRotation);
                return;
            }
            if (visualRoot != null) visualRoot.SetLocalPositionAndRotation(modelRest, modelRestRotation);
            if (leftLeg != null) leftLeg.localRotation = leftRest;
            if (rightLeg != null) rightLeg.localRotation = rightRest;
            if (body != null) body.SetLocalPositionAndRotation(bodyRest, bodyRestRotation);
        }
    }
}
