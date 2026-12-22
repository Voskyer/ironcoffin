using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>Everything that shoots: the two main cannons and their magazine, the siege mortar, the three bolters and their arcs, the
/// torpedo rack and the mine chute. Every number comes from GunTable (data/balance/gunnery.json) and every shot is written into Gunlog.
/// Also the suit rack, which is what people wear when the shooting has gone wrong.</summary>
public sealed partial class TankSim
{
    static float N(string gun, string key) => GunTable.N(gun, key);
    /// <summary>How far the bolters reach. The main gun has no such limit; a torpedo is only sure at arm's length.</summary>
    public static float BolterRange => N("bolters", "range_max");
    public static float TorpedoRange => N("torpedo", "range_sure");
    public static float MortarRange => N("mortar", "range_min");
    public static float MineFrom => N("mines", "range_min");
    public static float MineTo => N("mines", "range_max");
    public static float AmmoPerMine => N("mines", "ammo");
    public static float AmmoPerShell => GunTable.Stores("ammo_per_packed_shell");
    public static int FilterDays => (int)GunTable.Stores("filter_days");
    /// <summary>Days of clean filters left on the masks and suits.</summary>
    public int SuitDays = FilterDays;
    /// <summary>The day the loader last packed a shell by hand (once a day).</summary>
    public int PackedDay;
    /// <summary>The last day a gun drill was run in the simulator pods (0 = never). It wears off after the day that follows.</summary>
    public int DrilledDay;
    public bool Drilled => DrilledDay > 0 && DrilledDay >= Day - 1;
    /// <summary>Every shot fired and what it did (the [G] panel).</summary>
    public readonly GunLog Gunlog = new();

    /// <summary>Write a shot down. `from` is the range when the trigger was pulled; the contact's state now says how it ended.</summary>
    void Record(string gun, float chance, bool hit, string result, float from, float shells = 0f, float ammo = 0f, float noise = 0f) =>
        Gunlog.Add(new Shot(Day, Watch, gun, chance, hit, shells, ammo, noise, from, from < 0f || Threat.Active ? Threat.Distance : -1f, result));

    // ---------- the main guns ----------
    static readonly string[] Breeches = { "cannon", "cannon2" };
    bool BreechCrewed => Breeches.Any(Staffed);
    bool BothCrewed => Breeches.All(Staffed);
    /// <summary>A gun can be laid by eye through the scope, or by hand at either breech.</summary>
    public bool GunCrewed => Staffed("scope") || BreechCrewed;
    public bool CanFire => FireReason == "";
    string FireReason => !GunCrewed ? "Nobody at the scope or the breech" : SilentRunning ? "No power" : Shells < N("cannon", "shells") ? "No shells" : "";
    /// <summary>The gun that answers: the second one only when it alone has somebody at the breech.</summary>
    string FiringGun => Staffed("cannon2") && !Staffed("cannon") ? "cannon2" : "cannon";

    /// <summary>Chance that an aimed shot connects, from who is where.</summary>
    public float HitChance => !GunCrewed ? 0f : Mathf.Min(N("cannon", "chance_cap"), (Threat.Active ? GunTable.ClassHit(Threat.Kind) : 0f) +
        N("cannon", Staffed("scope") ? "chance_scope" : "chance_breech") + (Staffed("scope") && BreechCrewed ? N("cannon", "bonus_scope_and_breech") : 0f)
        + (Staffed("wartable") ? N("cannon", "bonus_wartable") : 0f) + (Staffed("magazine") ? N("cannon", "bonus_magazine") : 0f) + (Drilled ? N("cannon", "bonus_drilled") : 0f));

    string FireHint => FireReason != "" ? FireReason : RadarOnline ? $"{HitChance * 100f:0}% to hit. {N("cannon", "shells"):0} shell. Loud." : "Blind fire: likely wasted, very loud.";

