using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>A switch on the lot that starts and stops the karts. Stands in for the day cycle until Step 4.</summary>
    public sealed class KartSwitch : MonoBehaviour
    {
        [SerializeField] BuildSite site;
        [SerializeField] Transform lever;
        [SerializeField] float leverAngle = 35f;

        public BuildSite Site => site;

        void Start()
        {
            site.RoadChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (site != null)
            {
                site.RoadChanged -= Refresh;
            }
        }

        void Refresh() => lever.localRotation = Quaternion.Euler(site.KartsAreDriving ? leverAngle : -leverAngle, 0f, 0f);
    }
}
