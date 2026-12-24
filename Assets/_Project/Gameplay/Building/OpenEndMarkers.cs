using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>Stands a marker at every end of the road that joins nothing yet.</summary>
    [RequireComponent(typeof(BuildSite))]
    public sealed class OpenEndMarkers : MonoBehaviour
    {
        [SerializeField] GameObject markerPrefab;

        readonly List<GameObject> markers = new List<GameObject>();
        BuildSite site;

        void Start()
        {
            site = GetComponent<BuildSite>();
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

        void Refresh()
        {
            List<TrackPort> ends = site.Validate().Issues
                .Where(issue => issue.Kind == TrackIssueKind.OpenEnd)
                .Select(issue => issue.Port)
                .ToList();
            while (markers.Count < ends.Count)
            {
                markers.Add(Instantiate(markerPrefab, transform));
            }

            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].SetActive(i < ends.Count);
                if (i < ends.Count)
                {
                    TrackPoint position = ends[i].Position;
                    markers[i].transform.localPosition = new Vector3(position.X, 0f, position.Z);
                    markers[i].transform.localRotation = Quaternion.Euler(0f, (int)ends[i].Side * 90f, 0f);
                }
            }
        }
    }
}
