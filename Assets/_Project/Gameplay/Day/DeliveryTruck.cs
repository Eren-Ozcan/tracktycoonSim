using System.Collections;
using System.Collections.Generic;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>Brings ordered pieces to the lot, piles them up by type beside itself and drives off again.</summary>
    public sealed class DeliveryTruck : MonoBehaviour
    {
        [SerializeField] BuildSite site;
        [Tooltip("Everything that is seen of the truck; hidden while it is away.")]
        [SerializeField] GameObject body;
        [Tooltip("Where the truck comes onto the lot.")]
        [SerializeField] Transform away;
        [Tooltip("Where the truck stops to unload.")]
        [SerializeField] Transform stop;
        [Tooltip("Middle of the first pile. The next types follow along its right side.")]
        [SerializeField] Transform firstPile;
        [SerializeField] float pileSpacing = 1.5f;
        [SerializeField] float speed = 8f;
        [SerializeField] float unloadSeconds = 0.4f;

        readonly Queue<TrackPieceType> load = new Queue<TrackPieceType>();
        int barriers;

        /// <summary>What has not been unloaded yet.</summary>
        internal IEnumerable<TrackPieceType> Load => load;
        internal int Barriers => barriers;

        public bool IsBusy { get; private set; }

        void Awake()
        {
            transform.SetPositionAndRotation(away.position, away.rotation);
            body.SetActive(false);
        }

        bool IsLoaded => load.Count + barriers > 0;

        public void Deliver(IEnumerable<TrackPieceType> pieces, int newBarriers = 0)
        {
            barriers += newBarriers;
            foreach (TrackPieceType type in pieces)
            {
                load.Enqueue(type);
            }

            if (IsLoaded && !IsBusy)
            {
                StartCoroutine(Drive());
            }
        }

        /// <summary>Shows or hides a truck that only follows the host's.</summary>
        internal void Mirror(bool isBusy)
        {
            IsBusy = isBusy;
            body.SetActive(isBusy);
        }

        IEnumerator Drive()
        {
            IsBusy = true;
            body.SetActive(true);
            // Anything ordered while the truck is on its way goes along, so nothing is ever left behind.
            while (IsLoaded)
            {
                yield return MoveTo(stop.position);
                while (IsLoaded)
                {
                    yield return new WaitForSeconds(unloadSeconds);
                    if (load.Count == 0)
                    {
                        barriers--;
                        site.AddBarrier();
                        continue;
                    }

                    TrackPieceType type = load.Dequeue();
                    site.AddLoose(type, firstPile.position + firstPile.right * ((int)type * pileSpacing), firstPile.eulerAngles.y);
                }

                yield return new WaitForSeconds(unloadSeconds);
                yield return MoveTo(away.position);
            }

            body.SetActive(false);
            IsBusy = false;
        }

        IEnumerator MoveTo(Vector3 target)
        {
            while (transform.position != target)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                yield return null;
            }
        }
    }
}
