#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Player.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace TrackTycoon.Tests
{
    /// <summary>Uses the screens as a player does, with keyboard and mouse.</summary>
    sealed class Fingers
    {
        /// <summary>Real seconds; time may stand still.</summary>
        const float Patience = 20f;

        readonly InputTestFixture input;
        readonly Keyboard keyboard;
        readonly Mouse mouse;

        public Fingers(InputTestFixture input, Keyboard keyboard, Mouse mouse)
        {
            this.input = input;
            this.keyboard = keyboard;
            this.mouse = mouse;
        }

        public static ScreenHost Host => UnityEngine.Object.FindObjectsByType<ScreenHost>(FindObjectsSortMode.None).Single();
        static VisualElement Root => Host.Document.rootVisualElement;

        public static VisualElement Find(string name) => Root.Q(name);

        /// <summary>Everything that can be read on the screen.</summary>
        public static string Text => string.Join("\n", Root.Query<TextElement>().ToList().Where(element => element.resolvedStyle.display != DisplayStyle.None).Select(element => element.text));

        public static string Focused => (Root.panel.focusController.focusedElement as VisualElement)?.name;

        public IEnumerator Press(ButtonControl button)
        {
            input.Press(button, queueEventOnly: true);
            yield return null;
            yield return null;
            input.Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        /// <summary>Goes down the page until this has the focus, then presses Enter.</summary>
        public IEnumerator Choose(string name)
        {
            yield return GoTo(name);
            yield return Press(keyboard.enterKey);
        }

        public IEnumerator GoTo(string name)
        {
            Assert.That(Find(name), Is.Not.Null, $"There is no '{name}' in front:\n{Text}");
            yield return null;
            for (int i = 0; i < 40 && Focused != name; i++)
            {
                yield return Press(i < 20 ? keyboard.downArrowKey : keyboard.upArrowKey);
            }

            Assert.That(Focused, Is.EqualTo(name), "The arrow keys do not get there.");
        }

        public IEnumerator Click(string name)
        {
            // The page needs a frame to find its places.
            yield return null;
            yield return null;
            VisualElement thing = Find(name);
            Assert.That(thing, Is.Not.Null, $"There is no '{name}' in front:\n{Text}");
            Vector2 middle = thing.worldBound.center * (Screen.width / Root.layout.width);
            input.Set(mouse.position, new Vector2(middle.x, Screen.height - middle.y), queueEventOnly: true);
            yield return null;
            yield return null;
            yield return Press(mouse.leftButton);
        }

        public static IEnumerator Until(Func<bool> done, string what, float patience = Patience)
        {
            float deadline = Time.realtimeSinceStartup + patience;
            while (!done() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what);
        }
    }
}
#endif
