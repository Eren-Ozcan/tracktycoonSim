using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>
    /// Smoke over a kart that waits for a tow, whether it is broken or has run dry, so that it is seen from the
    /// other end of the lot. Only looks: where a kart is, is read from the workshop.
    /// </summary>
    [RequireComponent(typeof(Kart))]
    public sealed class KartSmoke : MonoBehaviour
    {
        [SerializeField] ParticleSystem smoke;

        Kart kart;
        LotWorkshop workshop;

        void Awake()
        {
            kart = GetComponent<Kart>();
            // Test tracks have karts, but not all of them a workshop.
            workshop = GetComponentInParent<LotWorkshop>();
        }

        void LateUpdate()
        {
            int number = workshop != null ? workshop.Fleet.NumberOf(kart) : ToolRecord.NoKart;
            bool waits = number != ToolRecord.NoKart && workshop[number].Place == KartPlace.Stranded;
            if (waits == smoke.isEmitting)
            {
                return;
            }

            if (waits)
            {
                smoke.Play();
            }
            else
            {
                // What is in the air already drifts away.
                smoke.Stop();
            }
        }
    }
}
