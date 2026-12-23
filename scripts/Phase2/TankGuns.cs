using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The scene's side of a stopped clock: what happens when the day halts for a contact, a stopping place or the range, and the hands on the
/// gunnery station. The rules are in Sights.cs and FireControl.cs.</summary>
public partial class TankScene
{
    /// <summary>Planning, the clock stopped in the middle of the day, or a watch running: the instruments, the files and the guns are free. Using them never stops her.</summary>
    public bool AtInstruments => Cycle.HandsFree;

    void StopClock()
    {
        if (!ScopeOpen) CloseSheets(); // whoever is at the glass already stays there
        var s = Sim;
        Hint = s.Threat.Active ? (s.RadarOnline ? "CONTACT. The clock has stopped." : "SOMETHING IS OUT THERE. The clock has stopped.") + "  [V] GUNNERY STATION   [SPACE] GO SILENT   [ENTER] CARRY ON"
            : s.OnRange ? "RANGE MARKER 9. The guns wait for your word.  [V] GUNNERY STATION   [ENTER] WAIT A WATCH"
            : "HALTED. The clock has stopped.  [V] SCOPE AND RADAR   [T] RADIO   [ENTER] WALK ON";
        Sfx?.Play(s.Threat.Active ? "klaxon" : "toggle", s.Threat.Active ? -12f : -8f, s.Threat.Active ? 0.8f : 1f);
    }

    /// <summary>The hull has put its feet down: new country round it.</summary>
    void NewGround()
    {
        Scope.NewGround();
    }

    /// <summary>Done looking (or firing): the watches run on.</summary>
    public void CarryOn()
    {
        if (Cycle.Phase != DayPhase.Action) return;
        CloseSheets();
        if (!Cycle.CarryOn()) return;
        Hint = "";
        Sfx?.Play("toggle", -8f);
    }

    // ---------- the gunnery station ----------
    public bool PingRadar()
    {
        if (!AtInstruments) return false;
        bool ok = Sim.Sights.Ping();
        if (ok) Guide.Done(Sim, "sights"); else Refuse(Sim.Sights.Report);
        return ok;
    }

    public bool MarkTarget()
    {
        if (!AtInstruments || !Scope.Mark()) { Sfx?.Play("denied"); return false; }
        Sfx?.Play("lock", -4f, 1.2f);
        return true;
    }

    /// <summary>A firing key. The result stays on the station's readout; no card opens unless the shot itself changes the story.</summary>
    public bool Fire(string key)
    {
        if (!AtInstruments) return false;
        if (Sim.WhyNot(key) is { Length: > 0 } why) { Sim.Sights.Report = why.ToUpper() + "."; Sfx?.Play("denied"); return false; }
        Hint = "";
        float loud = GunTable.N(key, "noise");
        Sim.Trigger(key);
        Sfx?.Play("thud", loud >= 30f ? 5f : -4f, key switch { "salvo" => 0.6f, "cannon" => 0.75f, "torpedo" => 0.55f, "bolters" => 1.8f, _ => 1.1f });
        Reload(key);
        if (loud >= 30f) _shake = Mathf.Max(_shake, (key == "salvo" ? 16f : 11f) * Settings.Rumble);
        return true;
    }

    /// <summary>On the range the terminal will also take a report from somebody who has not fired.</summary>
    public void OpenReport()
    {
        if (Cycle.AtInstruments && Sim.OnRange) Interrupt(Sim.ReportCard());
    }
}
