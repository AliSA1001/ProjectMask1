using System;

// how many lock picks the player has. Static so anything (a shop shelf, a quest reward) can add some
// without needing a reference. Filled from LockpickSettings the first time it is used
public static class LockpickPouch
{
    private static int count = -1;

    public static event Action<int> OnChanged;

    public static int Count => count < 0 ? 0 : count;

    public static void FillIfEmpty(int starting)
    {
        if (count >= 0) return;
        count = starting;
        OnChanged?.Invoke(count);
    }

    public static void Add(int amount)
    {
        if (count < 0) count = 0;
        count += amount;
        OnChanged?.Invoke(count);
    }

    public static bool TryUse()
    {
        if (count <= 0) return false;
        count--;
        OnChanged?.Invoke(count);
        return true;
    }
}
