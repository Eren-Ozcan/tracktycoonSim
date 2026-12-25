using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace TrackTycoon.Visuals
{
    /// <summary>Sun, sky, haze and reflections of one part of the day.</summary>
    [Serializable]
    public struct Mood
    {
        public Vector3 SunAngles;
        public Color SunColor;
        public float SunIntensity;
        public Color SkyTop;
        public Color SkyMiddle;
        [Tooltip("Also the colour distant things fade into.")]
        public Color SkyHorizon;
        public float MiddleHeight;
        public Color Glow;
        [Range(0f, 1f)] public float GlowAmount;
        [Tooltip("Degrees around the sun.")]
        public float GlowNear;
        public float GlowWide;
        public Color Disc;
        public float DiscPower;
        public Color AmbientSky;
        public Color AmbientSides;
        public Color AmbientGround;
        public float FogStart;
        public float FogEnd;
        public Texture Reflection;

        public static Mood Blend(in Mood from, in Mood to, float t)
        {
            return new Mood
            {
                // By direction and not by angles, so the light passes overhead and never shines from below.
                SunAngles = Quaternion.LookRotation(Vector3.Slerp(Quaternion.Euler(from.SunAngles) * Vector3.forward, Quaternion.Euler(to.SunAngles) * Vector3.forward, t)).eulerAngles,
                SunColor = Color.Lerp(from.SunColor, to.SunColor, t),
                SunIntensity = Mathf.Lerp(from.SunIntensity, to.SunIntensity, t),
                SkyTop = Color.Lerp(from.SkyTop, to.SkyTop, t),
                SkyMiddle = Color.Lerp(from.SkyMiddle, to.SkyMiddle, t),
                SkyHorizon = Color.Lerp(from.SkyHorizon, to.SkyHorizon, t),
                MiddleHeight = Mathf.Lerp(from.MiddleHeight, to.MiddleHeight, t),
                Glow = Color.Lerp(from.Glow, to.Glow, t),
                GlowAmount = Mathf.Lerp(from.GlowAmount, to.GlowAmount, t),
                GlowNear = Mathf.Lerp(from.GlowNear, to.GlowNear, t),
                GlowWide = Mathf.Lerp(from.GlowWide, to.GlowWide, t),
                Disc = Color.Lerp(from.Disc, to.Disc, t),
                DiscPower = Mathf.Lerp(from.DiscPower, to.DiscPower, t),
                AmbientSky = Color.Lerp(from.AmbientSky, to.AmbientSky, t),
                AmbientSides = Color.Lerp(from.AmbientSides, to.AmbientSides, t),
                AmbientGround = Color.Lerp(from.AmbientGround, to.AmbientGround, t),
                FogStart = Mathf.Lerp(from.FogStart, to.FogStart, t),
                FogEnd = Mathf.Lerp(from.FogEnd, to.FogEnd, t),
                Reflection = t < 0.5f ? from.Reflection : to.Reflection,
            };
        }

        public readonly void Show(Light sun, Material sky)
        {
            sun.transform.rotation = Quaternion.Euler(SunAngles);
            sun.color = SunColor;
            sun.intensity = SunIntensity;
            sky.SetColor("_TopColor", SkyTop);
            sky.SetColor("_MiddleColor", SkyMiddle);
            sky.SetColor("_HorizonColor", SkyHorizon);
            sky.SetFloat("_MiddleHeight", MiddleHeight);
            sky.SetColor("_GlowColor", Glow);
            sky.SetFloat("_GlowAmount", GlowAmount);
            sky.SetFloat("_GlowNear", Mathf.Max(1f, GlowNear));
            sky.SetFloat("_GlowWide", Mathf.Max(1f, GlowWide));
            sky.SetColor("_DiscColor", Disc);
            sky.SetFloat("_DiscPower", DiscPower);
            sky.SetVector("_SunDirection", -sun.transform.forward);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientSides;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyHorizon;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            if (Reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = Reflection;
            }
        }
    }
}
