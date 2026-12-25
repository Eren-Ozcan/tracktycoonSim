using System;

namespace TrackTycoon.Core.Workshop
{
    /// <summary>How likely a kart is to crash in a corner: the sharper the corner and the faster the kart, the likelier.</summary>
    public static class CrashRule
    {
        /// <param name="sharpness">1 for the tightest corner there is, less for wider ones.</param>
        /// <param name="speed">Share of the kart's top speed at which it enters the corner.</param>
        public static float Chance(WorkshopTuning tuning, float sharpness, float speed)
        {
            return tuning.CrashChance * MathF.Pow(Math.Clamp(sharpness, 0f, 1f), tuning.SharpnessPower) * (1f + Math.Clamp(speed, 0f, 1f));
        }

        public static float Damage(WorkshopTuning tuning, bool hasBarrier)
        {
            return tuning.CrashDamage * (hasBarrier ? tuning.BarrierDamageShare : 1f);
        }
    }
}