    /// <summary>Fire one main gun. Needs someone at the scope or a breech, power and shells.</summary>
    public string Fire()
    {
        if (!GunCrewed) return "NOBODY ON THE GUN - CANNOT FIRE.";
        if (SilentRunning) return "GUNS ARE DEAD - SILENT RUNNING.";
        if (!CanFire) return "NO SHELLS LEFT.";
        var t = Threat;
        string gun = FiringGun;
        float shells = N(gun, "shells"), noise = N(gun, "noise"), from = t.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        void Log(float chance, bool hit, string result, float at) => Record(gun, chance, hit, result, at, shells: shells, noise: noise);
        if (!RadarOnline)
        {
            float blind = t.Active ? N(gun, "chance_blind") : 0f;
            if (t.Active && Roll() < blind) { t.Distance += N(gun, "blind_hit_drives_off"); Log(blind, true, "BLIND HIT?", -1f); return "BLIND SHOT... a shriek on the hull. Maybe a hit? Our position is exposed."; }
            Log(blind, false, "BLIND MISS", -1f);
            return "BLIND FIRE: shell wasted. Everything out there heard that.";
        }
        if (!t.Active) { Log(0f, false, "NOTHING THERE", -1f); return "Fired at empty radar. Shell wasted and noise spiked."; }
        float chance = HitChance;
        if (Roll() < chance) { string how = Destroyed("DIRECT HIT"); Log(chance, true, "HIT", from); return how; }
        t.Distance = Mathf.Max(0f, t.Distance - N(gun, "miss_draws_in"));
        Log(chance, false, "MISS", from);
        return "MISS. The contact is closing on our noise.";
    }

    // ---------- both guns at once ----------
    public bool CanSalvo => SalvoReason == "";
    /// <summary>Two aimed shots: the chance that at least one of them connects.</summary>
    public float SalvoChance => Mathf.Min(N("salvo", "chance_cap"), 1f - (1f - HitChance) * (1f - HitChance));
    string SalvoReason => !BothCrewed ? "Needs a gunner at BOTH main cannons" : FireReason != "" ? FireReason : Shells < N("salvo", "shells") ? $"Needs {N("salvo", "shells"):0} shells" : !RadarOnline ? "Needs the radar" : "";
    string SalvoHint => SalvoReason != "" ? SalvoReason : $"{SalvoChance * 100f:0}% that one hits. {N("salvo", "shells"):0} shells. The loudest thing you own.";

