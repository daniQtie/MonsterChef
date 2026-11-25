#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Keeps File → Build Settings pointing at the CURRENT scene files.
/// The scene builders (BuildSinigangScene, BuildCurryScene, KalderetaSceneBuilder, the prep builders…) delete the
/// scene and copy it again on every rebuild, so the scene gets a NEW GUID while EditorBuildSettings keeps the old
/// one (right path, stale guid → the scene can be dropped or flagged "deleted" in the APK build; found 2026-11-24).
/// Runs once after every domain reload and from the menu; only writes when something actually changed.
/// </summary>
[InitializeOnLoad]
public static class FixBuildSceneGuids
{
    static FixBuildSceneGuids() => EditorApplication.delayCall += () => Fix(false);

    [MenuItem("Tools/Monster Chef/Fix Build Settings Scene GUIDs")]
    public static void FixMenu() => Fix(true);

    public static int Fix(bool verbose)
    {
        var scenes = EditorBuildSettings.scenes;
        int changed = 0;
        for (int i = 0; i < scenes.Length; i++)
        {
            var s = scenes[i];
            string current = AssetDatabase.AssetPathToGUID(s.path);
            if (string.IsNullOrEmpty(current)) { Debug.LogWarning("[FixBuildSceneGuids] scene file missing: " + s.path); continue; }
            if (s.guid.ToString() == current) continue;
            scenes[i] = new EditorBuildSettingsScene(s.path, s.enabled);   // path ctor resolves the current guid
            changed++;
            Debug.Log($"[FixBuildSceneGuids] {s.path}: {s.guid} -> {current}");
        }
        if (changed > 0) { EditorBuildSettings.scenes = scenes; AssetDatabase.SaveAssets(); }
        if (verbose || changed > 0) Debug.Log($"[FixBuildSceneGuids] {changed} scene GUID(s) fixed, {scenes.Length} scenes in Build Settings.");
        return changed;
    }
}
#endif
