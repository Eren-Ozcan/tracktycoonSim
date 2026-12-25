using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Day;
using UnityEngine;

namespace TrackTycoon.Visuals
{
    /// <summary>Lets the light tell day from evening. Only looks; no rule depends on it.</summary>
    public sealed class DayLight : MonoBehaviour
    {
        [SerializeField] DayManager day;
        [SerializeField] Light sun;
        [Tooltip("Everything that shines in the evening only.")]
        [SerializeField] GameObject lamps;
        [SerializeField] Material skybox;
        [SerializeField] Mood daytime;
        [SerializeField] Mood evening;
        [SerializeField] float fadeSeconds = 4f;

        float brightness;
        Material sky;

        public void SetUp(DayManager dayManager, Light sunLight, GameObject eveningLamps, Material skyMaterial, Mood daytimeMood, Mood eveningMood)
        {
            day = dayManager;
            sun = sunLight;
            lamps = eveningLamps;
            skybox = skyMaterial;
            daytime = daytimeMood;
            evening = eveningMood;
        }

        void Start()
        {
            // A copy, so that playing never changes the asset.
            sky = new Material(skybox);
            brightness = Target;
            Show();
        }

        void OnDestroy() => Destroy(sky);

        void Update()
        {
            float next = Mathf.MoveTowards(brightness, Target, Time.deltaTime / fadeSeconds);
            if (next != brightness)
            {
                brightness = next;
                Show();
            }
        }

        float Target => day.Phase == DayPhase.Evening ? 0f : 1f;

        void Show()
        {
            float t = Mathf.SmoothStep(0f, 1f, brightness);
            Mood.Blend(evening, daytime, t).Show(sun, sky);
            // Two reflections cannot be mixed, so they change places while there is nothing of them to see.
            RenderSettings.reflectionIntensity = Mathf.Abs(2f * t - 1f);
            lamps.SetActive(t < 0.5f);
        }
    }
}
