using UnityEngine;

namespace TrackTycoon.Gameplay
{
    /// <summary>Gives a text in the world the letters of its font together with a material that respects depth.</summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class WorldText : MonoBehaviour
    {
        static readonly int MainTexture = Shader.PropertyToID("_MainTex");

        TextMesh text;
        MeshRenderer shown;
        MaterialPropertyBlock block;

        void Awake()
        {
            text = GetComponent<TextMesh>();
            shown = GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();
            Font.textureRebuilt += UseLettersOf;
            UseLettersOf(text.font);
        }

        void OnDestroy() => Font.textureRebuilt -= UseLettersOf;

        // The font draws its letters into a texture on demand and may replace it with a bigger one.
        void UseLettersOf(Font font)
        {
            if (font == text.font)
            {
                block.SetTexture(MainTexture, font.material.mainTexture);
                shown.SetPropertyBlock(block);
            }
        }
    }
}
