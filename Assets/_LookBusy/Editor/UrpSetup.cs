using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// Creates the Universal Render Pipeline asset (plus its renderer) that the project renders with.
    /// Unity recommends URP for new projects; the Built-in pipeline is deprecated as of Unity 6.5.
    /// </summary>
    public static class UrpSetup
    {
        public static RenderPipelineAsset GetOrCreateUrpAsset(string folder)
        {
            string path = folder + "/LookBusy_URP.asset";
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset != null) return asset;

            asset = UniversalRenderPipelineAsset.Create();
            AssetDatabase.CreateAsset(asset, path);
            // Creates and saves the default Universal Renderer (with post-processing data) and links it.
            asset.LoadBuiltinRendererData();
            asset.supportsHDR = true;
            asset.msaaSampleCount = 4;
            asset.shadowDistance = 40f;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
