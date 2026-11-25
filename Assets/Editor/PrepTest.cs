#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Tools → Monster Chef → Prep Test (Sinigang / Adobo). Opens a "Preparing the Dish" scene, enters Play and
/// PrepTestRunner plays the level (distractors → MALI, all required → GOOD JOB → NEXT LEVEL).
/// Result: TestReports/PrepTest/result.json (`pass`) + screenshots. Nightly loop: PrepTest.Run(scene).
/// </summary>
[InitializeOnLoad]
public static class PrepTest
{
    static PrepTest()
    {
        EditorApplication.update += PollDone;
    }

    [MenuItem("Tools/Monster Chef/Sinigang/Prep Test (SinigangPrepScene)")]
    public static void RunSinigang() => Run("Assets/Scenes/SinigangPrepScene.unity");

    [MenuItem("Tools/Monster Chef/Curry/Prep Test (CurryPrepScene)")]
    public static void RunCurry() => Run("Assets/Scenes/CurryPrepScene.unity");

    [MenuItem("Tools/Monster Chef/Kaldereta/Prep Test (KalderetaPrepScene)")]
    public static void RunKaldereta() => Run("Assets/Scenes/KalderetaPrepScene.unity");

    [MenuItem("Tools/Monster Chef/Prep Test (AdoboPrepScene)")]
    public static void RunAdobo() => Run("Assets/Scenes/AdoboPrepScene.unity");

    public static void Run(string scenePath)
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        string dir = PrepTestRunner.Dir;
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir))
            try { File.Delete(f); } catch (System.Exception e) { Debug.LogWarning("[PrepTest] " + e.Message); }
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PlayerPrefs.SetInt(PrepTestRunner.RunKey, 1);
        PlayerPrefs.SetInt(PrepTestRunner.DoneKey, 0);
        PlayerPrefs.Save();
        Debug.Log("[PrepTest] Starting " + Path.GetFileNameWithoutExtension(scenePath));
        EditorApplication.isPlaying = true;
    }

    static void PollDone()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (PlayerPrefs.GetInt(PrepTestRunner.DoneKey, 0) != 1) return;
        PlayerPrefs.SetInt(PrepTestRunner.DoneKey, 0); PlayerPrefs.Save();
        string json = Path.Combine(PrepTestRunner.Dir, "result.json");
        if (File.Exists(json)) Debug.Log("[PrepTest] DONE → " + Path.GetFullPath(json));
    }
}
#endif
