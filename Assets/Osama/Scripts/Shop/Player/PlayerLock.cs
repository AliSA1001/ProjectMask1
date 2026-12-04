using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// freezes the player while a menu or a minigame has the screen, then gives back exactly what it took.
// it never edits Ali's player, it only switches components off and on again at runtime.
//
// guns are found by their class name (Pistol, or anything built on MasterGun), so when Ali's MP40
// and knife show up they get frozen too, without us needing his scripts to compile
public class PlayerLock
{
    private static readonly string[] GunBaseNames = { "MasterGun", "Pistol" };

    private readonly List<Behaviour> locked = new List<Behaviour>();
    private bool pausedClock;
    private bool clockWasRunning;
    private CursorLockMode cursorMode;
    private bool cursorVisible;
    private bool touchedCursor;

    public bool IsLocked { get; private set; }

    // freeCursor: true for menus you click on (the ledger), false for minigames played on the keyboard
    public void Lock(bool freeCursor, bool pauseClock)
    {
        if (IsLocked) return;
        IsLocked = true;

        if (pauseClock && DayManager.instance != null)
        {
            clockWasRunning = DayManager.instance.RunClock;
            DayManager.instance.RunClock = false;
            pausedClock = true;
        }

        if (freeCursor)
        {
            cursorMode = Cursor.lockState;
            cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            touchedCursor = true;
        }

        // input off first, so whatever key was held down stops counting. Every PlayerInput in the scene, not
        // just the player's: Ali's guns, knife and inventory each have their own (1-6, I, R, mouse)
        foreach (PlayerInput input in PlayerInput.all.ToArray()) Add(input);

        Movement player = Movement.instance;
        if (player == null) return;

        Transform root = player.transform;
        Add(player);
        foreach (PlayerCarry carry in root.GetComponentsInChildren<PlayerCarry>(true)) Add(carry);
        foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (IsGun(behaviour)) Add(behaviour);
    }

    public void Release()
    {
        if (!IsLocked) return;
        IsLocked = false;

        for (int i = locked.Count - 1; i >= 0; i--)
            if (locked[i] != null) locked[i].enabled = true;
        locked.Clear();

        if (touchedCursor)
        {
            Cursor.lockState = cursorMode;
            Cursor.visible = cursorVisible;
            touchedCursor = false;
        }

        if (pausedClock && DayManager.instance != null) DayManager.instance.RunClock = clockWasRunning;
        pausedClock = false;
    }

    private void Add(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled || locked.Contains(behaviour)) return;
        behaviour.enabled = false;
        locked.Add(behaviour);
    }

    private static bool IsGun(MonoBehaviour behaviour)
    {
        if (behaviour == null) return false;

        for (Type type = behaviour.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            if (Array.IndexOf(GunBaseNames, type.Name) >= 0) return true;
        return false;
    }
}
