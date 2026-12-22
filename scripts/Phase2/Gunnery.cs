using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>Everything that shoots: the two main cannons and their magazine, the siege mortar, the three bolters and their arcs, the
/// torpedo rack and the mine chute.
/// Also the suit rack, which is what people wear when the shooting has gone wrong.</summary>
public sealed partial class TankSim
{
    /// <summary>How far the bolters reach. The main gun has no such limit; a torpedo is only sure at arm's length.</summary>
    public const float BolterRange = 60f, TorpedoRange = 30f, MortarRange = 40f, MineFrom = 15f, MineTo = 60f;
    public const int AmmoPerShell = 4, AmmoPerMine = 2, FilterDays = 3;
    /// <summary>Days of clean filters left on the masks and suits.</summary>
    public int SuitDays = FilterDays;
    /// <summary>The day the loader last packed a shell by hand (once a day).</summary>
    public int PackedDay;

    // ---------- the main guns ----------
    static readonly string[] Breeches = { "cannon", "cannon2" };
    bool BreechCrewed => Breeches.Any(Staffed);
    bool BothCrewed => Breeches.All(Staffed);
    /// <summary>A gun can be laid by eye through the scope, or by hand at either breech.</summary>
    public bool GunCrewed => Staffed("scope") || BreechCrewed;
    public bool CanFire => GunCrewed && !SilentRunning && Shells >= 1f;
    string FireReason => !GunCrewed ? "Nobody at the scope or the breech" : SilentRunning ? "No power" : Shells < 1f ? "No shells" : "";

    /// <summary>Chance that an aimed shot connects, from who is where.</summary>
    public float HitChance => !GunCrewed ? 0f : Mathf.Min(0.95f,
        (Staffed("scope") ? 0.55f : 0.40f) + (Staffed("scope") && BreechCrewed ? 0.20f : 0f) + (Staffed("wartable") ? 0.25f : 0f) + (Staffed("magazine") ? 0.10f : 0f));

    string FireHint => FireReason != "" ? FireReason : RadarOnline ? $"{HitChance * 100f:0}% to hit. 1 shell. Loud." : "Blind fire: likely wasted, very loud.";

    /// <summary>Fire one main gun. Needs someone at the scope or a breech, power and shells.</summary>
    public string Fire()
    {
        if (!GunCrewed) return "NOBODY ON THE GUN - CANNOT FIRE.";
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
        if (Roll() < HitChance) return Destroyed("DIRECT HIT");
        t.Distance = Mathf.Max(0f, t.Distance - 10f);
        return "MISS. The contact is closing on our noise.";
    }

    // ---------- both guns at once ----------
    public bool CanSalvo => CanFire && BothCrewed && Shells >= 2f && RadarOnline;
    /// <summary>Two aimed shots: the chance that at least one of them connects.</summary>
    public float SalvoChance => Mathf.Min(0.98f, 1f - (1f - HitChance) * (1f - HitChance));
    string SalvoHint => !BothCrewed ? "Needs a gunner at BOTH main cannons" : FireReason != "" ? FireReason : Shells < 2f ? "Needs 2 shells" : !RadarOnline ? "Needs the radar"
        : $"{SalvoChance * 100f:0}% that one hits. 2 shells. The loudest thing you own.";

    public string Salvo()
    {
        if (!CanSalvo) return "THE SECOND GUN IS NOT READY.";
        Shells -= 2f;
        NoiseSpike += 55f;
        if (Roll() < SalvoChance) return Destroyed("BOTH GUNS, ONE SHUDDER. HIT");
        Threat.Distance = Mathf.Max(0f, Threat.Distance - 10f);
        return "Two shells, two misses. The deck is still ringing, and the contact is closing on it.";
    }

    // ---------- the siege mortar ----------
    string MortarReason => !Staffed("mortar") ? "Nobody at the SIEGE MORTAR" : SilentRunning ? "No power" : !RadarOnline ? "Needs the radar" : Shells < 1f ? "No shells"
        : Threat.Distance < MortarRange ? $"Too close: it cannot drop inside range {MortarRange:0}" : "";
    public bool CanMortar => MortarReason == "";

    public string Mortar()
    {
        if (!CanMortar) return $"{MortarReason.ToUpper()}.";
        Shells -= 1f;
        NoiseSpike += 16f;
        if (Roll() < 0.6) return Destroyed("A long wait, then a thump a long way off. MORTAR ON TARGET");
        Threat.Distance = Mathf.Min(115f, Threat.Distance + 10f);
        return "The bomb falls wide. The contact shies away from where it landed.";
    }

    /// <summary>The long guns, offered while a contact is still out there.</summary>
    GameEvent LongRange(GameEvent e) => e
        .Add("FIRE BOTH GUNS", Salvo, SalvoHint, CanSalvo)
        .Add("DROP A MORTAR BOMB", Mortar, MortarReason is { Length: > 0 } no ? no : "60%. 1 shell, half the noise of a main gun.", CanMortar);

