using System;
using System.IO;
using UnityEngine;

public class FileLogger : MonoBehaviour
{
    public string filePath;

    private StreamWriter _writer;

    // Metoda wywoływana przy inicjalizacji obiektu, ustawia ścieżkę do pliku logu i rejestruje obsługę logowania
    void Awake()
    {
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        if (string.IsNullOrEmpty(filePath))
        {
#if UNITY_EDITOR
            filePath = Path.Combine(Application.dataPath, "../GameLog.txt");
#else
            filePath = Path.Combine(Application.persistentDataPath, "GameLog.txt");
#endif
        }

        try
        {
            _writer = new StreamWriter(filePath, append: false) { AutoFlush = true };
            _writer.WriteLine($"=== Log rozpoczęty: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            Debug.Log($"[FileLogger] Zapis logów do: {Path.GetFullPath(filePath)}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[FileLogger] Nie udało się otworzyć pliku logu '{filePath}': {ex.Message}");
        }

        Application.logMessageReceived += HandleLog;
    }

    // Metoda obsługująca zdarzenia logowania w Unity
    private void HandleLog(string logString, string stackTrace, LogType type)
    {
        if (_writer == null) return;

        string prefix = type switch
        {
            LogType.Error => "[ERROR]",
            LogType.Exception => "[EXCEPTION]",
            LogType.Warning => "[WARN]",
            LogType.Assert => "[ASSERT]",
            _ => "[LOG]"
        };

        try
        {
            _writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {prefix} {logString}");

            if ((type == LogType.Error || type == LogType.Exception) && !string.IsNullOrEmpty(stackTrace))
            {
                _writer.WriteLine(stackTrace);
            }
        }
        catch
        {
        }
    }

    void OnApplicationQuit() => Cleanup();
    void OnDestroy() => Cleanup();

    // Metoda do czyszczenia zasobów i zamykania pliku logu
    private void Cleanup()
    {
        Application.logMessageReceived -= HandleLog;
        if (_writer != null)
        {
            try
            {
                _writer.WriteLine($"=== Log zakończony: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
                _writer.Close();
            }
            catch { }
            _writer = null;
        }
    }
}