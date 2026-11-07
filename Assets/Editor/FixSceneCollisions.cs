using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adobo/Sinigang/Kaldereta/Curry: kapag tumatagos sa walls ang player, i-run ito.
/// - Disables FirstPersonMovement + JoystickMovement (Mini FPC scripts that fight HoldToWalk)
/// - Ensures the player has CapsuleCollider (h=1.8, r=0.3, center 0,0.9,0)
/// - Ensures RoomRoot walls have non-trigger BoxCollider
/// Idempotent. Re-run after rebuilding the scene.
/// </summary>
public static class FixSceneCollisions
{
    [MenuItem("Tools/Monster Chef/Fix Scene Collisions (current scene)")]
    public static void Apply()
    {
        var player = GameObject.Find("First Person Controller Minimal")
                     ?? GameObject.Find("VRPlayer");
        if (player == null)
        {
            Debug.LogError("[FixSceneCollisions] Walang player root nahanap.");
            return;
        }

        // 1) Disable conflicting movement scripts.
        foreach (var mb in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            var n = mb.GetType().Name;
            if (n == "FirstPersonMovement" || n == "JoystickMovement")
            {
                mb.enabled = false;
                Debug.Log($"[FixSceneCollisions] Disabled {n} on {mb.gameObject.name}");
            }
        }

        // 2) Player collider sanity.
        var cap = player.GetComponent<CapsuleCollider>();
        if (cap == null) cap = player.AddComponent<CapsuleCollider>();
        cap.height = 1.8f;
        cap.radius = 0.3f;
        cap.center = new Vector3(0, 0.9f, 0);
        cap.isTrigger = false;

        // Player Rigidbody must be KINEMATIC + no gravity: locomotion is script-driven
        // via transform writes. A dynamic RB depenetrates the player THROUGH thin walls
        // when teleported into them. See HoldToWalk.Awake / CollideAndSlide.
        var rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        // 3) Walls — ensure BoxColliders exist and aren't triggers.
        var room = GameObject.Find("RoomRoot");
        int wallsFixed = 0;
        if (room != null)
        {
            foreach (Transform child in room.transform)
            {
                if (!child.name.StartsWith("Wall_")) continue;
                var bc = child.GetComponent<BoxCollider>();
                if (bc == null) bc = child.gameObject.AddComponent<BoxCollider>();
                bc.isTrigger = false;
                wallsFixed++;
            }
        }

        // 4) Furniture that should also block movement.
        var furn = GameObject.Find("FurnitureRoot");
        int furnFixed = 0;
        if (furn != null)
        {
            string[] blocker = { "StoveCounter", "Fridge", "CookwareCounter",
                                 "EntranceDoor", "StationTable" };
            foreach (Transform t in furn.transform)
            {
                bool isBlocker = false;
                foreach (var b in blocker) if (t.name.StartsWith(b)) { isBlocker = true; break; }
                if (!isBlocker) continue;
                var bc = t.GetComponent<BoxCollider>();
                if (bc == null) bc = t.gameObject.AddComponent<BoxCollider>();
                bc.isTrigger = false;
                furnFixed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[FixSceneCollisions] Done. Walls fixed: {wallsFixed}, furniture fixed: {furnFixed}. I-save mo na ang scene.");
    }
}
