using System;
using Godot;
using IronCoffin.Audio;

namespace IronCoffin.Core;

/// <summary>The one way out of the game. Quitting straight from a frame used to crash now and then (3 runs in 112). The stack traces point at the .NET finalizer thread still handing
/// thousands of dropped Godot objects back to an engine that was already taking itself apart. So: silence the audio, take the scene down, let the
/// audio thread and the deletion queue catch up for a moment, have .NET finish its own cleaning while the engine is still whole, and only then
/// tell the tree to quit. Everything that ends the program goes through `App.Quit` (menu, pause, window close, checks, screenshots).</summary>
public sealed class Shutdown
{
    /// <summary>Real time given to the audio thread to let go of what it was playing.</summary>
    const double Settle = 0.15;
    const int Frames = 4;
    readonly int _code;
    double _t;
    int _frames;

    public Shutdown(SceneTree tree, Sfx sfx, Ambience ambience, int code)
    {
        _code = code;
        tree.Paused = false;
        ambience.ProcessMode = Node.ProcessModeEnum.Disabled;
        sfx.Silence();
        foreach (var child in tree.Root.GetChildren())
            if (child is not App) child.QueueFree();
    }

    /// <summary>Once a frame. True when the tree has been told to quit.</summary>
    public bool Tick(SceneTree tree, double dt)
    {
        _t += dt;
        if (++_frames < Frames || _t < Settle) return false;
        Art.Forget();
        CrewSheets.Forget();
        for (int i = 0; i < 2; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        tree.Quit(_code);
        return true;
    }
}
