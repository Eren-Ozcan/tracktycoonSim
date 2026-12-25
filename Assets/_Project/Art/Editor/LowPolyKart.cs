using TrackTycoon.Visuals;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>Lets the driver of the low-poly kart get out when it breaks down. Runs while LowPolyLot is being built.</summary>
    public static class LowPolyKart
    {
        public static void Dress()
        {
            using var open = new PrefabUtility.EditPrefabContentsScope(LowPolyLot.PrefabPath("Kart"));
            GameObject kart = open.prefabContentsRoot;
            kart.AddComponent<KartSeat>().SetUp(kart.transform.Find("Visual/KartDriver").gameObject);
        }
    }
}
