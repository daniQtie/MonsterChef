using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using System.Threading.Tasks;

/// <summary>
/// Singleton that initializes Firebase and exposes Auth + Firestore.
/// Must exist in the very first scene (ProfileScene replaced by LoginScene).
/// </summary>
public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance { get; private set; }

    public FirebaseAuth Auth { get; private set; }
    public FirebaseFirestore Firestore { get; private set; }
    public bool IsReady { get; private set; } = false;

    public static event System.Action OnReady;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        Init();
    }

    async void Init()
    {
        try
        {
            Debug.Log("[Firebase] Checking dependencies...");
            var depStatus = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (depStatus != DependencyStatus.Available)
            {
                Debug.LogError($"[Firebase] Dependencies missing: {depStatus}");
                return;
            }

            FirebaseApp app = FirebaseApp.DefaultInstance;
            Auth = FirebaseAuth.DefaultInstance;
            Firestore = FirebaseFirestore.DefaultInstance;

            IsReady = true;
            Debug.Log("[Firebase] Ready ✓");
            OnReady?.Invoke();
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[Firebase] Init exception: {ex.Message}\n{ex.StackTrace}");
        }
    }
}
