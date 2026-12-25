using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>`--lab-only` (add `--all-aboard`): the bench and the scan rig on Deck 2, the three pages of the science sheet, somebody in the cage in 3-D
/// and on Deck 2 afterwards, and the panels that have to hold eleven people (v0.31).</summary>
public static class LabShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var (s, c) = (t.Sim, t.Cycle);
        t.SetProcess(false);
        s.ContactChance = 0f; c.StoryChance = 0f;
        async Task Snap(string name) { t.QueueRedraw(); await shot(name); }
        void Go(float seconds) { for (float f = 0; f < seconds; f += 1f / 30f) t.Tick(1.0 / 30.0); }
        void Look(int deck, Vector2 at, float zoom) { t.SetDeck(deck); t.View.Zoom = zoom; t.View.LookAt(Iso.ToScreen(at)); }
        Input.WarpMouse(Vector2.One);
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        c.CloseTerminal();
        Go(12f);
        await Snap("lab_01_breakfast");
        while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0);
        c.EndBriefing();
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        t.CareOpen = true;
        await Snap("lab_02_care_sheet");
        t.CareOpen = false; t.ToggleDuty();
        await Snap("lab_03_duty_board");
        t.ToggleDuty();

        s.March.Done.AddRange(new[] { "live_fire", "relay_mast" });
        s.Pucks = 20f; s.Coolant = 30f; s.Water = 40f;
        s.Lab.Store("slag_crab"); s.Lab.Store("marsh_bulb"); s.Lab.Store("ash_lichen");
        s.Galley.Order("curry"); s.Galley.Order("tea"); s.Galley.Taste(38f);
        foreach (var (id, post) in new[] { ("rook", Lab.Bench), ("ashdown", Vetting.Rig) }) t.Assign(t.Crew.First(p => p.Id == id), t.StationById(post));
        Go(14f);
        Look(1, new Vector2(8.5f, 8f), 1.25f); await Snap("lab_04_deck2");
        Look(1, new Vector2(6f, 5.5f), 3f); await Snap("lab_05_bench_close");
        Look(1, new Vector2(3.5f, 8.5f), 3f); await Snap("lab_06_rig_close");

        var sheet = t.GetChildren().OfType<LabPanel>().First();
        s.Vetting.Meet(LabData.Person("wren")).Options[0].Apply();
        s.Lab.Start(0, true);
        t.ToggleLab();
        await Snap("lab_07_sheet_bench");
        foreach (var p in Enum.GetValues<Probe>().Take(2)) { s.Vetting.Begin(p); s.StaffCount = _ => 1; s.Vetting.Watch(); s.Lab.Watch(); }
        await Snap("lab_08_sheet_on_hold");
        sheet.Turn(LabPage.Vetting); await Snap("lab_09_sheet_vetting");
        sheet.Turn(LabPage.Galley); await Snap("lab_10_sheet_galley");
        t.ToggleLab();
        Look(Rooms.IndexOf(CargoLift.Door), new Vector2(3.5f, 3.5f), 2f); await Snap("lab_11_cage");
        s.Vetting.Decide("clear");
        Look(Newcomers.Deck, LabData.Person("wren").Cell, 2.5f); await Snap("lab_12_let_in");
        c.Interrupt(StoryData.Card(s, StoryData.Event("ash_warns"))); await Snap("lab_13_warning");
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        // v0.35: the science section further down, and the pouring floor, which has the most to choose from of any halt
        foreach (string id in new[] { "samp_mother_vat", "lab_hundred", "samp_print_mould", "lab_spring_balance", "slips_two" })
        {
            c.Interrupt(StoryData.Card(s, StoryData.Event(id))); await Snap("hook_" + id);
            while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        }
        s.March.Done.AddRange(new[] { "blind_zone", "long_table" }); s.March.Give("bone_yard", s.Day);
        s.Ammo = 72f; s.Fuel = 6f; s.Shells = 1f; s.Rations = s.Water = 200f;
        c.Interrupt(s.HaltCard(new Phase2.RouteNode(0, 0, 0, 0f, 0f, "THE LEE OF A HULK", "hulk_lee"), new())); await Snap("hook_halt");
        while (c.Phase == DayPhase.Event) c.Choose(0);
        t.OpenFile(t.Crew.First(p => p.Id == "ashdown")); await Snap("lab_14_file_ashdown");
        t.OpenFile(t.Crew.First(p => p.Id == "rook")); await Snap("lab_15_file_rook");
        t.CloseFile();
        foreach (var p in t.Crew.Where(p => p.IsHuman)) p.Zone = Zone.OffDuty;
    }
}
