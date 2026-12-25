using System.Linq;
using TrackTycoon.Core;
using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>
    /// Pause, settings and orders over the lot, the line that helps with the first lap, and the way back to the menu.
    /// A child of the lot's session. Alone, time stands still while a screen is open; in a room it goes on for the others.
    /// </summary>
    public sealed class LotScreens : ScreenHost
    {
        const float SecondsToRead = 4f;

        [Tooltip("Off in the prefab: only the first lot in a game has screens.")]
        [SerializeField] GameObject eventSystem;

        static LotScreens current;

        Label guide;
        Label notice;
        /// <summary>The name of the text, so that it follows a change of the language.</summary>
        string noticeKey;
        float noticeUntil;
        bool isLeaving;
        /// <summary>Asked before the window was closed; closing it again is the answer.</summary>
        QuestionPage asked;

        public LotSession Lot { get; private set; }

        /// <summary>The line that says what to do next, for as long as no day has been opened.</summary>
        public string Guide => guide != null ? guide.text : string.Empty;

        internal bool StopsTime => Lot.Request == null || !Lot.Request.IsShared;
        internal bool CanOrder => LotPlayer.Local != null && !LotPlayer.Local.Rider.IsRiding && Lot.Link != null;

        private protected override void Awake()
        {
            if (current != null)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            current = this;
            base.Awake();
            eventSystem.SetActive(true);
            Lot = GetComponentInParent<LotSession>();
            Lot.Saved += Notice;
            Application.wantsToQuit += MayQuit;
            PlayerControl.GiveToScreen(false, false);
        }

        private protected override void Start()
        {
            base.Start();
            guide = Background.Add("guide", string.Empty);
            notice = Background.Add("notice", string.Empty);
            guide.pickingMode = PickingMode.Ignore;
            notice.pickingMode = PickingMode.Ignore;
        }

        private protected override void OnDestroy()
        {
            if (current != this)
            {
                return;
            }

            current = null;
            base.OnDestroy();
            Lot.Saved -= Notice;
            Application.wantsToQuit -= MayQuit;
            Time.timeScale = 1f;
            PlayerControl.GiveToScreen(false, false);
        }

        private protected override void OnShown(bool isAnythingOpen)
        {
            PlayerControl.GiveToScreen(isAnythingOpen, LotPlayer.Local != null);
            Time.timeScale = isAnythingOpen && StopsTime ? 0f : 1f;
        }

        private protected override void OpenMenu()
        {
            if (LotPlayer.Local != null)
            {
                Open(new PausePage(this));
            }
        }

        private protected override void Update()
        {
            bool wasOrdering = Top is OrderPage;
            base.Update();
            WatchTheRoom();
            if (Orders.WasPressedThisFrame())
            {
                if (wasOrdering && Top is OrderPage)
                {
                    Close(Top);
                }
                else if (Top == null && CanOrder)
                {
                    Open(new OrderPage(Lot));
                }
            }

            Write(guide, Top == null ? DescribeNextStep() : string.Empty);
            Write(notice, Time.unscaledTime < noticeUntil ? GameText.Of(noticeKey) : string.Empty);
        }

        static void Write(Label label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }

            label.EnableInClassList("hidden", text.Length == 0);
        }

        /// <summary>Joining takes a moment, and a room can close at any time.</summary>
        void WatchTheRoom()
        {
            if (Lot.Request == null || !Lot.Request.ComesFromMenu || isLeaving)
            {
                return;
            }

            if (Lot.End != SessionEnd.None)
            {
                GoToMenu(Lot.End);
            }
            else if (LotPlayer.Local == null && Top == null)
            {
                Open(new WaitPage(() => GoToMenu(SessionEnd.None)));
            }
            else if (LotPlayer.Local != null && Top is WaitPage)
            {
                Close(Top);
            }
        }

        string DescribeNextStep()
        {
            LotPlayer player = LotPlayer.Local;
            if (player == null || Lot.Day.HasOpened || Lot.Day.Phase != DayPhase.Evening)
            {
                return string.Empty;
            }

            Core.Track.TrackReport road = Lot.Site.Validate();
            FirstStep step = FirstSteps.Next(false, !Lot.Site.HandsAreFree(player.Body.Number), road);
            switch (step)
            {
                case FirstStep.None: return string.Empty;
                case FirstStep.TakePiece: return GameText.Of("first.take", Keys.NameOf(Keys.Use));
                case FirstStep.FitPiece: return GameText.Of("first.fit", Keys.NameOf(Keys.Use), Keys.NameOf(Keys.Rotate));
                case FirstStep.CloseLap: return GameText.Of("first.close", RoadText.Missing(road));
                default: return GameText.Of(step);
            }
        }

        void Notice(bool isSaved)
        {
            noticeKey = isSaved ? "save.done" : "save.failed";
            noticeUntil = Time.unscaledTime + (isSaved ? SecondsToRead : SecondsToRead * 3f);
        }

        /// <summary>Who is here and how others get here; empty when playing alone.</summary>
        internal string DescribeRoom()
        {
            if (StopsTime)
            {
                return string.Empty;
            }

            string players = GameText.Of("pause.players", Lot.PlayerCount, Lot.Settings.MaxPlayers);
            return Lot.Request.IsJoin ? players : $"{players}\n{GameText.Of("room.address", MyAddress.Write(Lot.Request.Port, Lot.Settings.Port))}";
        }

        /// <summary>What becomes of the lot when the player leaves now.</summary>
        internal string DescribeSaving()
        {
            if (!Lot.IsKept)
            {
                return GameText.Of(Lot.Request != null && Lot.Request.IsJoin ? "leave.guest" : "leave.not-kept");
            }

            return GameText.Of(Lot.Day.Phase == DayPhase.Evening ? "leave.evening" : "leave.day");
        }

        /// <summary>Says first what gets lost, if anything does.</summary>
        internal void Leave(bool quit)
        {
            bool endsRoom = Lot.Request != null && !Lot.Request.IsJoin && Lot.PlayerCount > 1;
            if (Lot.IsKept && Lot.Day.Phase == DayPhase.Evening && !endsRoom)
            {
                SaveAndGo(quit);
                return;
            }

            asked = new QuestionPage(() => GameText.Of("leave.title"), () => DescribeSaving() + (endsRoom ? "\n" + GameText.Of("leave.host") : string.Empty))
                .Answer(quit ? "ui.quit" : "pause.to-menu", () => SaveAndGo(quit))
                .Answer("leave.stay");
            Open(asked);
        }

        void SaveAndGo(bool quit)
        {
            if (Lot.SaveBeforeLeaving())
            {
                Go(quit);
                return;
            }

            Open(new QuestionPage(() => GameText.Of("leave.title"), () => GameText.Of("save.failed-leaving"))
                .Answer("save.again", () => SaveAndGo(quit))
                .Answer("leave.anyway", () => Go(quit))
                .Answer("leave.stay"));
        }

        void Go(bool quit)
        {
            if (quit)
            {
                isLeaving = true;
                Lot.Close();
                Application.Quit();
            }
            else
            {
                GoToMenu(SessionEnd.None);
            }
        }

        void GoToMenu(SessionEnd reason)
        {
            isLeaving = true;
            Lot.Close();
            MainMenu.Reason = reason;
            SceneManager.LoadScene(Lot.Settings.MenuScene);
        }

        /// <summary>
        /// Closing the window in the evening saves. By day it asks once, because that day would be lost; closing it
        /// again does not ask any more.
        /// </summary>
        bool MayQuit()
        {
            if (isLeaving || !Lot.IsKept || Lot.Day.Phase == DayPhase.Evening || (asked != null && Top == asked))
            {
                return true;
            }

            Leave(true);
            return false;
        }
    }
}
