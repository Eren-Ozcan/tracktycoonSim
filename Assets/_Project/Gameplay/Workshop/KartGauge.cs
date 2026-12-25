using TrackTycoon.Core.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>Two bars above a parked kart: what is left in the tank, and what is left of the kart.</summary>
    public sealed class KartGauge : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] LotWorkshop workshop;
        [SerializeField] int number;
        [Tooltip("Hidden while the kart is not in the garage.")]
        [SerializeField] GameObject visual;
        [Tooltip("Scaled along x; its origin is at the left end.")]
        [SerializeField] Transform fuel;
        [SerializeField] Transform strength;
        [SerializeField] Color good = new Color(0.25f, 0.7f, 0.35f);
        [SerializeField] Color warning = new Color(0.9f, 0.55f, 0.1f);

        KartRecord shown = new KartRecord { Fuel = -1f };

        void LateUpdate()
        {
            visual.SetActive(workshop.IsInGarage(number));
            KartRecord kart = workshop[number];
            if (kart.Equals(shown))
            {
                return;
            }

            shown = kart;
            Fill(fuel, kart.Fuel, kart.Fuel > workshop.Tuning.LowFuel);
            // One more crash would break it down.
            Fill(strength, 1f - kart.Damage, kart.Damage + workshop.Tuning.CrashDamage < 1f);
        }

        void Fill(Transform bar, float share, bool isGood)
        {
            bar.gameObject.SetActive(share > 0f);
            bar.localScale = new Vector3(share, 1f, 1f);
            var paint = new MaterialPropertyBlock();
            paint.SetColor(BaseColor, isGood ? good : warning);
            bar.GetComponentInChildren<Renderer>(true).SetPropertyBlock(paint);
        }
    }
}
