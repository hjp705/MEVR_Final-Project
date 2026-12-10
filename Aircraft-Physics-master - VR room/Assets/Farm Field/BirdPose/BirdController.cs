using UnityEngine;
using UnityEngine.Events;

namespace BirdPose
{
    /// <summary>
    /// Simple arcade flight model driven by FlightGestureController.
    /// Put this on an empty "BirdRoot" and make your bird model a CHILD of it (assign it to 'visual').
    /// The model's forward must point along +Z (rotate the child if it doesn't).
    /// </summary>
    public class BirdController : MonoBehaviour
    {
        public FlightGestureController input;

        [Tooltip("Your bird model (child). It gets roll + pitch; the root gets the heading. Optional.")]
        public Transform visual;

        [Header("Speed")]
        public float cruiseSpeed = 9f;
        public float dashSpeedMultiplier = 1.8f;
        public float diveSpeedBonus = 0.3f;

        [Header("Turning")]
        public float maxTurnRateDeg = 75f;

        [Header("Vertical")]
        [Tooltip("Upward speed gained by a full-strength flap (m/s).")]
        public float flapLift = 6f;
        public float gravity = 9f;
        [Tooltip("Fraction of gravity that still applies when the wings are fully open (gliding).")]
        [Range(0f, 1f)] public float glideSinkFactor = 0.2f;
        public float diveAcceleration = 14f;
        public float pullUpAcceleration = 4f;
        public float maxRiseSpeed = 9f;
        public float maxFallSpeed = 14f;
        public float minAltitude = 1f;
        public float maxAltitude = 60f;

        [Header("Visual tilt")]
        public float maxRollDeg = 40f;
        public float maxPitchDeg = 35f;
        public float visualSmoothing = 8f;

        [Header("Animation (optional)")]
        public Animator animator;
        public string flapTrigger = "Flap";
        public UnityEvent<float> onFlap;

        float yaw, vy, rollDeg, pitchDeg;
        bool hasFlapTrigger;
        bool flightActive;

        [Header("Ready Gate")]
        [Tooltip("Wait until Python pose server is sending and a person is detected before flying.")]
        public bool requirePoseReady = true;

        void Start()
        {
            if (input == null) input = FindFirstObjectByType<FlightGestureController>();
            yaw = transform.eulerAngles.y;

            if (animator != null && !string.IsNullOrEmpty(flapTrigger))
            {
                foreach (var p in animator.parameters)
                {
                    if (p.name == flapTrigger && p.type == AnimatorControllerParameterType.Trigger)
                    {
                        hasFlapTrigger = true;
                        break;
                    }
                }
                if (!hasFlapTrigger)
                    Debug.LogWarning($"[BirdController] Animator has no Trigger parameter named '{flapTrigger}'.");
            }
        }

        void OnEnable()
        {
            if (input == null) input = FindFirstObjectByType<FlightGestureController>();
            if (input != null) input.OnFlap += HandleFlap;
        }

        void OnDisable()
        {
            if (input != null) input.OnFlap -= HandleFlap;
        }

        void HandleFlap(float strength)
        {
            if (!flightActive) return;
            vy = Mathf.Min(vy + flapLift * Mathf.Lerp(0.6f, 1f, strength), maxRiseSpeed);
            if (hasFlapTrigger) animator.SetTrigger(flapTrigger);
            onFlap?.Invoke(strength);
        }

        public void StopFlight()
        {
            flightActive = false;
            vy = rollDeg = pitchDeg = 0f;
        }

        public void SetHeading(float heading)
        {
            yaw = heading;
            transform.rotation = Quaternion.Euler(pitchDeg, yaw, rollDeg);
        }

        // Called by the farm round's bird driver so only one controller moves BirdRoot.
        public void StepFlight(float dt)
        {
            if (input == null) return;

            if (requirePoseReady && (input.tracker == null || !input.tracker.PersonPresent))
            {
                StopFlight();
                return;
            }

            if (!flightActive)
            {
                yaw = transform.eulerAngles.y;
                flightActive = true;
            }

            float bank = input.Bank;
            float pitch = input.Pitch;       // + = dive
            float spread = input.WingSpread;
            float dash = input.Dash;

            // heading
            yaw += bank * maxTurnRateDeg * dt;

            // vertical speed: wings open = glide, closed = fall faster, lean forward = dive
            vy -= gravity * Mathf.Lerp(1f, glideSinkFactor, spread) * dt;
            if (pitch > 0f) vy -= pitch * diveAcceleration * dt;
            else vy += -pitch * pullUpAcceleration * dt;
            vy = Mathf.Clamp(vy, -maxFallSpeed, maxRiseSpeed);

            // forward speed
            float speed = cruiseSpeed * Mathf.Lerp(1f, dashSpeedMultiplier, dash) * (1f + diveSpeedBonus * Mathf.Max(0f, pitch));

            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 pos = transform.position + (fwd * speed + Vector3.up * vy) * dt;

            if (pos.y < minAltitude)
            {
                pos.y = minAltitude;
                if (vy < 0f) vy = 0f;
            }
            else if (pos.y > maxAltitude)
            {
                pos.y = maxAltitude;
                if (vy > 0f) vy = 0f;
            }
            transform.position = pos;

            // visual tilt
            float k = 1f - Mathf.Exp(-visualSmoothing * dt);
            rollDeg = Mathf.Lerp(rollDeg, -bank * maxRollDeg, k);                 // lean right => right wing down
            pitchDeg = Mathf.Lerp(pitchDeg, Mathf.Clamp(-vy * 2.5f, -maxPitchDeg, maxPitchDeg), k);

            if (visual != null)
            {
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                visual.localRotation = Quaternion.Euler(pitchDeg, 0f, rollDeg);
            }
            else
            {
                transform.rotation = Quaternion.Euler(pitchDeg, yaw, rollDeg);
            }
        }
    }
}
