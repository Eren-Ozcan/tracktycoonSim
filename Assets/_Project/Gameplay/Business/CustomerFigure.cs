using TrackTycoon.Core.Business;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>What is seen of a customer. Walks to where it is told and shows its mood on the way out.</summary>
    public sealed class CustomerFigure : MonoBehaviour
    {
        const float StepHeight = 0.06f;
        const float StepsPerMetre = 1.4f;
        const float JumpHeight = 0.35f;
        const float JumpsPerSecond = 1.6f;
        const float TurnSpeed = 540f;

        [SerializeField] Transform body;
        [SerializeField] TextMesh mood;
        [Tooltip("Dark strip behind the mood text, so that it can be read against the sky.")]
        [SerializeField] Transform plate;
        [Tooltip("Optional: customers of this type take turns with these looks.")]
        [SerializeField] MeshFilter look;
        [SerializeField] Mesh[] looks;
        [SerializeField] float walkSpeed = 2.2f;
        [SerializeField] float sadWalkSpeed = 1.3f;
        [SerializeField] Color happyColor = new Color(0.2f, 0.75f, 0.3f);
        [SerializeField] Color sadColor = new Color(0.85f, 0.25f, 0.2f);

        const float PlatePadding = 0.09f;
        const float MoodRiseSpeed = 2f;

        MeshRenderer moodRenderer;
        float speed;
        float walked;
        bool isHappy;
        bool appears;
        Vector3 moodRest;
        float moodLift;

        public bool HasArrived { get; private set; }
        public bool ShowsMood => mood.gameObject.activeSelf;

        void Awake()
        {
            speed = walkSpeed;
            moodRenderer = mood.GetComponent<MeshRenderer>();
            moodRest = mood.transform.localPosition;
            mood.gameObject.SetActive(false);
        }

        public void Wear(int number)
        {
            if (looks.Length > 0)
            {
                look.sharedMesh = looks[number % looks.Length];
            }
        }

        /// <summary>Stands at once where it is told to go next, for somebody who comes to see a lot full of customers.</summary>
        public void Appear() => appears = true;

        /// <summary>Middle of the mood text while nothing makes it rise, in world space.</summary>
        public Vector3 MoodCentre => transform.TransformPoint(moodRest) + Vector3.up * moodRenderer.localBounds.center.y;

        /// <summary>Half the size of the strip behind the mood text.</summary>
        public Vector2 MoodExtents
        {
            get
            {
                Vector3 letters = moodRenderer.localBounds.extents;
                return new Vector2(letters.x + PlatePadding, letters.y + PlatePadding * 0.5f);
            }
        }

        /// <summary>Lets the mood text rise over nearer ones, or sink back when they are gone.</summary>
        public void LiftMood(float height)
        {
            moodLift = Mathf.MoveTowards(moodLift, height, MoodRiseSpeed * Time.deltaTime);
            mood.transform.localPosition = moodRest + Vector3.up * moodLift;
        }

        public void WalkTo(Vector3 target, Vector3 facing)
        {
            Vector3 before = transform.position;
            transform.position = appears ? target : Vector3.MoveTowards(before, target, speed * Time.deltaTime);
            appears = false;
            HasArrived = transform.position == target;
            Vector3 heading = HasArrived ? facing : target - before;
            heading.y = 0f;
            if (heading != Vector3.zero)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), TurnSpeed * Time.deltaTime);
            }

            walked += Vector3.Distance(before, transform.position);
            float height = isHappy
                ? Mathf.Abs(Mathf.Sin(Time.time * JumpsPerSecond * Mathf.PI)) * JumpHeight
                : Mathf.Abs(Mathf.Sin(walked * StepsPerMetre * Mathf.PI)) * StepHeight;
            body.localPosition = Vector3.up * height;
        }

        public void Show(Verdict verdict)
        {
            isHappy = verdict.IsHappy;
            speed = isHappy ? walkSpeed : sadWalkSpeed;
            mood.text = Describe(verdict.Complaint);
            mood.color = isHappy ? happyColor : sadColor;
            mood.gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            if (!ShowsMood)
            {
                return;
            }

            Bounds letters = moodRenderer.localBounds;
            plate.localPosition = letters.center + Vector3.forward * 0.02f;
            plate.localScale = new Vector3(letters.size.x + 2f * PlatePadding, letters.size.y + PlatePadding, 1f);
            if (Camera.main != null)
            {
                mood.transform.rotation = Quaternion.LookRotation(mood.transform.position - Camera.main.transform.position);
            }
        }

        // Texts move to localization in Step 8.
        public static string Describe(Complaint complaint)
        {
            switch (complaint)
            {
                case Complaint.TooHard: return "Çok zor";
                case Complaint.TooEasy: return "Çok kolay";
                case Complaint.TooSlow: return "Çok yavaş";
                case Complaint.WaitedTooLong: return "Çok bekledim";
                case Complaint.BrokeDown: return "Kart bozuldu";
                default: return "Harika!";
            }
        }
    }
}
