using Godot;

namespace IronCoffin.Phase2;

/// <summary>External contact. Never seen directly (zero windows): only radar blips, hull thuds and log text.</summary>
public sealed class Threat
{
    public bool Active;
    public float Distance = 100f, Bearing;
    public string Kind = "";
    public static readonly string[] Kinds = { "HUNTER-KILLER", "SCAVENGER SWARM", "UNKNOWN MASS", "ENEMY WALKER" };
}

public sealed partial class TankSim
{
    /// <summary>Spawn chance per watch while no contact is tracked.</summary>
    public float ContactChance = 0.3f;

    void ResolveThreat()
    {
        var t = Threat;
        if (RadarOnline) Ping?.Invoke();
        if (!t.Active)
        {
            if (Roll() >= ContactChance) return;
            t.Active = true;
            t.Distance = 80f + (float)Roll() * 20f;
            t.Bearing = (float)(Roll() * 360.0);
            t.Kind = Threat.Kinds[(int)(Roll() * Threat.Kinds.Length) % Threat.Kinds.Length];
            Events.Enqueue(ContactEvent());
            return;
        }

        // noise draws it in; silence makes it lose the scent
        t.Distance = Mathf.Clamp(t.Distance - (Noise - 15f) * 2.2f, 0f, 130f);
        t.Bearing = Mathf.PosMod(t.Bearing + 25f, 360f);
        if (t.Distance >= 120f)
        {
            t.Active = false;
            Say(RadarOnline ? "RADAR: contact lost. It moved away." : "The scraping stopped during the watch.");
            return;
        }
        if (t.Distance > 15f)
        {
            if (RadarOnline) Say($"RADAR: {t.Kind} holding at range {t.Distance:0}, bearing {t.Bearing:000}.", false);
            return;
        }
        Hull = Mathf.Max(0f, Hull - 12f);
        foreach (var h in Living) h.Stress = Mathf.Min(100f, h.Stress + 5f);
        Overnight.Add("impact");
        Thud?.Invoke();
        Say($"HULL IMPACT during the {WatchNames[Watch]}. Hull {Hull:0}%.");
        Events.Enqueue(HullImpactEvent());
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
            Compliance = Mathf.Min(100f, Compliance + 3f);
            return $"DIRECT HIT. {t.Kind} destroyed.";
        }
        t.Distance = Mathf.Max(0f, t.Distance - 10f);
        return "MISS. The contact is closing on our noise.";
    }
}
