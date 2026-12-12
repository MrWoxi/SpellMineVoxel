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
        private const float FullTurn = 2f * Mathf.PI;

        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform body;
        [SerializeField] private Transform hoverRoot;

        private Quaternion leftRest;
        private Quaternion rightRest;
        private Vector3 bodyRest;
        private Vector3 previousPosition;
        private float stridePhase;
        private float speed;
        private Vector3 hoverRest;
        private float hoverStartPhase;
        private float hoverPhase;

        private void Awake()
        {
            if (hoverRoot != null)
            {
                hoverRest = hoverRoot.localPosition;
                // Start near the bottom of the cycle with a small phase offset per instance.
                float phaseOffset = Mathf.Repeat(transform.position.x * .31f + transform.position.z * .57f, 0.5f);
                hoverStartPhase = -0.25f * FullTurn + phaseOffset;
                return;
            }

            if (leftLeg != null) leftRest = leftLeg.localRotation;
            if (rightLeg != null) rightRest = rightLeg.localRotation;
            if (body != null) bodyRest = body.localPosition;
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            hoverPhase = hoverStartPhase;
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector3 displacement = position - previousPosition;
            previousPosition = position;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            if (hoverRoot != null)
            {
                hoverPhase = Mathf.Repeat(hoverPhase + FullTurn * deltaTime / HoverCycleSeconds, FullTurn);
                float height = HoverCenter + HoverAmplitude * Mathf.Sin(hoverPhase);
                hoverRoot.localPosition = hoverRest + Vector3.up * height;
                return;
            }

            displacement.y = 0f;
            float distance = displacement.magnitude;
            speed = Mathf.Lerp(speed, distance / deltaTime, 1f - Mathf.Exp(-PoseResponse * deltaTime));
            if (speed < 0.01f)
                speed = 0f;

            // Drive the stride by distance traveled so blocked enemies ease into their idle pose.
            stridePhase = Mathf.Repeat(stridePhase + FullTurn * distance / StrideLength, FullTurn);
            float weight = Mathf.Clamp01(speed / FullStrideSpeed);
            float wave = Mathf.Sin(stridePhase);
            float angle = wave * weight * LegSwing;
            if (leftLeg != null) leftLeg.localRotation = leftRest * Quaternion.Euler(angle, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = rightRest * Quaternion.Euler(-angle, 0f, 0f);
            if (body != null)
            {
                var offset = new Vector3(wave * BodySway, Mathf.Abs(wave) * BodyLift, 0f);
                body.localPosition = bodyRest + offset * weight;
            }
        }

        private void OnDisable()
        {
            if (hoverRoot != null)
            {
                hoverRoot.localPosition = hoverRest;
                return;
            }

            speed = 0f;
            stridePhase = 0f;
            if (leftLeg != null) leftLeg.localRotation = leftRest;
            if (rightLeg != null) rightLeg.localRotation = rightRest;
            if (body != null) body.localPosition = bodyRest;
        }
    }
}
