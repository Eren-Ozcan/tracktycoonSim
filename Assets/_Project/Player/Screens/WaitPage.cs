using System;
using TrackTycoon.Gameplay.Texts;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>While the room of somebody else is looked for.</summary>
    sealed class WaitPage : Page
    {
        readonly Action stop;

        public WaitPage(Action stop)
        {
            this.stop = stop;
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of("join.connecting"));
            panel.AddButton("cancel", GameText.Of("ui.cancel"), stop);
        }

        public override bool UseBack()
        {
            stop();
            return true;
        }
    }
}
