using TrackTycoon.Core.Building;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>The mark on the ground where one kart of the lot belongs. A kart on the rope is parked here.</summary>
    public sealed class ParkingPlace : Usable
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] LotWorkshop workshop;
        [SerializeField] int number;
        [Tooltip("Takes the colour of its kart.")]
        [SerializeField] Renderer mark;

        public LotWorkshop Workshop => workshop;
        public int Number => number;

        void Awake()
        {
            var paint = new MaterialPropertyBlock();
            paint.SetColor(BaseColor, KartFleet.ColorOf(number));
            mark.SetPropertyBlock(paint);
        }

        public override BuildRefusal Use(int player) => workshop.RequestPark(player, number);
    }
}
