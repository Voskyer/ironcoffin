using Godot;

namespace IronCoffin.Audio;

/// <summary>What the machine sounds like from where you are listening. Levels are 0-1 (before the Options sliders).
/// Step = the footfall sound used on this deck, Engine = the walking machinery, Rattle = loose things answering each step,
/// Console = the hum of the instruments, Piston = the hip pistons, Ping = how loud the radar sweep is, Sub = the push in the chest under each
/// step (it follows the HULL RUMBLE / SHAKE slider), Core = the reactor, which hums whether the hull walks or not.</summary>
public readonly record struct Mix(string Step, float StepLevel, float StepPitch, float Engine, float EnginePitch, float Rattle, float Console, float Piston, float Ping, float Groan, float Sub, float Core);

/// <summary>The three decks as three places to listen from. Deck 1 is far above the feet: muffled thumps, pings, humming consoles. Deck 2
/// is in the middle: a rumble and rattling mugs. Deck 3 stands on the hips: the deepest, loudest footfalls, pistons and core. Pure sums.</summary>
public static class DeckMix
{
    /// <summary>Footfall level at full stride, and how far each deck drops its pitch. Louder and deeper going down.</summary>
    public static readonly float[] StepLevel = { 0.24f, 0.5f, 1f }, StepPitch = { 1.08f, 0.96f, 0.8f }, EngineLevel = { 0.14f, 0.3f, 0.55f };
    static readonly string[] Steps = { "step_far", "step_mid", "step_deep" };

    /// <summary>`force` = how hard the hull is walking (0-1); `power` = the lights are on; `heat` = the core, 0-100; `rumble` = the slider, 0 (OFF) to 1.</summary>
    public static Mix For(int deck, float force, bool power, float heat = 35f, float rumble = 1f)
    {
        deck = Mathf.Clamp(deck, 0, 2);
        force = Mathf.Clamp(force, 0f, 1f);
        float core = Mathf.Clamp(heat / 100f, 0.2f, 1f);
        return new Mix(Steps[deck], StepLevel[deck] * force, StepPitch[deck], EngineLevel[deck] * force, deck == 2 ? 0.85f : 1f,
            Rattle: (deck == 1 ? 0.4f : 0f) * force,
            Console: power && deck == 0 ? 0.16f : 0f,
            Piston: deck == 2 ? 0.42f * force : 0f,
            Ping: power && deck == 0 ? 0.1f : 0f,
            Groan: (0.16f + 0.14f * deck) * force,
            Sub: StepLevel[deck] * force * Mathf.Clamp(rumble, 0f, 1f),
            Core: deck == 2 ? (power ? 0.2f * core : 0.03f) : 0f);
    }

    public static float Db(float level) => Mathf.LinearToDb(Mathf.Max(level, 0.0001f));
}
