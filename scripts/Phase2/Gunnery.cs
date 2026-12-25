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
    /// <summary>With this much loose ammo under the bunks a loader packs several shells in the same watch (v0.35): late in a run small rounds pile up and shells do not.</summary>
    static int Packs(float ammo) => ammo >= GunTable.Stores("ammo_deep") ? (int)GunTable.Stores("packed_when_deep") : 1;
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
    /// <summary>The gun that answers: the second one when it alone has somebody at the breech, or the first has just been fired.</summary>
    string FiringGun => Staffed("cannon2") && (!Staffed("cannon") || !Sights.Loaded("cannon")) ? "cannon2" : "cannon";

    /// <summary>Chance that one main gun hits the present target, as well as it is known now (FireControl.cs).</summary>
    public float HitChance => HitChanceAt(Sights.Aim);

    /// <summary>One main gun at a contact. It hits or it does not; a miss tells the contact where we are.</summary>
    string Fire(string gun)
    {
        var t = Threat;
        float shells = N(gun, "shells"), noise = N(gun, "noise"), from = t.Distance, chance = HitChance;
        bool blind = Sights.Aim == Aim.Blind;
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        string said = hit ? Destroyed(blind ? "BLIND LUCK. A HIT" : "DIRECT HIT") : blind ? "The shell goes off into the dark. Everything out there heard that." : "MISS. The contact is closing on our noise.";
        if (!hit) t.Distance = Mathf.Max(0f, t.Distance - N(gun, "miss_draws_in"));
        Record(gun, chance, hit, blind ? hit ? "BLIND HIT" : "BLIND MISS" : hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        if (!hit) Sights.Moved(stop: false);
        return said;
    }

    // ---------- both guns at once ----------
    public bool CanSalvo => SalvoReason == "";
    /// <summary>Two aimed shots: the chance that at least one of them connects.</summary>
    public float SalvoChance => Mathf.Min(N("salvo", "chance_cap"), 1f - (1f - HitChance) * (1f - HitChance));
    string SalvoReason => !BothCrewed ? "Needs a gunner at BOTH main cannons" : FireReason != "" ? FireReason : Shells < N("salvo", "shells") ? $"Needs {N("salvo", "shells"):0} shells" : "";

    string Salvo()
    {
        float shells = N("salvo", "shells"), noise = N("salvo", "noise"), chance = SalvoChance, from = Threat.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        string said = hit ? Destroyed("BOTH GUNS, ONE SHUDDER. HIT") : "Two shells, two misses. The deck is still ringing, and the contact is closing on it.";
        if (!hit) Threat.Distance = Mathf.Max(0f, Threat.Distance - N("salvo", "miss_draws_in"));
        Record("salvo", chance, hit, hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        if (!hit) Sights.Moved(stop: false);
        return said;
    }

    // ---------- the siege mortar ----------
    string MortarReason => !Staffed("mortar") ? "Nobody at the SIEGE MORTAR" : SilentRunning ? "No power" : Shells < N("mortar", "shells") ? "No shells"
        : Threat.Distance < MortarRange ? $"Too close: it cannot drop inside range {MortarRange:0}" : "";
    public bool CanMortar => MortarReason == "";
    /// <summary>It drops where the instruments say, so it is only as good as they are.</summary>
    public float MortarChance => AimChance("mortar", Sights.Aim);

    string Mortar()
    {
        float shells = N("mortar", "shells"), noise = N("mortar", "noise"), chance = MortarChance, from = Threat.Distance;
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        string said = hit ? Destroyed("A long wait, then a thump a long way off. MORTAR ON TARGET") : "The bomb falls wide. The contact shies away from where it landed.";
        if (!hit) Threat.Distance = Mathf.Min(115f, Threat.Distance + N("mortar", "miss_drives_off"));
        Record("mortar", chance, hit, hit ? "HIT" : "MISS", from, shells: shells, noise: noise);
        if (!hit) Sights.Moved(stop: false);
        return said;
    }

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
        if (!hit) Sights.Moved(stop: false);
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
        if (!hit) Sights.Moved(stop: false);
        return said;
    }

    /// <summary>Whether a weapon would work this moment, in a few words, for the gunnery log.</summary>
    public (bool ready, string say) Ready(string gun)
    {
        string Close(bool manned) => !manned ? "Nobody on it" : Ammo < N(gun, "ammo") ? "No ammo" : "";
        string why = gun switch
        {
            "cannon" or "cannon2" => !Staffed(gun) && !Staffed("scope") ? "Nobody on it" : FireReason,
            "salvo" => !BothCrewed ? "Needs both breeches" : SalvoReason, "mortar" => !Staffed("mortar") ? "Nobody on it" : !Threat.Active && Shells >= N(gun, "shells") && !SilentRunning ? "" : Threat.Active && Threat.Distance < MortarRange ? "Contact too close" : MortarReason,
            "mines" => Close(Staffed("mines")), "bolters" => Close(Staffed("mgport") || Staffed("mgstar")), "mgbelly" => Close(Staffed("mgbelly")),
            _ => !Staffed("torpedo") ? "Nobody on it" : TorpedoReason,
        };
        if (why != "") return (false, why);
        float chance = gun switch { "cannon" or "cannon2" => HitChance, "salvo" => SalvoChance, "mortar" => MortarChance, _ => N(gun, "chance") };
        return (true, chance > 0f ? $"READY, {chance * 100f:0}%{(gun is "cannon" or "cannon2" or "salvo" or "mortar" && Sights.Aim == Aim.Blind ? " BLIND" : "")}" : "READY");
    }

    // ---------- quiet-watch work ----------
    /// <summary>The loader packs a shell from loose rounds; whoever has the suit rack changes the filters.</summary>
    void ResolveArmoury()
    {
        if (Staffed("magazine") && CanPack)
        {
            int made = Packs(Ammo);
            Ammo -= AmmoPerShell * made;
            Shells += made;
            PackedDay = Day;
            Say($"MAGAZINE: {AmmoPerShell * made:0} ammo hand-packed into {(made == 1 ? "a shell" : made + " shells")}. {Shells:0} ready.");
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
