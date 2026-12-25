using System.Collections;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrackTycoon.Player.Screens
{
    /// <summary>The first scene of the game. The only place that starts a lot which is kept, and the only one that opens a room to others.</summary>
    public sealed class MainMenu : ScreenHost
    {
        /// <summary>Every network this computer is in. Windows may ask about its firewall as soon as this is used.</summary>
        const string EveryNetwork = "0.0.0.0";

        [SerializeField] SessionSettings settings;

        /// <summary>Why the player is back here; told once.</summary>
        internal static SessionEnd Reason { get; set; }

        internal ushort Port => settings.Port;

        private protected override void Start()
        {
            base.Start();
            PlayerControl.GiveToScreen(true, false);
            Open(new MainPage(this, Reason));
            Reason = SessionEnd.None;
        }

        private protected override void OnDestroy()
        {
            base.OnDestroy();
            PlayerControl.GiveToScreen(false, false);
        }

        private protected override bool CanClose(Page page) => !(page is MainPage) && !(page is LoadingPage);

        internal void PlayAlone(bool isNew) => Play(SessionRequest.Alone().FromMenu(isNew));

        /// <summary>From here on others can knock. Nothing but a player's click on that page may call this.</summary>
        internal void OpenRoom() => Play(SessionRequest.Room(EveryNetwork, Port).FromMenu());

        internal void Join(string address, ushort port) => Play(SessionRequest.Join(address, port).FromMenu());

        void Play(SessionRequest request)
        {
            SessionRequest.Next = request;
            Open(new LoadingPage());
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            // So that the page is seen before the scene is loaded.
            yield return null;
            SceneManager.LoadScene(settings.LotScene);
        }

        internal static string Describe(SessionEnd reason) => reason == SessionEnd.None ? string.Empty : GameText.Of(reason);
    }
}
