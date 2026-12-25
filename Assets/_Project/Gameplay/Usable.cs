using TrackTycoon.Core.Building;
using UnityEngine;

namespace TrackTycoon.Gameplay
{
    /// <summary>Something on the lot a player can look at and use with one click.</summary>
    public abstract class Usable : MonoBehaviour
    {
        /// <summary>
        /// Differs when using it would do something else. A player far from the host may click on what has
        /// just changed; the host then refuses instead of doing the opposite of what was wanted.
        /// </summary>
        public virtual int Look => 0;

        /// <summary>A player's request; the authority behind the object decides whether anything happens. Runs on the host only.</summary>
        public abstract BuildRefusal Use(int player);
    }
}
