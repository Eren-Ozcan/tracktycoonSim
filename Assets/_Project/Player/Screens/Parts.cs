using System;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>What pages are made of. Everything that can be used has a name, by which the focus finds it again.</summary>
    static class Parts
    {
        public static Label Add(this VisualElement parent, string style, string text)
        {
            var label = new Label(text);
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        public static VisualElement AddRow(this VisualElement parent)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            parent.Add(row);
            return row;
        }

        /// <summary>For pages with more on them than a small screen can show at once.</summary>
        public static VisualElement AddScroll(this VisualElement parent)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { focusable = false, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.verticalScroller.slider.focusable = false;
            scroll.AddToClassList("scroll");
            // The focus takes the page along.
            scroll.RegisterCallback<FocusInEvent>(moved =>
            {
                // The event is used again for something else by the time the page has its places.
                var focused = (VisualElement)moved.target;
                scroll.schedule.Execute(() => ShowInside(scroll, focused));
            });
            parent.Add(scroll);
            return scroll;
        }

        static void ShowInside(ScrollView scroll, VisualElement focused)
        {
            // Another page may have come in between.
            if (scroll.panel != null && scroll.contentContainer.Contains(focused))
            {
                scroll.ScrollTo(focused);
            }
        }

        public static Button AddButton(this VisualElement parent, string name, string text, Action use, bool isEnabled = true)
        {
            var button = new Button(use) { name = name, text = text };
            button.AddToClassList("control");
            button.AddToClassList("button");
            button.SetEnabled(isEnabled);
            parent.Add(button);
            return button;
        }

        /// <summary>One of several values: the arrows at its sides, or the arrow keys, go to the next one.</summary>
        /// <param name="step">Told -1 or 1, and says what is shown from then on.</param>
        public static VisualElement AddChoice(this VisualElement parent, string name, string title, string value, Func<int, string> step)
        {
            VisualElement row = parent.AddRow();
            row.Add("row-title", title);
            var choice = new VisualElement { name = name, focusable = true };
            choice.AddToClassList("control");
            choice.AddToClassList("choice");
            Label shown = null;
            void Step(int by) => shown.text = step(by);
            AddArrow(choice, "\u2039", () => Step(-1));
            shown = choice.Add("choice-value", value);
            AddArrow(choice, "\u203A", () => Step(1));
            choice.RegisterCallback<NavigationMoveEvent>(move =>
            {
                if (move.direction == NavigationMoveEvent.Direction.Left || move.direction == NavigationMoveEvent.Direction.Right)
                {
                    // The step may build the page anew, and then this choice is no longer part of it.
                    choice.focusController.IgnoreEvent(move);
                    move.StopPropagation();
                    Step(move.direction == NavigationMoveEvent.Direction.Left ? -1 : 1);
                }
            });
            choice.RegisterCallback<NavigationSubmitEvent>(submit => Step(1));
            row.Add(choice);
            return choice;
        }

        static void AddArrow(VisualElement choice, string sign, Action use)
        {
            var arrow = new Button(use) { text = sign, focusable = false };
            arrow.AddToClassList("arrow");
            choice.Add(arrow);
        }

        public static VisualElement AddSwitch(this VisualElement parent, string name, string title, bool isOn, Action<bool> set)
        {
            return parent.AddChoice(name, title, OnOff(isOn), by =>
            {
                isOn = !isOn;
                set(isOn);
                return OnOff(isOn);
            });
        }

        static string OnOff(bool isOn) => GameText.Of(isOn ? "ui.on" : "ui.off");

        /// <summary>A number the player moves in steps.</summary>
        public static VisualElement AddNumber(this VisualElement parent, string name, string title, float value, float least, float most, float step, Func<float, string> write, Action<float> set)
        {
            return parent.AddChoice(name, title, write(value), by =>
            {
                value = Mathf.Clamp(Mathf.Round((value + by * step) / step) * step, least, most);
                set(value);
                return write(value);
            });
        }
    }
}
