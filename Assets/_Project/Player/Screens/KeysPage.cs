using System.Linq;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>The keys of the game. A key that is in use already is never given a second one without asking.</summary>
    sealed class KeysPage : Page
    {
        InputActionRebindingExtensions.RebindingOperation listening;
        int answeredIn = -1;

        public override void Build(VisualElement panel)
        {
            panel.Add("title", GameText.Of("settings.keys"));
            VisualElement list = panel.AddScroll();
            list.Add("section", GameText.Of("keys.on-foot"));
            AddKeys(list, false);
            list.Add("section", GameText.Of("keys.in-kart"));
            AddKeys(list, true);
            panel.AddButton("reset", GameText.Of("keys.reset"), () =>
            {
                Keys.Reset();
                Host.Rebuild();
            });
            panel.AddButton("back", GameText.Of("ui.back"), () => Host.Close(this));
        }

        void AddKeys(VisualElement list, bool isInKart)
        {
            foreach (KeyUse use in Keys.All.Where(candidate => candidate.IsInKart == isInKart))
            {
                VisualElement row = list.AddRow();
                row.Add("row-title", use.Title);
                Button button = null;
                button = row.AddButton("key-" + use.Name, Keys.NameOf(use), () => Listen(use, button));
                button.AddToClassList("key");
            }
        }

        void Listen(KeyUse use, Button button)
        {
            if (listening != null)
            {
                return;
            }

            string before = Keys.Override(use);
            string beforePath = Keys.EffectivePath(use);
            button.text = GameText.Of("keys.press");
            button.AddToClassList("listening");
            Focus = button.name;
            listening = Keys.Listen(use, isNew =>
            {
                listening = null;
                answeredIn = Time.frameCount;
                if (isNew && Keys.EffectivePath(use) != beforePath)
                {
                    Settle(use, before, beforePath);
                }

                Host.Show();
            });
        }

        void Settle(KeyUse use, string before, string beforePath)
        {
            if (!Keys.IsTaken(use, out KeyUse other))
            {
                Keys.Keep();
                return;
            }

            string wanted = Keys.EffectivePath(use);
            string wantedName = Keys.NameOf(use);
            Keys.Give(use, before);
            string beforeName = Keys.NameOf(use);
            if (other == null)
            {
                Go(new QuestionPage(() => GameText.Of("keys.taken-title"), () => GameText.Of("keys.reserved", wantedName)).Answer("ui.back"));
                return;
            }

            Go(new QuestionPage(() => GameText.Of("keys.taken-title"), () => GameText.Of("keys.taken", wantedName, other.Title, use.Title, beforeName))
                .Answer("keys.swap", () =>
                {
                    Keys.Give(use, wanted);
                    Keys.Give(other, beforePath);
                    Keys.Keep();
                    Host.Rebuild();
                })
                .Answer("ui.cancel"));
        }

        // The Escape that stopped the listening is still pressed in the same frame.
        public override bool UseBack() => listening != null || answeredIn == Time.frameCount;
    }
}
