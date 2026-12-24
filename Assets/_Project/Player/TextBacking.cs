using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>A dark strip that fits itself behind a text, so that it can be read in front of anything.</summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Image))]
    public sealed class TextBacking : MonoBehaviour
    {
        [SerializeField] Text text;
        [SerializeField] Vector2 padding = new Vector2(28f, 12f);

        Image strip;
        string shown;

        void Awake() => strip = GetComponent<Image>();

        void LateUpdate()
        {
            if (shown == text.text)
            {
                return;
            }

            shown = text.text;
            strip.enabled = shown.Length > 0;
            strip.rectTransform.sizeDelta = new Vector2(text.preferredWidth, text.preferredHeight) + padding * 2f;
        }
    }
}
