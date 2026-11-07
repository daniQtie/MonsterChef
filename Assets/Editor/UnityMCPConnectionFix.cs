#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.AI.MCP.Editor;

/// <summary>
/// Overrides Unity AI Assistant MCP's "Max Direct Connections" cap.
/// Unity ties this to the account's entitlement (paid AI plan = N, free = 0).
/// Free accounts hit "Up to 0 direct connections allowed" → all MCP tool calls
/// fail with "Connection revoked". This script forces the cap to 5.
/// </summary>
[InitializeOnLoad]
public static class UnityMCPConnectionFix
{
    const int OverrideMaxDirect = 5;

    static UnityMCPConnectionFix()
    {
        EditorApplication.delayCall += Apply;
    }

    [MenuItem("Tools/Monster Chef/Firebase/Fix Unity MCP Connection Cap (force MaxDirect=5)")]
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
