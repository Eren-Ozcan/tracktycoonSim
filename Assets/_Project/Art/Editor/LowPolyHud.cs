using TrackTycoon.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.EditorTools
{
    /// <summary>Gives the lines over the low-poly lot the colours of the screens. Runs while LowPolyLot is being built.</summary>
    public static class LowPolyHud
    {
        // The same as the guide line and the letters in Screens.uss.
        static readonly Color Board = new Color32(38, 48, 54, 240);
        static readonly Color Letters = new Color32(245, 236, 216, 255);

        public static void Dress()
        {
            var hud = Object.FindFirstObjectByType<BuildHud>();
            var rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            foreach (TextBacking strip in hud.GetComponentsInChildren<TextBacking>(true))
            {
                var image = strip.GetComponent<Image>();
                image.sprite = rounded;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 0.6f;
                Paint(image, Board);
            }

            foreach (Text line in hud.GetComponentsInChildren<Text>(true))
            {
                Paint(line, Letters);
            }
        }

        static void Paint(Graphic part, Color color)
        {
            part.color = color;
            EditorUtility.SetDirty(part);
        }
    }
}
