using UnityEngine;
using Firebase.Auth;
using Firebase.Firestore;
using System.Threading.Tasks;
using System.Collections.Generic;

/// <summary>
/// Auth + Firestore user profile access.
/// </summary>
public static class AuthManager
{
    public class LoginResult
    {
        public bool Success;
        public string ErrorMessage;
        public StudentInfo Student;
    }

    public class StudentInfo
    {
        public string Uid;
        public string Email;
        public string DisplayName;
        public string Role;          // "student" | "teacher" | "admin"
        public string GradeLevel;
        public string SectionId;
        public string SectionName;
        public string TeacherId;
        public bool Approved;
    }

    /// <summary> Sign in with email + password, then fetch profile and check approval. </summary>
    public static async Task<LoginResult> LoginAsync(string email, string password)
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
            return Fail("Firebase not initialized yet.");

        try
        {
            var authResult = await FirebaseManager.Instance.Auth
                .SignInWithEmailAndPasswordAsync(email, password);
            var user = authResult.User;

            // Fetch user document
            var profile = await FetchProfileAsync(user.UserId);
            if (profile == null)
                return Fail("Profile not found. Please complete registration on the website first.");

            // Block non-students unless we want teachers to play
            if (profile.Role == "student" && !profile.Approved)
                return Fail("Your account is awaiting teacher approval.");

            // Update lastSeen
            await UpdateLastSeenAsync(user.UserId);

            return new LoginResult { Success = true, Student = profile };
        }
        catch (System.Exception ex)
        {
            return Fail(GetFriendlyError(ex.Message));
        }
    }

    public static async Task<StudentInfo> FetchProfileAsync(string uid)
    {
        var docRef = FirebaseManager.Instance.Firestore
            .Collection("users").Document(uid);
        var snap = await docRef.GetSnapshotAsync();
        if (!snap.Exists) return null;

        var d = snap.ToDictionary();
        return new StudentInfo
        {
            Uid = uid,
            Email = GetStr(d, "email"),
            DisplayName = GetStr(d, "displayName"),
            Role = GetStr(d, "role"),
            GradeLevel = GetStr(d, "gradeLevel"),
            SectionId = GetStr(d, "sectionId"),
            SectionName = GetStr(d, "sectionName"),
            TeacherId = GetStr(d, "teacherId"),
            Approved = GetBool(d, "approved"),
        };
    }

    public static async Task UpdateLastSeenAsync(string uid)
    {
        try
        {
            await FirebaseManager.Instance.Firestore
                .Collection("users").Document(uid)
                .UpdateAsync("lastSeen", FieldValue.ServerTimestamp);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[Auth] UpdateLastSeen failed: {ex.Message}");
        }
    }

    public static void Logout()
    {
        if (FirebaseManager.Instance != null && FirebaseManager.Instance.IsReady)
            FirebaseManager.Instance.Auth.SignOut();
        CurrentStudent = null;
    }

    public static StudentInfo CurrentStudent { get; set; }

    // ── Helpers ──
    static LoginResult Fail(string msg) => new LoginResult { Success = false, ErrorMessage = msg };

    static string GetStr(IDictionary<string, object> d, string key) =>
        d.TryGetValue(key, out var v) && v != null ? v.ToString() : "";

    static bool GetBool(IDictionary<string, object> d, string key) =>
        d.TryGetValue(key, out var v) && v is bool b && b;

    static string GetFriendlyError(string raw)
    {
        if (raw.Contains("INVALID_EMAIL") || raw.Contains("invalid-email")) return "Invalid email format.";
        if (raw.Contains("WRONG_PASSWORD") || raw.Contains("wrong-password")) return "Wrong password.";
        if (raw.Contains("USER_NOT_FOUND") || raw.Contains("user-not-found")) return "No account found with this email.";
        if (raw.Contains("TOO_MANY_REQUESTS")) return "Too many attempts. Try again later.";
        if (raw.Contains("network")) return "No internet connection.";
        if (raw.Contains("INVALID_LOGIN_CREDENTIALS")) return "Wrong email or password.";
        return raw.Length > 100 ? raw.Substring(0, 100) + "..." : raw;
    }
}