    public string Salvo()
    {
        if (!CanSalvo) return "THE SECOND GUN IS NOT READY.";
        float shells = N("salvo", "shells"), noise = N("salvo", "noise"), chance = SalvoChance, from = Threat.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        string said = hit ? Destroyed("BOTH GUNS, ONE SHUDDER. HIT") : "Two shells, two misses. The deck is still ringing, and the contact is closing on it.";
        if (!hit) Threat.Distance = Mathf.Max(0f, Threat.Distance - N("salvo", "miss_draws_in"));
        Record("salvo", chance, hit, hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        return said;
    }

    // ---------- the siege mortar ----------
    string MortarReason => !Staffed("mortar") ? "Nobody at the SIEGE MORTAR" : SilentRunning ? "No power" : !RadarOnline ? "Needs the radar" : Shells < N("mortar", "shells") ? "No shells"
        : Threat.Distance < MortarRange ? $"Too close: it cannot drop inside range {MortarRange:0}" : "";
    public bool CanMortar => MortarReason == "";

    public string Mortar()
    {
        if (!CanMortar) return $"{MortarReason.ToUpper()}.";
        float shells = N("mortar", "shells"), noise = N("mortar", "noise"), chance = N("mortar", "chance"), from = Threat.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        string said = hit ? Destroyed("A long wait, then a thump a long way off. MORTAR ON TARGET") : "The bomb falls wide. The contact shies away from where it landed.";
        if (!hit) Threat.Distance = Mathf.Min(115f, Threat.Distance + N("mortar", "miss_drives_off"));
        Record("mortar", chance, hit, hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        return said;
    }

    /// <summary>The long guns, offered while a contact is still out there.</summary>
    GameEvent LongRange(GameEvent e) => e
        .Add("FIRE BOTH GUNS", Salvo, SalvoHint, CanSalvo)
        .Add("DROP A MORTAR BOMB", Mortar, MortarReason is { Length: > 0 } no ? no : $"{N("mortar", "chance") * 100f:0}%. {N("mortar", "shells"):0} shell, much quieter than a main gun.", CanMortar);

    // ---------- the mine chute ----------
    /// <summary>A manned chute leaves a contact mine in the way of whatever is following. Gravity does the work, so it needs neither power nor radar.</summary>
    void LayMine()
    {
        var t = Threat;
        if (!t.Active || !Staffed("mines") || Ammo < AmmoPerMine || t.Distance > MineTo || t.Distance <= MineFrom) return;
        float from = t.Distance;
        Ammo -= AmmoPerMine;
        t.Distance += N("mines", "drives_off");
        NoiseSpike += N("mines", "noise");
        Record("mines", 1f, true, "DRIVEN OFF", from, ammo: AmmoPerMine, noise: N("mines", "noise"));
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
    /// <summary>Which of the hand-fed guns does the work: the side bolter if somebody is on it, else the belly gun.</summary>
    string CloseGun => Staffed(BolterFor(Threat.Bearing)) ? "bolters" : "mgbelly";
    string BolterReason(bool touching) => !OnTarget(touching) ? $"Needs a gunner at the {TankLayout.NameOf(BolterFor(Threat.Bearing))}{(touching ? " or the BELLY GUN" : "")}" : Ammo < N(CloseGun, "ammo") ? "No ammo" : "";

    /// <summary>A manned bolter holds off anything that comes into its arc during a watch. Hand-fed, so it needs no power, but the crew keep quiet in Silent Running.</summary>
    void HoldOff()
    {
        var t = Threat;
        float ammo = N("bolters", "ammo"), noise = N("bolters", "watch_noise"), from = t.Distance;
        if (!t.Active || SilentRunning || t.Distance > BolterRange || t.Distance <= 15f || Ammo < ammo || !OnTarget(false)) return;
        Ammo -= ammo;
        t.Distance += N("bolters", "watch_drives_off");
        NoiseSpike += noise;
        Record("bolters", 1f, true, "DRIVEN OFF", from, ammo: ammo, noise: noise);
        Say($"{TankLayout.NameOf(BolterFor(t.Bearing))}: a long burst into the dark. The contact backs off to range {t.Distance:0}.");
    }

    /// <summary>Hull damage from something on the outside. A gunner who is awake and has ammunition halves it.</summary>
    float ImpactDamage()
    {
        float size = GunTable.ClassDamage(Threat.Kind), full = GunTable.Hull("impact_damage") * size, ammo = N(CloseGun, "ammo");
        if (!OnTarget(true) || Ammo < ammo) return full;
        float held = GunTable.Hull("impact_damage_defended") * size;
        Ammo -= ammo;
        Record(CloseGun, 1f, true, $"HULL SAVED {full - held:0}%", Threat.Distance, ammo: ammo);
        return held;
    }

    string Rake()
    {
        string gun = CloseGun;
        float ammo = N(gun, "ammo"), noise = N(gun, "noise"), chance = N(gun, "chance"), from = Threat.Distance;
        Ammo = Mathf.Max(0f, Ammo - ammo);
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        if (hit) Threat.Active = false; else Threat.Distance = N(gun, "miss_leaves_at");
        Record(gun, chance, hit, hit ? "TORN OFF" : "LET GO", from, ammo: ammo, noise: noise);
        return hit ? "The bolter chews along the plating until nothing is holding on to it." : "It lets go. You can hear it circling, out past the end of the tracers.";
    }

    // ---------- the torpedo ----------
    string TorpedoReason => !Staffed("torpedo") ? "Nobody at the TORPEDO RACK" : Shells < N("torpedo", "shells") ? $"Needs {N("torpedo", "shells"):0} shells" : "";

    string Torpedo()
    {
        float shells = N("torpedo", "shells"), noise = N("torpedo", "noise"), chance = N("torpedo", "chance"), from = Threat.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        Hull = Mathf.Max(0f, Hull - N("torpedo", "hull_cost"));
        bool hit = Roll() < chance;
        string said = hit ? Destroyed("The deck jumps. TORPEDO AWAY, and then nothing left to hear") : "The torpedo runs wide. Whatever it is has learned to keep its distance.";
        if (!hit) Threat.Distance = N("torpedo", "miss_leaves_at");
        Record("torpedo", chance, hit, hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        return said;
    }

    /// <summary>The close-in weapons, offered while something is on the hull.</summary>
    GameEvent CloseIn(GameEvent e) => e
        .Add("RAKE IT WITH THE BOLTERS", Rake, BolterReason(true) is { Length: > 0 } why ? why : $"{N(CloseGun, "chance") * 100f:0}% to tear it off. {N(CloseGun, "ammo"):0} ammo.", BolterReason(true) == "")
        .Add("LAUNCH A TORPEDO", Torpedo, TorpedoReason is { Length: > 0 } no ? no : $"{N("torpedo", "chance") * 100f:0}%. {N("torpedo", "shells"):0} shells, -{N("torpedo", "hull_cost"):0} hull, and everything hears it. Works blind and dark.", TorpedoReason == "");

    /// <summary>Whether a weapon would work this moment, in a few words, for the gunnery log.</summary>
    public (bool ready, string say) Ready(string gun)
    {
        string Close(bool manned) => !manned ? "Nobody on it" : Ammo < N(gun, "ammo") ? "No ammo" : "";
        string why = gun switch
        {
            "cannon" or "cannon2" => !Staffed(gun) && !Staffed("scope") ? "Nobody on it" : FireReason,
            "salvo" => !BothCrewed ? "Needs both breeches" : SalvoReason, "mortar" => !Staffed("mortar") ? "Nobody on it" : !Threat.Active && Shells >= N(gun, "shells") && RadarOnline ? "" : Threat.Active && Threat.Distance < MortarRange ? "Contact too close" : MortarReason,
            "mines" => Close(Staffed("mines")), "bolters" => Close(Staffed("mgport") || Staffed("mgstar")), "mgbelly" => Close(Staffed("mgbelly")),
            _ => !Staffed("torpedo") ? "Nobody on it" : TorpedoReason,
        };
        if (why != "") return (false, why);
        float chance = gun switch { "cannon" or "cannon2" => RadarOnline ? HitChance : N(gun, "chance_blind"), "salvo" => SalvoChance, _ => N(gun, "chance") };
        return (true, chance > 0f ? $"READY, {chance * 100f:0}%{(gun is "cannon" or "cannon2" && !RadarOnline ? " BLIND" : "")}" : "READY");
    }

    // ---------- quiet-watch work ----------
    /// <summary>The loader packs a shell from loose rounds; whoever has the suit rack changes the filters.</summary>
    void ResolveArmoury()
    {
        if (Staffed("magazine") && CanPack)
        {
            Ammo -= AmmoPerShell;
            Shells += 1f;
            PackedDay = Day;
            Say($"MAGAZINE: {AmmoPerShell:0} ammo hand-packed into a shell. {Shells:0} ready.");
        }
        if (Staffed(SimBay.Id) && !SilentRunning)
        {
            if (DrilledDay != Day) Say($"SIMULATOR BAY: gun drill run and scored. The main guns shoot +{N("cannon", "bonus_drilled") * 100f:0}% until tomorrow night.");
            DrilledDay = Day;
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
