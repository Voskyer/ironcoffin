using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The firing keys of the gunnery station: for each weapon whether it can fire at the present target, how likely it is to hit, and what
/// happens when the key is pressed. The target is an ordinary contact, one that came with a written scene, or the hulk on the range.</summary>
public sealed partial class TankSim
{
    public Sights Sights { get; }
    /// <summary>The firing keys, left to right.</summary>
    public static readonly string[] FireKeys = { "cannon", "salvo", "mortar", "bolters", "torpedo", "mines" };
    static readonly string[] AimWords = { "aim_blind", "aim_radar", "aim_marked" };

    /// <summary>What the aim alone is worth: into the dark, one instrument, or radar and scope together.</summary>
    static float AimChance(string gun, Aim aim) => N(gun, AimWords[(int)aim]);

    /// <summary>Chance of one main gun from who is where. Firing blind is luck: no crew, table or drill makes it any better.</summary>
    public float HitChanceAt(Aim aim)
    {
        float chance = AimChance("cannon", aim);
        if (aim == Aim.Blind) return chance;
        if (Staffed("scope") && BreechCrewed) chance += N("cannon", "bonus_scope_and_breech");
        if (Staffed("wartable")) chance += N("cannon", "bonus_wartable");
        if (Staffed("magazine")) chance += N("cannon", "bonus_magazine");
        if (Story.Has("annex_running")) chance += N("cannon", "bonus_annex");
        if (Drilled) chance += N("cannon", "bonus_drilled");
        if (Sights.Now is { Still: true }) chance += N("cannon", "bonus_stationary");
        if (Threat.Active) chance += GunTable.ClassHit(Threat.Kind);
        return Mathf.Clamp(chance, AimChance("cannon", Aim.Blind), N("cannon", "chance_cap"));
    }

    // ---------- the scene a contact came with ----------
    Encounter Scene => Threat.Active && Threat.Scene != "" ? RouteData.Encounters.FirstOrDefault(e => e.Id == Threat.Scene) : null;
    static string Family(string gun) => gun switch { "cannon2" or "salvo" => "cannon", "mgbelly" => "bolters", _ => gun };
    /// <summary>What was written for this weapon in this fight, if anything.</summary>
    StoryOption Written(string gun) => Scene?.Options.Where(o => o.Gun != "" && Family(o.Gun) == Family(gun)).OrderBy(o => o.Gun == (gun == "bolters" && OnlyBelly ? "mgbelly" : gun) ? 0 : 1).FirstOrDefault();
    bool OnlyBelly => Staffed("mgbelly") && CloseGun == "mgbelly";
    /// <summary>The weapon that answers a key.</summary>
    string Answers(string key) => key == "cannon" ? FiringGun : key == "bolters" ? Written(key)?.Gun ?? CloseGun : key;

    // ---------- the keys ----------
    /// <summary>Why a key is dead, or "".</summary>
    public string WhyNot(string key)
    {
        if (Sights.Now is not { } t) return "Nothing to shoot at";
        string gun = Answers(key);
        if (key == "salvo" ? !Sights.Loaded("cannon") || !Sights.Loaded("cannon2") : !Sights.Loaded(gun)) return "Loading. Ready next watch";
        if (t.Still) return key is "cannon" or "salvo" ? key == "cannon" ? FireReason : SalvoReason : "The test is for the main guns";
        if (Written(key) != null) return SnapReason(gun); // in an ambush somebody runs for the gun, whoever is nearest
        return key switch
        {
            "cannon" => FireReason, "salvo" => SalvoReason, "mortar" => MortarReason, "torpedo" => TorpedoReason != "" ? TorpedoReason : t.Range > TorpedoRange ? $"Only inside range {TorpedoRange:0}" : "",
            "mines" => !Staffed("mines") ? "Nobody at the MINE CHUTE" : Ammo < AmmoPerMine ? "No ammo" : t.Range > MineTo || t.Range <= MineFrom ? $"Only between {MineFrom:0} and {MineTo:0}" : "",
            _ => t.Range > BolterRange ? $"Only inside range {BolterRange:0}" : BolterReason(t.Range <= 15f),
        };
    }

