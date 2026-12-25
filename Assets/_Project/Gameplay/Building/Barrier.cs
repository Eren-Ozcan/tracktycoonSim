using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    public enum BarrierShape
    {
        /// <summary>Taken apart, as it is stacked and carried.</summary>
        Kit,
        /// <summary>Along the outside of a tight corner.</summary>
        Tight,
        /// <summary>Along the outside of a wide corner.</summary>
        Wide,
    }

    /// <summary>
    /// One barrier in the scene. "Visual" and "Collision" each have a child for every shape. Fitted, its origin
    /// lies where that of a corner to the right would be.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Barrier : MonoBehaviour
    {
        [Tooltip("In the order of the shapes.")]
        [SerializeField] GameObject[] visuals;
        [Tooltip("In the order of the shapes.")]
        [SerializeField] GameObject[] collisions;

        public GameObject VisualOf(BarrierShape shape) => visuals[(int)shape];

        public void Show(BarrierShape shape, bool isSolid)
        {
            for (int i = 0; i < visuals.Length; i++)
            {
                visuals[i].SetActive(i == (int)shape);
                collisions[i].SetActive(i == (int)shape && isSolid);
            }
        }
    }
}
