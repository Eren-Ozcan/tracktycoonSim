using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TrackTycoon.Visuals
{
    /// <summary>
    /// Switches the picture effects on for every camera that shows this scene, also for one that joins later with
    /// its player. The player prefab does not have to know about them.
    /// </summary>
    public sealed class PictureQuality : MonoBehaviour
    {
        void OnEnable() => RenderPipelineManager.beginContextRendering += Prepare;

        void OnDisable() => RenderPipelineManager.beginContextRendering -= Prepare;

        static void Prepare(ScriptableRenderContext context, List<Camera> cameras)
        {
            foreach (Camera camera in cameras)
            {
                if (camera.cameraType == CameraType.Game)
                {
                    UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing = true;
                    data.dithering = true;
                }
            }
        }
    }
}
