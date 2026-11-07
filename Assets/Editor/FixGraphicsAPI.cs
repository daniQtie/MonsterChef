#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class FixGraphicsAPI
{
    [MenuItem("Tools/Monster Chef/Firebase/Fix Graphics API (Force GLES3, disable Vulkan)")]
    public static void Fix()
    {
        // Disable auto-API and set explicit GLES3 only
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new GraphicsDeviceType[] {
            GraphicsDeviceType.OpenGLES3,
        });

        // Ensure ARM64 only (WebRTC needs it; Mali devices crash with Vulkan)
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        AssetDatabase.SaveAssets();

        Debug.Log("[Graphics] Set to OpenGLES3 only (Vulkan disabled)");
        EditorUtility.DisplayDialog("Graphics API Fixed",
            "Disabled Vulkan, forced OpenGL ES 3.\nThis fixes WebRTC crashes on Mali/Huawei devices.\n\nBuild APK and reinstall.", "OK");
    }
}
#endif
