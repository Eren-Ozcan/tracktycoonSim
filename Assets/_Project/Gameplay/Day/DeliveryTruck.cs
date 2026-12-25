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

        public bool IsBusy { get; private set; }

        void Awake()
        {
            transform.SetPositionAndRotation(away.position, away.rotation);
            body.SetActive(false);
        }

        public void Deliver(IEnumerable<TrackPieceType> pieces)
        {
            foreach (TrackPieceType type in pieces)
            {
                load.Enqueue(type);
            }

            if (load.Count > 0 && !IsBusy)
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
            while (load.Count > 0)
            {
                yield return MoveTo(stop.position);
                while (load.Count > 0)
                {
                    yield return new WaitForSeconds(unloadSeconds);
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
