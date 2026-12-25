using TrackTycoon.Gameplay.Session;
using TrackTycoon.Visuals;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>
    /// The other players of the low-poly lot: a variant of the grey player in which only "Visual" differs. The grey
    /// player stays as it is for BuildLot.
    /// </summary>
    public static class LowPolyPlayer
    {
        const string GreyPath = "Assets/_Project/Prefabs/Players/Player.prefab";
        const string Name = "Player";

        /// <summary>Makes the variant and lets the open scene use it. Runs while LowPolyLot is being built.</summary>
        public static void Dress()
        {
            LowPolyLot.SaveVariant(GreyPath, Name, player =>
            {
                Transform visual = player.transform.Find("Visual");
                LowPolyLot.HideRenderers(visual.gameObject);
                StaffPose.Pose stand = Pose("Stand");
                MeshRenderer body = LowPolyLot.AddMesh(visual, stand.Body.name);
                body.name = "Staff";
                MeshRenderer shirt = LowPolyLot.AddMesh(visual, stand.Shirt.name);
                shirt.name = "Staff Shirt";
                visual.gameObject.AddComponent<StaffPose>().SetUp(
                    body.GetComponent<MeshFilter>(), shirt.GetComponent<MeshFilter>(), stand,
                    Pose("Carry"), Pose("CarryLeft"), Pose("CarryRight"), Pose("CarryBarrier"), Pose("Hold"), Pose("Sit"));
                LowPolyLot.Set(player.GetComponent<PlayerBody>(), "shirt", shirt);
            });
            var variant = AssetDatabase.LoadAssetAtPath<NetworkObject>(LowPolyLot.PrefabPath(Name));
            // The network gives the variant its own id when it is imported, but only in memory. Kept in the file as well.
            PrefabUtility.RecordPrefabInstancePropertyModifications(variant);
            PrefabUtility.SavePrefabAsset(variant.gameObject);
            variant = AssetDatabase.LoadAssetAtPath<NetworkObject>(LowPolyLot.PrefabPath(Name));
            LowPolyLot.Set(Object.FindFirstObjectByType<LotSession>(), "playerPrefab", variant);
        }

        static StaffPose.Pose Pose(string name) => new StaffPose.Pose
        {
            Body = LowPolyLot.MeshOf($"Staff{name}Body"),
            Shirt = LowPolyLot.MeshOf($"Staff{name}Shirt"),
        };
    }
}
