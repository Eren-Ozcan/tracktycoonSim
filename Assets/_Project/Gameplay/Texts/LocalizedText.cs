using UnityEngine;

namespace TrackTycoon.Gameplay.Texts
{
    /// <summary>
    /// Writes the text with this key on a sign and keeps it in the chosen language. For signs that always say the
    /// same; what counts or names something writes its own text.
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class LocalizedText : MonoBehaviour
    {
        [Tooltip("A name in Texts/Resources/Texts/tr.json and en.json.")]
        [SerializeField] string key;

        public string Key => key;

        void OnEnable()
        {
            GameText.Changed += Write;
            Write();
        }

        void OnDisable() => GameText.Changed -= Write;

        void Write() => GetComponent<TextMesh>().text = GameText.Of(key);
    }
}