    // ---------- the mine chute ----------
    /// <summary>A manned chute leaves a contact mine in the way of whatever is following. Gravity does the work, so it needs neither power nor radar.</summary>
    void LayMine()
    {
        var t = Threat;
        if (!t.Active || !Staffed("mines") || Ammo < AmmoPerMine || t.Distance > MineTo || t.Distance <= MineFrom) return;
        Ammo -= AmmoPerMine;
        t.Distance += 25f;
        NoiseSpike += 3f;
        Say($"MINE CHUTE: one away. Something finds it behind us, and falls back to range {t.Distance:0}.");
    }

    string Destroyed(string how)
    {
        Threat.Active = false;
        Compliance = Mathf.Min(100f, Compliance + 3f);
        return $"{how}. {Threat.Kind} destroyed.";
    }

    // ---------- the bolters ----------
    /// <summary>The bolter that covers a bearing: port on the left of the hull, starboard on the right.</summary>
    public static string BolterFor(float bearing) => Mathf.PosMod(bearing, 360f) >= 180f ? "mgport" : "mgstar";
    /// <summary>Something on the hull itself can also be reached from below.</summary>
    bool OnTarget(bool touching) => Staffed(BolterFor(Threat.Bearing)) || touching && Staffed("mgbelly");
    string BolterReason(bool touching) => !OnTarget(touching) ? $"Needs a gunner at the {TankLayout.NameOf(BolterFor(Threat.Bearing))}{(touching ? " or the BELLY GUN" : "")}" : Ammo < 1f ? "No ammo" : "";

    /// <summary>A manned bolter holds off anything that comes into its arc during a watch. Hand-fed, so it needs no power, but the crew keep quiet in Silent Running.</summary>
    void HoldOff()
    {
        var t = Threat;
        if (!t.Active || SilentRunning || t.Distance > BolterRange || t.Distance <= 15f || Ammo < 1f || !OnTarget(false)) return;
        Ammo -= 1f;
        t.Distance += 14f;
        NoiseSpike += 6f;
        Say($"{TankLayout.NameOf(BolterFor(t.Bearing))}: a long burst into the dark. The contact backs off to range {t.Distance:0}.");
    }

    /// <summary>Hull damage from something on the outside. A gunner who is awake and has ammunition halves it.</summary>
    float ImpactDamage()
    {
        if (!OnTarget(true) || Ammo < 1f) return 12f;
        Ammo -= 1f;
        return 6f;
    }

    string Rake()
    {
        Ammo = Mathf.Max(0f, Ammo - 1f);
        NoiseSpike += 15f;
        if (Roll() < 0.6) { Threat.Active = false; return "The bolter chews along the plating until nothing is holding on to it."; }
        Threat.Distance = 45f;
        return "It lets go. You can hear it circling, out past the end of the tracers.";
    }

    // ---------- the torpedo ----------
    string TorpedoReason => !Staffed("torpedo") ? "Nobody at the TORPEDO RACK" : Shells < 2f ? "Needs 2 shells" : "";

    string Torpedo()
    {
        Shells -= 2f;
        NoiseSpike += 45f;
        Hull = Mathf.Max(0f, Hull - 3f);
        if (Roll() < 0.85) return Destroyed("The deck jumps. TORPEDO AWAY, and then nothing left to hear");
        Threat.Distance = 60f;
        return "The torpedo runs wide. Whatever it is has learned to keep its distance.";
    }

    /// <summary>The close-in weapons, offered while something is on the hull.</summary>
    GameEvent CloseIn(GameEvent e) => e
        .Add("RAKE IT WITH THE BOLTERS", Rake, BolterReason(true) is { Length: > 0 } why ? why : "60% to tear it off. 1 ammo.", BolterReason(true) == "")
        .Add("LAUNCH A TORPEDO", Torpedo, TorpedoReason is { Length: > 0 } no ? no : "85%. 2 shells, -3 hull, and everything hears it. Works blind and dark.", TorpedoReason == "");

    // ---------- quiet-watch work ----------
    /// <summary>The loader packs a shell from loose rounds; whoever has the suit rack changes the filters.</summary>
    void ResolveArmoury()
    {
        if (Staffed("magazine") && CanPack)
        {
            Ammo -= AmmoPerShell;
            Shells += 1f;
            PackedDay = Day;
            Say($"MAGAZINE: {AmmoPerShell} ammo hand-packed into a shell. {Shells:0} ready.");
        }
        if (Staffed("cbrn") && SuitDays < FilterDays)
        {
            SuitDays = FilterDays;
            Say("SUIT RACK: filters changed on every mask and suit.");
        }
    }

    public bool CanPack => !Threat.Active && PackedDay != Day && Ammo >= AmmoPerShell;
    /// <summary>What a watch beside an overheating core costs: half in a suit that still works.</summary>
    float RadiationDose => SuitDays > 0 ? 7.5f : 15f;
}
