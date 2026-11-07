using UnityEngine;
using System.IO;
using System;

public static class DataLogger
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "MonsterChef_Data.csv");

    public static string GetFilePath() => FilePath;

    public static void LogResult(string studentName, string section, string recipe,
                                  int score, int errors, float timeSeconds, int stars)
    {
        try
        {
            bool fileExists = File.Exists(FilePath);
            using (StreamWriter sw = new StreamWriter(FilePath, append: true))
            {
                if (!fileExists)
                {
                    // CSV header
                    sw.WriteLine("Timestamp,StudentName,Section,Recipe,Score,Errors,TimeSeconds,Stars");
                }
                string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                sw.WriteLine($"{ts},\"{Escape(studentName)}\",\"{Escape(section)}\",{recipe},{score},{errors},{timeSeconds:F1},{stars}");
            }
            Debug.Log($"[DataLogger] Saved to {FilePath}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[DataLogger] Failed to log: {ex.Message}");
        }
    }

    static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\"", "\"\"");
    }
}
