using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Texts;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrackTycoon.Player.Settings
{
    /// <summary>One thing a player does with a key, and which binding of the input actions stands for it.</summary>
    public sealed class KeyUse
    {
        internal KeyUse(string name, bool isInKart, string map, string action, string part = null)
        {
            Name = name;
            IsInKart = isInKart;
            Map = map;
            Action = action;
            Part = part;
        }

        /// <summary>The end of its key in the text files.</summary>
        public string Name { get; }
        /// <summary>On foot and in the kart the same key may do different things.</summary>
        public bool IsInKart { get; }
        internal string Map { get; }
        internal string Action { get; }
        internal string Part { get; }
        public string Title => GameText.Of("key-for." + Name);
    }

    /// <summary>
    /// The keys of the game: what they are called on this keyboard, and how a player changes them. Nothing else may
    /// write the name of a key.
    /// </summary>
    public static class Keys
    {
        public static readonly KeyUse Forward = new KeyUse("forward", false, "Player", "Move", "up");
        public static readonly KeyUse Back = new KeyUse("back", false, "Player", "Move", "down");
        public static readonly KeyUse Left = new KeyUse("left", false, "Player", "Move", "left");
        public static readonly KeyUse Right = new KeyUse("right", false, "Player", "Move", "right");
        public static readonly KeyUse Use = new KeyUse("use", false, "Build", "Use");
        public static readonly KeyUse PutDown = new KeyUse("put-down", false, "Build", "PutDown");
        public static readonly KeyUse Rotate = new KeyUse("rotate", false, "Build", "Rotate");
        public static readonly KeyUse Orders = new KeyUse("orders", false, "Screens", "Orders");
        public static readonly KeyUse Gas = new KeyUse("gas", true, "Kart", "Drive", "up");
        public static readonly KeyUse Brake = new KeyUse("brake", true, "Kart", "Drive", "down");
        public static readonly KeyUse SteerLeft = new KeyUse("steer-left", true, "Kart", "Drive", "left");
        public static readonly KeyUse SteerRight = new KeyUse("steer-right", true, "Kart", "Drive", "right");
        public static readonly KeyUse GetOut = new KeyUse("get-out", true, "Kart", "Exit");

        public static readonly IReadOnlyList<KeyUse> All = new[]
        {
            Forward, Back, Left, Right, Use, PutDown, Rotate, Orders, Gas, Brake, SteerLeft, SteerRight, GetOut,
        };

        static readonly Dictionary<KeyUse, string> Names = new Dictionary<KeyUse, string>();
        static Language languageOfNames;
        static InputActionAsset actions;

        /// <summary>All players and screens share this one asset, so a changed key counts everywhere at once.</summary>
        internal static void Read(InputActionAsset shared)
        {
            actions = shared;
            Names.Clear();
            actions.RemoveAllBindingOverrides();
            string saved = SettingsKeeper.Current.Keys;
            if (saved.Length == 0)
            {
                return;
            }

            try
            {
                actions.LoadBindingOverridesFromJson(saved);
            }
            catch (Exception problem) when (problem is ArgumentException || problem is FormatException || problem is InvalidOperationException)
            {
                Debug.LogWarning($"The changed keys cannot be read: {problem.Message}");
                actions.RemoveAllBindingOverrides();
            }
        }

        internal static InputAction ActionOf(KeyUse key) => actions.FindActionMap(key.Map, true).FindAction(key.Action, true);

        /// <summary>The first binding for keyboard and mouse, which is the one a player can change.</summary>
        internal static int BindingOf(KeyUse key)
        {
            InputAction action = ActionOf(key);
            return action.bindings.IndexOf(binding => IsForDesk(binding) && (key.Part == null || binding.name == key.Part));
        }

        static bool IsForDesk(InputBinding binding) => !binding.isComposite && (binding.path.StartsWith("<Keyboard>") || binding.path.StartsWith("<Mouse>"));

        static string PathOf(KeyUse key) => ActionOf(key).bindings[BindingOf(key)].effectivePath;

        /// <summary>What is written on the key, in the words of the chosen language.</summary>
        public static string NameOf(KeyUse key)
        {
            if (languageOfNames != GameText.Language)
            {
                languageOfNames = GameText.Language;
                Names.Clear();
            }

            if (!Names.TryGetValue(key, out string name))
            {
                string path = PathOf(key);
                string control = path.Substring(path.LastIndexOf('/') + 1);
                name = GameText.TryGet("key." + control, out string known) ? known : ActionOf(key).GetBindingDisplayString(BindingOf(key), InputBinding.DisplayStringOptions.DontIncludeInteractions);
                Names.Add(key, name);
            }

            return name;
        }

        /// <summary>Another use of the key that <paramref name="key"/> has now; false when it is the only one.</summary>
        /// <param name="other">Null when the other use cannot be given another key.</param>
        internal static bool IsTaken(KeyUse key, out KeyUse other)
        {
            string path = PathOf(key);
            other = All.FirstOrDefault(candidate => candidate != key && candidate.IsInKart == key.IsInKart && PathOf(candidate) == path);
            if (other != null)
            {
                return true;
            }

            // The arrow keys, the wheel and Escape keep their places.
            InputAction own = ActionOf(key);
            int index = BindingOf(key);
            return All.Where(candidate => candidate.IsInKart == key.IsInKart).Select(ActionOf).Append(actions.FindAction("Screens/Menu", true)).Distinct()
                .Any(action => action.bindings.Where((binding, i) => action != own || i != index).Any(binding => !binding.isComposite && binding.effectivePath == path));
        }

        /// <summary>Waits for the next key or mouse button and gives it to this use. Escape leaves everything as it was.</summary>
        /// <param name="done">Told whether there is a new key. Nothing has been kept yet.</param>
        internal static InputActionRebindingExtensions.RebindingOperation Listen(KeyUse key, Action<bool> done)
        {
            InputAction action = ActionOf(key);
            bool wasEnabled = action.enabled;
            action.Disable();
            void Finish(InputActionRebindingExtensions.RebindingOperation operation, bool isNew)
            {
                operation.Dispose();
                if (wasEnabled)
                {
                    action.Enable();
                }

                Names.Clear();
                done(isNew);
            }

            return action.PerformInteractiveRebinding(BindingOf(key))
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Pointer>/press")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnCancel(operation => Finish(operation, false))
                .OnComplete(operation => Finish(operation, true))
                .Start();
        }

        internal static string Override(KeyUse key) => ActionOf(key).bindings[BindingOf(key)].overridePath;

        /// <param name="path">Null for the key it comes with.</param>
        internal static void Give(KeyUse key, string path)
        {
            InputAction action = ActionOf(key);
            if (path == null)
            {
                action.RemoveBindingOverride(BindingOf(key));
            }
            else
            {
                action.ApplyBindingOverride(BindingOf(key), path);
            }

            Names.Clear();
        }

        internal static string EffectivePath(KeyUse key) => PathOf(key);

        internal static void Keep() => SettingsKeeper.Change(settings => settings.Keys = actions.SaveBindingOverridesAsJson());

        internal static void Reset()
        {
            actions.RemoveAllBindingOverrides();
            Names.Clear();
            SettingsKeeper.Change(settings => settings.Keys = string.Empty);
        }
    }
}
