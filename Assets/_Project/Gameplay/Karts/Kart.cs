using TrackTycoon.Core.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Karts
{
    /// <summary>
    /// A drivable kart. It obeys whatever <see cref="KartInput"/> it was last given and does not know
    /// whether an AI driver or a player gave it. The origin is on the ground between the wheels.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Kart : MonoBehaviour
    {
        const float RayStart = 0.4f;
        const float CentreOfMassHeight = 0.15f;
        const float MaxWheelAngle = 30f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] KartSettings settings;
        [SerializeField] Renderer paint;
        [Tooltip("Placed where the wheels touch the ground. The front pair comes first.")]
        [SerializeField] Transform[] wheels;

        Rigidbody body;
        Vector3[] wheelRest;
        Collider[] solidParts;
        KartInput input;
        float steer;
        Vector3 followed;
        RigidbodyInterpolation usualInterpolation;

        public KartSettings Settings => settings;
        public Vector3 Position => body.position;
        public Vector3 Forward => body.rotation * Vector3.forward;

        /// <summary>Speed out of the nose; negative when rolling backwards.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, Forward);

        /// <summary>True for a broken kart: nothing moves it but whoever fetches it.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>True while it does not drive by itself, because another computer or a tow rope says where it is.</summary>
        public bool IsFollowing => body.isKinematic;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            usualInterpolation = body.interpolation;
            solidParts = GetComponentsInChildren<Collider>(true);
            body.centerOfMass = Vector3.up * CentreOfMassHeight;
            wheelRest = new Vector3[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelRest[i] = transform.InverseTransformPoint(wheels[i].position);
            }
        }

        public void Drive(KartInput newInput) => input = newInput;

        /// <summary>Puts the kart somewhere else, standing still.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            followed = Vector3.zero;
            if (!IsFollowing)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            input = default;
            steer = 0f;
        }

        /// <summary>Goes where the same kart is on another computer instead of driving by itself.</summary>
        public void Follow(Vector3 position, Quaternion rotation)
        {
            body.isKinematic = true;
            // The physics would draw it between two places of its own.
            body.interpolation = RigidbodyInterpolation.None;
            if (Time.deltaTime > 0f)
            {
                followed = (position - transform.position) / Time.deltaTime;
            }

            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
        }

        /// <summary>Drives by itself again, and rolls on as fast as it came.</summary>
        public void StopFollowing()
        {
            if (IsFollowing && !IsHeld)
            {
                body.isKinematic = false;
                body.interpolation = usualInterpolation;
                body.linearVelocity = followed;
                input = default;
            }
        }

        /// <summary>Keeps the kart at this spot. It cannot be pushed away and never drives again.</summary>
        public void Hold(Vector3 position, Quaternion rotation)
        {
            IsHeld = true;
            Follow(position, rotation);
        }

        public bool IsSolid { get; private set; } = true;

        /// <summary>A kart on a tow rope passes through everything, so it neither gets caught nor blocks the road.</summary>
        public void SetSolid(bool isSolid)
        {
            IsSolid = isSolid;
            foreach (Collider part in solidParts)
            {
                part.enabled = isSolid;
            }
        }

        public void SetPaint(Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            paint.SetPropertyBlock(block);
        }

        void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            steer = Mathf.MoveTowards(steer, Mathf.Clamp(input.Steer, -1f, 1f), settings.Handling.SteerRate * deltaTime);

            int touching = 0;
            Vector3 groundNormal = Vector3.zero;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (ApplySuspension(i, out Vector3 normal))
                {
                    touching++;
                    groundNormal += normal;
                }
            }

            if (touching >= 2 && !IsFollowing)
            {
                ApplyTyres(groundNormal.normalized, deltaTime);
            }
        }

        bool ApplySuspension(int wheel, out Vector3 normal)
        {
            float travel = settings.Handling.SuspensionTravel;
            Vector3 up = body.rotation * Vector3.up;
            Vector3 origin = body.position + body.rotation * (wheelRest[wheel] + Vector3.up * RayStart);
            bool touches = Physics.Raycast(
                origin, -up, out RaycastHit hit, RayStart + travel, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            normal = hit.normal;

            float drop = touches ? hit.distance - RayStart : travel;
            Quaternion turn = Quaternion.Euler(0f, wheel < 2 ? steer * MaxWheelAngle : 0f, 0f);
            wheels[wheel].localRotation = turn;
            wheels[wheel].position = transform.TransformPoint(wheelRest[wheel] + Vector3.down * drop);
            if (!touches)
            {
                return false;
            }

            // At rest the spring is pressed in by exactly its travel and carries the kart's weight.
            float pressed = (travel - drop) / travel;
            float rising = Vector3.Dot(body.GetPointVelocity(origin), up);
            float push = pressed * Physics.gravity.magnitude - rising * settings.Handling.SuspensionDamping;
            if (push > 0f && !IsFollowing)
            {
                body.AddForceAtPosition(up * (push * body.mass / wheels.Length), origin);
            }

            return true;
        }

        void ApplyTyres(Vector3 groundNormal, float deltaTime)
        {
            KartSpecs specs = settings.Specs;
            Vector3 forward = Vector3.ProjectOnPlane(Forward, groundNormal).normalized;
            Vector3 right = Vector3.Cross(groundNormal, forward);
            float speed = Vector3.Dot(body.linearVelocity, forward);
            float slide = Vector3.Dot(body.linearVelocity, right);

            float speedChange = PedalSpeedChange(speed, deltaTime);
            float slideChange = Mathf.Clamp(-slide, -specs.Grip * deltaTime, specs.Grip * deltaTime);
            body.AddForce(forward * speedChange + right * slideChange, ForceMode.VelocityChange);

            // Turning faster than the tyres can carry would only spin the kart.
            float turnLimit = specs.Grip / Mathf.Max(Mathf.Abs(speed), 0.1f);
            float wantedTurn = Mathf.Clamp(speed * steer * specs.MaxCurvature, -turnLimit, turnLimit);
            float turnStep = settings.Handling.TurnResponse * deltaTime;
            float turnChange = wantedTurn - Vector3.Dot(body.angularVelocity, groundNormal);
            body.AddTorque(groundNormal * Mathf.Clamp(turnChange, -turnStep, turnStep), ForceMode.VelocityChange);
        }

        float PedalSpeedChange(float speed, float deltaTime)
        {
            KartSpecs specs = settings.Specs;
            float throttle = Mathf.Clamp(input.Throttle, -1f, 1f);
            float target;
            float rate;
            if (throttle > 0f)
            {
                target = specs.TopSpeed;
                rate = (speed < 0f ? specs.Braking : specs.Acceleration) * throttle;
            }
            else if (throttle < 0f)
            {
                bool rollingForward = speed > 0.1f;
                target = rollingForward ? 0f : -specs.ReverseSpeed;
                rate = (rollingForward ? specs.Braking : specs.Acceleration) * -throttle;
            }
            else
            {
                target = 0f;
                rate = settings.Handling.RollingResistance;
            }

            return Mathf.MoveTowards(speed, target, rate * deltaTime) - speed;
        }
    }
}