    /// <summary>The chance the key shows, 0 to 1.</summary>
    public float Odds(string key)
    {
        string gun = Answers(key);
        float chance = key switch
        {
            "cannon" => HitChance, "salvo" => SalvoChance, "mortar" => MortarChance,
            "mines" => Written(key) != null ? GunTable.Ambush("mines_chance") : 1f, _ => N(gun, "chance"),
        };
        if (Written(key) != null && !Manned(gun)) chance -= GunTable.Ambush("scramble_penalty");
        return Mathf.Clamp(chance, 0.05f, 1f);
    }

    public string Cost(string key) => SnapCost(Answers(key));

    /// <summary>Press a firing key. Returns what the crew saw, with the figures under it; it also stays on the station's readout.</summary>
    public string Trigger(string key)
    {
        if (WhyNot(key) is { Length: > 0 } why) return Sights.Report = why.ToUpper() + ".";
        Gunlog.Latest = null;
        string gun = Answers(key);
        bool still = Sights.Now.Still;
        Sights.Fired(gun);
        if (key == "salvo") { Sights.Fired("cannon"); Sights.Fired("cannon2"); }
        string said = still ? RangeShot(key) : Written(key) is { } o ? SceneShot(key, gun, o)
            : key switch { "cannon" => Fire(gun), "salvo" => Salvo(), "mortar" => Mortar(), "torpedo" => Torpedo(), "mines" => DropMine(), _ => Rake() };
        Say(said);
        return Sights.Report = Gunlog.Latest is { } shot ? $"{said}\n{shot.AfterAction}" : said;
    }

    string DropMine() { LayMine(); return $"One away down the chute. It falls back to range {Threat.Distance:0}."; }

    /// <summary>A shot in a fight that was written out: its own words and its own consequences. A miss that brings nothing closer lets it get away.</summary>
    string SceneShot(string key, string gun, StoryOption o)
    {
        float chance = Odds(key), shells = N(gun, "shells"), ammo = N(gun, "ammo"), noise = N(gun, "noise"), from = Threat.Distance;
        Shells -= shells; Ammo -= ammo;
        NoiseSpike += noise;
        if (gun == "torpedo") Hull = Mathf.Max(0f, Hull - N("torpedo", "hull_cost"));
        bool hit = Roll() < chance;
        Threat.Scene = "";
        if (hit) { Threat.Active = false; Effects.Apply(this, o.Effects); }
        else
        {
            Threat.Distance = 999f;
            Effects.Apply(this, o.MissEffects);
            if (Threat.Distance >= 999f) Threat.Active = false; else Sights.Moved(stop: false);
        }
        Record(gun, chance, hit, hit ? "HIT" : "MISS", from, shells: shells, ammo: ammo, noise: noise);
        return Fill(hit ? o.Text : o.MissText);
    }

    // ---------- the range ----------
    string RangeShot(string key)
    {
        string gun = key == "salvo" ? "salvo" : FiringGun;
        float chance = Odds(key), shells = N(gun, "shells"), noise = N(gun, "noise");
        Shells -= shells;
        NoiseSpike += noise;
        bool hit = Roll() < chance;
        Record(gun, chance, hit, hit ? "TARGET HIT" : "MISS", -1f, shells: shells, noise: noise);
        return hit ? Ending("success") : Fill(March.Mission.S(key == "salvo" ? "miss_both" : "miss"));
    }

    /// <summary>The first real look at the target through the scope: what is written for it, once.</summary>
    internal string LookOver()
    {
        var at = March.Mission.D("arrival");
        if (Sv.S(at, "scope") == "" || !Story.Flags.Add("looked_" + March.MissionId)) return "";
        Effects.Apply(this, Sv.D(at, "effects"));
        return Fill(Sv.S(at, "scope"));
    }

    /// <summary>What the Commander can tell A.E.G.I.S. at the terminal instead of firing.</summary>
    public GameEvent ReportCard()
    {
        var m = March.Mission;
        return new GameEvent { Kind = "target", Title = $"{m.Code}: WHAT DO WE REPORT?", Body = Fill(m.S("report")), ShowOutcome = true }
            .Add("REPORT A HIT WITHOUT FIRING", () => Ending("faked"), "Keep the shells. A.E.G.I.S. may check")
            .Add("LEAVE IT ALONE", () => Ending("refused"), "Refuse the test. ORTHO will want a reason")
            .Add("NOTHING YET", () => "", "The guns are still waiting");
    }
}
