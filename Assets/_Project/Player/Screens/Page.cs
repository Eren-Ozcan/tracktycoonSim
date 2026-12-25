using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>One screen. It is built anew whenever it comes to the front, so it always speaks the chosen language.</summary>
    abstract class Page
    {
        public ScreenHost Host { get; internal set; }

        /// <summary>What has the focus when the page is shown; null for the first thing that can have it.</summary>
        public string Focus { get; internal set; }

        public abstract void Build(VisualElement panel);

        /// <summary>Runs in every frame while the page is in front.</summary>
        public virtual void Tick()
        {
        }

        /// <summary>Escape. True when the page did something else with it than closing.</summary>
        public virtual bool UseBack() => false;

        protected void Go(Page page) => Host.Open(page);
    }
}
