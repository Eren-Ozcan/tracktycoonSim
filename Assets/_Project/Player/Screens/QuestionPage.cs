using System;
using System.Collections.Generic;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>
    /// Says what is about to happen and asks. The last answer is the one that changes nothing: it has the focus first,
    /// and Escape or the end of the time give it.
    /// </summary>
    sealed class QuestionPage : Page
    {
        readonly Func<string> title;
        readonly Func<string> text;
        readonly List<(string Key, Action Do)> answers = new List<(string, Action)>();
        readonly float seconds;
        float left;
        Label time;

        /// <param name="seconds">After this long the last answer is given by itself; 0 waits for ever.</param>
        public QuestionPage(Func<string> title, Func<string> text, float seconds = 0f)
        {
            this.title = title;
            this.text = text;
            this.seconds = seconds;
            left = seconds;
        }

        public QuestionPage Answer(string key, Action act = null)
        {
            answers.Add((key, act));
            Focus = NameOf(answers.Count - 1);
            return this;
        }

        static string NameOf(int answer) => "answer-" + answer;

        public override void Build(VisualElement panel)
        {
            panel.Add("title", title());
            panel.Add("text", text());
            time = seconds > 0f ? panel.Add("text", string.Empty) : null;
            for (int i = 0; i < answers.Count; i++)
            {
                int answer = i;
                panel.AddButton(NameOf(i), GameText.Of(answers[i].Key), () => Give(answer));
            }

            WriteTime();
        }

        public override void Tick()
        {
            if (seconds <= 0f)
            {
                return;
            }

            left -= Time.unscaledDeltaTime;
            WriteTime();
            if (left <= 0f)
            {
                Give(answers.Count - 1);
            }
        }

        void WriteTime()
        {
            if (time != null)
            {
                time.text = GameText.Of("ui.seconds-left", Mathf.Max(0, Mathf.CeilToInt(left)));
            }
        }

        public override bool UseBack()
        {
            Give(answers.Count - 1);
            return true;
        }

        void Give(int answer)
        {
            Host.Close(this);
            answers[answer].Do?.Invoke();
        }
    }
}
