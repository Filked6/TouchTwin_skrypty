using System;

public static class UIModalState
{
    private static int _openCount = 0;
    public static bool IsBlocked => _openCount > 0;
    public static event Action<bool> OnBlockChanged;

    // Zgłasza otwarcie okna
    public static void Push()
    {
        bool wasBlocked = IsBlocked;
        _openCount++;
        if (!wasBlocked && IsBlocked)
            OnBlockChanged?.Invoke(true);
    }

    // Zgłasza zamknięcie okna
    public static void Pop()
    {
        bool wasBlocked = IsBlocked;
        _openCount = System.Math.Max(0, _openCount - 1);
        if (wasBlocked && !IsBlocked)
            OnBlockChanged?.Invoke(false);
    }
}