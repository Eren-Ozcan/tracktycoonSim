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
        const int MoodLevels = 3;
        const float MoodLevelHeight = 0.34f;

        MeshRenderer moodRenderer;
        float speed;
        float walked;
        bool isHappy;

        public bool HasArrived { get; private set; }
        public bool ShowsMood => mood.gameObject.activeSelf;

        void Awake()
        {
            speed = walkSpeed;
            moodRenderer = mood.GetComponent<MeshRenderer>();
            mood.gameObject.SetActive(false);
        }

        /// <summary>Counted instead of random, so that two of a kind in a row never look the same.</summary>
        public void Wear(int number)
        {
            if (looks.Length > 0)
            {
                look.sharedMesh = looks[number % looks.Length];
            }
        }

        /// <summary>Those who leave together came one after another, so their moods hang at different heights.</summary>
        public void HangMood(int number) => mood.transform.localPosition += Vector3.up * (number % MoodLevels * MoodLevelHeight);

        public void WalkTo(Vector3 target, Vector3 facing)
        {
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, target, speed * Time.deltaTime);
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
                default: return "Harika!";
            }
        }
    }
}
