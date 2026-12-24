using System;
using TrackTycoon.Core.Day;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>Lets the light tell day from evening. Only looks; no rule depends on it.</summary>
    public sealed class DayLight : MonoBehaviour
    {
        [Serializable]
        struct Mood
        {
            public Vector3 SunAngles;
            public Color SunColor;
            public float SunIntensity;
            public Color SkyTop;
            [Tooltip("Also the colour distant things fade into.")]
            public Color SkyHorizon;
            public Color AmbientSky;
            public Color AmbientSides;
            public Color AmbientGround;
        }

        [SerializeField] DayManager day;
        [SerializeField] Light sun;
        [SerializeField] Light[] lamps;
        [SerializeField] Material skybox;
        [SerializeField] Mood daytime;
        [SerializeField] Mood evening;
        [SerializeField] float fadeSeconds = 4f;

        static readonly int TopColor = Shader.PropertyToID("_TopColor");
        static readonly int HorizonColor = Shader.PropertyToID("_HorizonColor");

        float brightness;
        Material sky;

        void Start()
        {
            // A copy, so that playing never changes the asset.
            sky = new Material(skybox);
            RenderSettings.skybox = sky;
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
            sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(evening.SunAngles), Quaternion.Euler(daytime.SunAngles), t);
            sun.color = Color.Lerp(evening.SunColor, daytime.SunColor, t);
            sun.intensity = Mathf.Lerp(evening.SunIntensity, daytime.SunIntensity, t);
            RenderSettings.ambientSkyColor = Color.Lerp(evening.AmbientSky, daytime.AmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(evening.AmbientSides, daytime.AmbientSides, t);
            RenderSettings.ambientGroundColor = Color.Lerp(evening.AmbientGround, daytime.AmbientGround, t);
            Color horizon = Color.Lerp(evening.SkyHorizon, daytime.SkyHorizon, t);
            RenderSettings.fogColor = horizon;
            sky.SetColor(HorizonColor, horizon);
            sky.SetColor(TopColor, Color.Lerp(evening.SkyTop, daytime.SkyTop, t));
            foreach (Light lamp in lamps)
            {
                lamp.enabled = t < 0.5f;
            }
        }
    }
}
