using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MANUAL hand poses, one entry per held item (key = ingredient name, or "Knife (tool)",
/// "Sandok (tool)", "AdoboDish"). Edited live in Play mode with
/// Tools → Monster Chef → Hand Pose Editor; lives at Assets/Resources/HandPoseLibrary.asset
/// (a ScriptableObject, so Play-mode edits are kept and it ships in the APK).
/// FirstPersonArms applies an entry ON TOP of the auto-grip: every section has its own toggle,
/// anything left off stays automatic.
/// Lookup: "SceneName/key" first (scene-only pose), then "key" (all scenes).
/// </summary>
public class HandPoseLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string key;

        [Header("Hand (offset from the automatic wrist pose, in the palm frame)")]
        public bool overrideHand;
        public Vector3 handPos;                 // m, palm frame: x = palm normal (back of hand -> outward), y = thumb side, z = fingers
        public Vector3 handEuler;

        [Header("Fingers (0 = open, 1 = full fist)")]
        public bool overrideFingers;
        public float[] curls = { 0.8f, 0.8f, 0.8f, 0.8f, 0.8f };   // Thumb, Index, Middle, Ring, Pinky
        public float thumbOppose = 45f;         // deg the thumb swings across the palm at curl 1
        public float thumbCurlScale = 0.75f;    // thumb joints bend this fraction of the others

        [Header("Item (pose relative to the palm frame; ingredients / dish only)")]
        public bool overrideItem;
        public Vector3 itemPos;
        public Vector3 itemEuler;

        public bool Any => overrideHand || overrideFingers || overrideItem;
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        foreach (var e in entries) if (e != null && e.key == key) return e;
        return null;
    }

    public Entry Resolve(string scene, string key)
    {
        var e = Find(scene + "/" + key);
        if (e != null && e.Any) return e;
        e = Find(key);
        return e != null && e.Any ? e : null;
    }

    public Entry GetOrAdd(string key)
    {
        var e = Find(key);
        if (e == null) { e = new Entry { key = key }; entries.Add(e); }
        if (e.curls == null || e.curls.Length != 5) e.curls = new float[] { 0.8f, 0.8f, 0.8f, 0.8f, 0.8f };
        return e;
    }

    static HandPoseLibrary inst;
    static bool looked;
    public static HandPoseLibrary Instance
    {
        get
        {
            if (inst == null && !looked) { inst = Resources.Load<HandPoseLibrary>("HandPoseLibrary"); looked = inst != null; }
            return inst;
        }
    }
    /// Editor: point the runtime at a freshly created asset.
    public static void SetInstance(HandPoseLibrary lib) { inst = lib; looked = lib != null; }
}
