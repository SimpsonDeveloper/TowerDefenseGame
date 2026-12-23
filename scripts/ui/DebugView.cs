using System;
using Godot;

namespace towerdefensegame.scripts.ui;

/// <summary>Whether development overlays are drawn. Off in play; F3 flips it.</summary>
public static class DebugView
{
    public static bool On { get; private set; }

    public static event Action Changed;

    public static void Toggle()
    {
        On = !On;
        Changed?.Invoke();
    }

    /// <summary>Show an overlay only while the debug view is on.</summary>
    public static void Follow(CanvasItem overlay) => Follow(overlay, shown => overlay.Visible = shown);

    /// <inheritdoc cref="Follow(CanvasItem)"/>
    public static void Follow(CanvasLayer overlay) => Follow(overlay, shown => overlay.Visible = shown);

    /// <summary>Call <paramref name="show"/> now and on every flip, until the owner leaves the tree.</summary>
    public static void Follow(Node owner, Action<bool> show)
    {
        void Apply() => show(On);
        Apply();
        Changed += Apply;
        owner.TreeExiting += () => Changed -= Apply;
    }
}
