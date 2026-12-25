using System.Globalization;
using TrackTycoon.Core;
using TrackTycoon.Core.Saving;
using TrackTycoon.Core.Session;
using TrackTycoon.Core.Texts;
using TrackTycoon.Gameplay.Saving;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>The first page of the game.</summary>
    sealed class MainPage : Page
    {
        readonly MainMenu menu;
        readonly SaveStore store = SaveStore.OfThisPlayer();
        readonly LotSave saved;
        readonly SaveState state;
        readonly SessionEnd reason;

        public MainPage(MainMenu menu, SessionEnd reason)
        {
            this.menu = menu;
            this.reason = reason;
            saved = store.Read(out state);
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("game-title", GameInfo.Title);
            string why = MainMenu.Describe(reason);
            if (why.Length > 0)
            {
                panel.Add("reason", why);
            }

            panel.AddButton("continue", GameText.Of("menu.continue"), () => menu.PlayAlone(false), saved != null);
            panel.Add("small", DescribeSave());
            panel.AddButton("new", GameText.Of("menu.new"), StartNew);
            panel.AddButton("room", GameText.Of("menu.room"), () => Go(new RoomPage(menu, saved)), state != SaveState.Damaged && state != SaveState.Newer);
            panel.AddButton("join", GameText.Of("menu.join"), () => Go(new JoinPage(menu)));
            panel.AddButton("settings", GameText.Of("settings.title"), () => Go(new SettingsPage()));
            panel.AddButton("quit", GameText.Of("ui.quit"), Application.Quit);
        }

        string DescribeSave()
        {
            if (saved == null)
            {
                return GameText.Of(state);
            }

            string when = store.SavedAt(state).ToString("g", CultureInfo.GetCultureInfo(GameText.Language == Language.Turkish ? "tr-TR" : "en-GB"));
            string text = GameText.Of("menu.saved", saved.Day, saved.Money, when);
            return state == SaveState.FromBackup ? $"{GameText.Of(state)}\n{text}" : text;
        }

        void StartNew()
        {
            if (state == SaveState.None)
            {
                menu.PlayAlone(true);
                return;
            }

            Go(new QuestionPage(() => GameText.Of("menu.new"), () => saved != null ? GameText.Of("menu.replace", saved.Day) : GameText.Of("menu.replace-unread"))
                .Answer("menu.replace-yes", () => menu.PlayAlone(true))
                .Answer("ui.cancel"));
        }
    }

    /// <summary>Says what opening a room means before it is done.</summary>
    sealed class RoomPage : Page
    {
        readonly MainMenu menu;
        readonly LotSave saved;

        public RoomPage(MainMenu menu, LotSave saved)
        {
            this.menu = menu;
            this.saved = saved;
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of("menu.room"));
            panel.Add("text", saved != null ? GameText.Of("room.saved-lot", saved.Day) : GameText.Of("room.new-lot"));
            panel.Add("text", GameText.Of("room.address", MyAddress.Write(menu.Port, menu.Port)));
            panel.Add("text", GameText.Of("room.how"));
            panel.Add("text", GameText.Of("room.firewall"));
            panel.AddButton("open", GameText.Of("room.open"), menu.OpenRoom);
            panel.AddButton("back", GameText.Of("ui.back"), () => Host.Close(this));
        }
    }

    sealed class JoinPage : Page
    {
        readonly MainMenu menu;
        string typed = string.Empty;
        Label problem;

        public JoinPage(MainMenu menu)
        {
            this.menu = menu;
        }

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of("menu.join"));
            panel.Add("text", GameText.Of("join.how"));
            var field = new TextField { name = "address", value = typed, maxLength = 21 };
            field.AddToClassList("control");
            field.AddToClassList("field");
            field.RegisterValueChangedCallback(change =>
            {
                typed = change.newValue;
                problem.text = string.Empty;
            });
            field.RegisterCallback<NavigationSubmitEvent>(submit => Join(), TrickleDown.TrickleDown);
            panel.Add(field);
            problem = panel.Add("reason", string.Empty);
            Button join = panel.AddButton("join", GameText.Of("join.go"), Join);
            // A text field keeps the arrow keys to itself, so without this nobody gets out of it with them.
            field.RegisterCallback<NavigationMoveEvent>(move =>
            {
                if (move.direction == NavigationMoveEvent.Direction.Down)
                {
                    field.focusController.IgnoreEvent(move);
                    move.StopPropagation();
                    join.Focus();
                }
            }, TrickleDown.TrickleDown);
            panel.AddButton("back", GameText.Of("ui.back"), () => Host.Close(this));
        }

        void Join()
        {
            if (RoomAddress.TryParse(typed, menu.Port, out string address, out ushort port))
            {
                menu.Join(address, port);
            }
            else
            {
                problem.text = GameText.Of("join.wrong");
            }
        }
    }

    sealed class LoadingPage : Page
    {
        public override void Build(VisualElement panel) => panel.Add("title", GameText.Of("ui.loading"));

        public override bool UseBack() => true;
    }
}
