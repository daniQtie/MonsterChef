using UnityEngine;
using Firebase.Firestore;
using System.Collections.Generic;

public static class FirestoreScoreLogger
{
    public static async void LogScore(string recipe, int score, int errors, float timeSeconds, int stars)
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
        {
            Debug.LogWarning("[Score] Firebase not ready, score not uploaded.");
            return;
        }

        var student = AuthManager.CurrentStudent;
        if (student == null)
        {
            Debug.LogWarning("[Score] No logged-in student, score not uploaded.");
            return;
        }

        try
        {
            var data = new Dictionary<string, object>
            {
                { "studentId", student.Uid },
                { "studentName", student.DisplayName },
                { "sectionId", student.SectionId },
                { "sectionName", student.SectionName },
                { "teacherId", student.TeacherId },
                { "recipe", recipe },
                { "score", score },
                { "errors", errors },
                { "timeSeconds", timeSeconds },
                { "stars", stars },
                { "completedAt", FieldValue.ServerTimestamp },
            };

            await FirebaseManager.Instance.Firestore
                .Collection("scores")
                .AddAsync(data);

            Debug.Log($"[Score] Uploaded to Firestore: {recipe} = {score}");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[Score] Upload failed: {ex.Message}");
        }
    }
}
