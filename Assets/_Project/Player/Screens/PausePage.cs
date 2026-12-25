using TrackTycoon.Gameplay.Texts;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>What Escape opens on the lot.</summary>
    sealed class PausePage : Page
    {
        readonly LotScreens lot;

        public PausePage(LotScreens lot)
        {
            this.lot = lot;
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of(lot.StopsTime ? "pause.title" : "pause.title-room"));
            string state = lot.DescribeRoom();
            if (state.Length > 0)
            {
                panel.Add("text", state);
            }

            panel.AddButton("resume", GameText.Of("pause.resume"), () => Host.Close(this));
            if (lot.CanOrder)
            {
                panel.AddButton("orders", GameText.Of("order.title"), () => Go(new OrderPage(lot.Lot)));
            }

            panel.AddButton("settings", GameText.Of("settings.title"), () => Go(new SettingsPage()));
            panel.AddButton("menu", GameText.Of("pause.to-menu"), () => lot.Leave(false));
            panel.AddButton("quit", GameText.Of("ui.quit"), () => lot.Leave(true));
            panel.Add("small", lot.DescribeSaving());
        }
    }
}
