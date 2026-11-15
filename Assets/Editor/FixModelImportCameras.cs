#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// Tools → Monster Chef → Fix Model Import Cameras  (also turns model LIGHTS off)
/// Some FBX/GLB files were exported from Blender WITH their scene camera. Unity imports it as a real,
/// enabled, full-screen Camera inside the model (found under the cooking pot / props: a "Camera" with
/// scale 100). On the phone that camera renders the WHOLE kitchen again every frame (hidden under the
/// lens composite, but the GPU still pays for it — extra lag / live-stream stutter), and in laptop mode
/// it draws over the player's view. Gameplay never needs model cameras, so this turns
/// "Import Cameras" OFF for every model in the project and re-imports the ones that changed.
/// Scenes that UNPACKED a model (BuildSinigangScene / prep builder) must be rebuilt afterwards.
/// </summary>
public static class FixModelImportCameras
{
    [MenuItem("Tools/Monster Chef/Fix Model Import Cameras")]
    public static int Fix()
    {
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi) || (!mi.importCameras && !mi.importLights)) continue;
            // Blender lights come along too (CookingPot.fbx: 2 spots @ 5000 + a point @ 1000 → the whole
            // kitchen burned out to white). Scene lighting is built by ApplyKitchenTheme, never by models.
            mi.importCameras = false;
            mi.importLights = false;
            mi.SaveAndReimport();
            changed++;
            Debug.Log("[FixModelImportCameras] importCameras + importLights OFF: " + path);
        }
        Debug.Log($"[FixModelImportCameras] {changed} model(s) updated.");
        return changed;
    }

    /// Any enabled Camera in the open scenes that is not part of the player rig / lens / stream.
    [MenuItem("Tools/Monster Chef/List Stray Cameras (open scene)")]
    public static string ListStray()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = c.name;
            if (n == "LeftEye" || n == "RightEye" || n.Contains("LensComposite") || n.Contains("WebRTC")) continue;
            string path = n; for (var t = c.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            sb.AppendLine($"{path}  enabled={c.enabled} active={c.gameObject.activeInHierarchy}");
        }
        Debug.Log("[FixModelImportCameras] stray cameras:\n" + (sb.Length == 0 ? "(wala)" : sb.ToString()));
        return sb.ToString();
    }
}
#endif
