using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>External contact. Never seen directly (zero windows): only radar blips, hull thuds and log text.</summary>
public sealed class Threat
{
    public bool Active;
    public float Distance = 100f, Bearing, AttackTimer, SpawnTimer = 25f;
    public string Kind = "";
    public static readonly string[] Kinds = { "HUNTER-KILLER", "SCAVENGER SWARM", "UNKNOWN MASS", "ENEMY WALKER" };
}

public sealed partial class TankSim
{
    void TickThreat(float dt)
    {
        var t = Threat;
        _pingTimer -= dt;
        if (RadarOnline && _pingTimer <= 0f) { _pingTimer = 2.5f; Ping?.Invoke(); }

        if (!t.Active)
        {
            t.SpawnTimer -= dt;
            if (t.SpawnTimer > 0f) return;
            t.Active = true;
            t.Distance = 100f;
            t.Bearing = (float)(Roll() * 360.0);
            t.Kind = Threat.Kinds[(int)(Roll() * Threat.Kinds.Length) % Threat.Kinds.Length];
            Say(RadarOnline ? $"RADAR: new contact, bearing {t.Bearing:000}. Profile: {t.Kind}." : "Something scrapes the outer hull far aft. Radar is dark.");
            return;
        }

        // noise draws it in; silence makes it lose the scent
        float approach = (Noise - 15f) * 0.06f;
        t.Distance = Mathf.Clamp(t.Distance - approach * dt, 0f, 130f);
        t.Bearing = Mathf.PosMod(t.Bearing + 4f * dt, 360f);
        if (t.Distance >= 120f)
        {
            t.Active = false;
            t.SpawnTimer = 40f + (float)Roll() * 30f;
            Say(RadarOnline ? "RADAR: contact lost. It's moving away." : "The scraping has stopped. For now.");
            return;
        }
        if (t.Distance > 12f) return;
        t.AttackTimer -= dt;
        if (t.AttackTimer > 0f) return;
        t.AttackTimer = 4f;
        Hull = Mathf.Max(0f, Hull - 6f);
        foreach (var h in Humans) h.Stress = Mathf.Min(100f, h.Stress + 3f);
        Thud?.Invoke();
        Say(RadarOnline ? $"THUD. {t.Kind} on the hull! Hull {Hull:0}%." : $"THUD... THUD... something is on the hull. Hull {Hull:0}%.");
    }

    /// <summary>Fire the main gun. Requires a staffed scope, power and shells.</summary>
    public string Fire()
    {
        if (!Staffed("scope")) return "SCOPE UNMANNED - CANNOT FIRE.";
        if (SilentRunning) return "GUNS ARE DEAD - SILENT RUNNING.";
        if (Shells < 1f) return "NO SHELLS LEFT.";
        Shells -= 1f;
        NoiseSpike += 35f;
        var t = Threat;
        if (!RadarOnline)
        {
            if (t.Active && Roll() < 0.15) { t.Distance += 30f; return "BLIND SHOT... a shriek on the hull. Maybe a hit? Our position is exposed."; }
            return "BLIND FIRE: shell wasted. Everything out there heard that.";
        }
        if (!t.Active) return "Fired at empty radar. Shell wasted and noise spiked.";
        double chance = 0.55 + (Staffed("wartable") ? 0.25 : 0.0);
        if (Roll() < chance)
        {
            t.Active = false;
            t.SpawnTimer = 45f + (float)Roll() * 30f;
            Compliance = Mathf.Min(100f, Compliance + 3f);
            return $"DIRECT HIT. {t.Kind} destroyed.";
        }
        t.Distance = Mathf.Max(0f, t.Distance - 10f);
        return "MISS. The contact is closing on our noise.";
    }
}
