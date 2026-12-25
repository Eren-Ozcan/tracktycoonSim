using System.Collections.Generic;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>
    /// Shows one page at a time and remembers the way back. Everything on a page can be reached with the arrow keys
    /// and used with Enter; Escape always goes back one page.
    /// </summary>
    public abstract class ScreenHost : MonoBehaviour
    {
        [SerializeField] UIDocument document;
        [SerializeField] StyleSheet style;
        [SerializeField] InputActionAsset inputActions;

        readonly List<Page> pages = new List<Page>();
        VisualElement stage;
        InputActionMap map;
        InputAction menu;
        bool isReady;

        internal Page Top => pages.Count > 0 ? pages[pages.Count - 1] : null;
        internal UIDocument Document => document;
        /// <summary>Behind the pages, for what is shown while none is open.</summary>
        private protected VisualElement Background { get; private set; }
        private protected InputAction Orders { get; private set; }

        private protected virtual void Awake()
        {
            Keys.Read(inputActions);
            map = inputActions.FindActionMap("Screens", true);
            menu = map.FindAction("Menu", true);
            Orders = map.FindAction("Orders", true);
            map.Enable();
            GameText.Changed += Show;
        }

        private protected virtual void Start()
        {
            VisualElement root = document.rootVisualElement;
            root.styleSheets.Add(style);
            root.pickingMode = PickingMode.Ignore;
            Background = AddLayer(root);
            stage = AddLayer(root);
        }

        static VisualElement AddLayer(VisualElement root)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.StretchToParentSize();
            root.Add(layer);
            return layer;
        }

        private protected virtual void OnDestroy()
        {
            GameText.Changed -= Show;
            map?.Disable();
        }

        internal void Open(Page page)
        {
            RememberFocus();
            page.Host = this;
            pages.Add(page);
            Show();
        }

        /// <summary>Closes a page, and every page that was opened from it.</summary>
        internal void Close(Page page)
        {
            int index = pages.IndexOf(page);
            if (index >= 0)
            {
                pages.RemoveRange(index, pages.Count - index);
                Show();
            }
        }

        internal void CloseAll()
        {
            pages.Clear();
            Show();
        }

        /// <summary>The first page of the main menu stays when Escape is pressed.</summary>
        private protected virtual bool CanClose(Page page) => true;

        /// <summary>Raised when the first page has been opened or the last one closed.</summary>
        private protected virtual void OnShown(bool isAnythingOpen)
        {
        }

        private protected virtual void Update()
        {
            if (!isReady)
            {
                isReady = true;
                if (Top != null)
                {
                    Show();
                }
            }

            Page top = Top;
            if (top == null)
            {
                if (menu.WasPressedThisFrame())
                {
                    OpenMenu();
                }

                return;
            }

            top.Tick();
            if (Top == top && menu.WasPressedThisFrame() && !top.UseBack() && CanClose(top))
            {
                Close(top);
            }
        }

        private protected virtual void OpenMenu()
        {
        }

        void RememberFocus()
        {
            if (Top != null && stage.panel?.focusController.focusedElement is VisualElement focused && !string.IsNullOrEmpty(focused.name))
            {
                Top.Focus = focused.name;
            }
        }

        /// <summary>
        /// Builds the page in front anew. Waits for the first frame: a focus that is given before the event system
        /// has started never gets a key.
        /// </summary>
        internal void Show()
        {
            if (!isReady)
            {
                return;
            }

            stage.Clear();
            Page top = Top;
            if (top != null)
            {
                var shade = new VisualElement();
                shade.AddToClassList("shade");
                stage.Add(shade);
                var panel = new VisualElement { name = "panel" };
                panel.AddToClassList("panel");
                shade.Add(panel);
                top.Build(panel);
                shade.Add("hint", GameText.Of(CanClose(top) ? "ui.hint-back" : "ui.hint"));
                FocusOn(panel, top.Focus);
            }

            OnShown(top != null);
        }

        internal void Rebuild()
        {
            RememberFocus();
            Show();
        }

        static void FocusOn(VisualElement panel, string name)
        {
            VisualElement wanted = name != null ? panel.Q(name) : null;
            if (wanted == null || !wanted.canGrabFocus)
            {
                wanted = panel.Query<VisualElement>().Where(element => element.canGrabFocus && element.ClassListContains("control")).First();
            }

            wanted?.Focus();
        }
    }
}
