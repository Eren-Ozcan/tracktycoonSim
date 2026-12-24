using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Business;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>Gives every customer a figure and sends it to where the customer's state says it belongs.</summary>
    public sealed class CustomerCrowd : MonoBehaviour
    {
        [SerializeField] LotBusiness business;
        [SerializeField] KartPark park;
        [Tooltip("One for each customer type, in the order of the enum.")]
        [SerializeField] CustomerFigure[] figurePrefabs;
        [Tooltip("Where customers come from and go to.")]
        [SerializeField] Transform gate;
        [Tooltip("First place in the queue; it looks at the booth and the queue grows behind it.")]
        [SerializeField] Transform queue;
        [Tooltip("First place for ticket holders; the next ones stand to its right.")]
        [SerializeField] Transform waiting;
        [SerializeField] float spacing = 1.2f;

        readonly Dictionary<Customer, CustomerFigure> figures = new Dictionary<Customer, CustomerFigure>();
        int[] welcomed;

        void Awake() => welcomed = new int[figurePrefabs.Length];

        void OnEnable() => business.CustomerArrived += Welcome;

        void OnDisable() => business.CustomerArrived -= Welcome;

        void Welcome(Customer customer)
        {
            int type = (int)customer.Type;
            CustomerFigure figure = Instantiate(figurePrefabs[type], gate.position, gate.rotation, transform);
            figure.HangMood(welcomed.Sum());
            figure.Wear(welcomed[type]++);
            figures.Add(customer, figure);
        }

        void Update()
        {
            int queued = 0;
            int holders = 0;
            foreach (Customer customer in business.Customers)
            {
                CustomerFigure figure = figures[customer];
                switch (customer.State)
                {
                    case CustomerState.Queueing:
                        figure.WalkTo(queue.position - queue.forward * (spacing * queued++), queue.forward);
                        break;
                    case CustomerState.HasTicket:
                        figure.WalkTo(waiting.position + waiting.right * (spacing * holders++), waiting.forward);
                        break;
                    case CustomerState.Seated:
                        GetIn(figure, park[customer.Kart]);
                        break;
                    case CustomerState.Driving:
                        figure.gameObject.SetActive(false);
                        // Gets out where the kart is parked.
                        figure.transform.position = park[customer.Kart].transform.position;
                        break;
                }
            }

            foreach (KeyValuePair<Customer, CustomerFigure> pair in figures.Where(pair => pair.Key.State == CustomerState.Leaving).ToList())
            {
                SendHome(pair.Key, pair.Value);
            }
        }

        static void GetIn(CustomerFigure figure, ParkedKart kart)
        {
            if (figure.gameObject.activeSelf)
            {
                figure.WalkTo(kart.transform.position, kart.transform.forward);
                if (figure.HasArrived)
                {
                    figure.gameObject.SetActive(false);
                    kart.ShowDriver(true);
                }
            }
        }

        void SendHome(Customer customer, CustomerFigure figure)
        {
            if (!figure.gameObject.activeSelf)
            {
                // Back from the track.
                figure.gameObject.SetActive(true);
            }

            if (customer.Verdict.HasValue && !figure.ShowsMood)
            {
                figure.Show(customer.Verdict.Value);
            }

            figure.WalkTo(gate.position, gate.forward);
            if (figure.HasArrived)
            {
                figures.Remove(customer);
                Destroy(figure.gameObject);
            }
        }
    }
}
