using UnityEngine;

namespace TrackTycoon.Gameplay
{
    /// <summary>Something on the lot a player can look at and use with one click.</summary>
    public abstract class Usable : MonoBehaviour
    {
        /// <summary>A player's request; the authority behind the object decides whether anything happens.</summary>
        public abstract void Use(int player);
    }
}
