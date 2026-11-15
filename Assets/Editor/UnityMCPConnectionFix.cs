#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.AI.MCP.Editor;

/// <summary>
/// Overrides Unity AI Assistant MCP's "Max Direct Connections" cap.
/// Unity ties this to the account's entitlement (paid AI plan = N, free = 0).
/// Free accounts hit "Up to 0 direct connections allowed" → all MCP tool calls
/// fail with "Connection revoked". This script forces the cap to 20.
/// </summary>
[InitializeOnLoad]
public static class UnityMCPConnectionFix
{
    const int OverrideMaxDirect = 20; // was 5: hit "limit reached (5/5)" with many Claude sessions open (each has its own relay)

    static UnityMCPConnectionFix()
    {
        // Apply right away too: delayCall only fires on the next editor tick, and an UNFOCUSED editor
        // (e.g. the 8 PM loop, or Unity left open in the background) may not tick for a long time after
        // a recompile — MCP then stays "Connection revoked" until someone clicks the Unity window.
        Apply();
        EditorApplication.delayCall += Apply;
        // Unity re-applies the ACCOUNT entitlement (free plan = 0) whenever Account.settings changes —
        // e.g. when the cloud account finishes loading ~30 s after a domain reload. That silently wiped
        // our override → new MCP clients denied ("Your Unity plan doesn't include MCP connections").
        // Re-assert the override every time the policy changes.
        UnityMCPBridge.MaxDirectConnectionsPolicyChanged += OnPolicyChanged;
    }

    static bool s_Reapplying;

    static void OnPolicyChanged()
    {
        if (s_Reapplying) return;
        int current;
        try { current = UnityMCPBridge.MaxDirectConnectionsResolver(); } catch { return; }
        if (current == OverrideMaxDirect || current < 0) return; // already ours, or unlimited
        s_Reapplying = true;
        try { Apply(); } finally { s_Reapplying = false; }
    }

    [MenuItem("Tools/Monster Chef/Firebase/Fix Unity MCP Connection Cap (force MaxDirect=20)")]
    public static void ApplyMenu() => Apply();

    static void Apply()
    {
        try
        {
            UnityMCPBridge.MaxDirectConnectionsResolver = () => OverrideMaxDirect;
            UnityMCPBridge.NotifyMaxDirectConnectionsPolicyChanged();
            Debug.Log($"[MCP Fix] MaxDirect override applied: {OverrideMaxDirect}");
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[MCP Fix] Could not override (package may not be loaded): {ex.Message}");
        }
    }
}
#endif
