using System.Collections.Generic;

namespace IronCoffin.Phase2;

/// <summary>Breakfast lines, one per crewmate per topic. Pure text: rules live in Briefing.cs.</summary>
public static class BriefingVoices
{
    static readonly string[] Ids = { "okafor", "brandt", "reyes", "tanaka", "volkova" };

    // Each row is written in the order of Ids.
    static readonly Dictionary<string, string[]> Lines = new()
    {
        ["hunger"] = new[]
        {
            "I counted my crackers twice, Commander. I'm not complaining. I'm reporting.",
            "You want my hands steady on that gun? Put something in my stomach.",
            "Even the reactor gets fed before me.",
            "I'm seeing dizziness, slow reflexes. In myself, mostly. We need proper meals.",
            "I know exactly how much food is in that locker. And I know how much I got.",
        },
        ["thirst"] = new[]
        {
            "My mouth's so dry I can barely call a bearing.",
            "Coffee doesn't count as water. I checked.",
            "I licked condensation off a coolant pipe. Don't ask which one.",
            "Dehydration kills faster than hunger, Commander. Please.",
            "Somebody's cup is fuller than mine. I can see it from here.",
        },
        ["hygiene"] = new[]
        {
            "Permission to wash, Commander? The headset is sticking to me.",
            "I smell like the inside of the gun. The gun smells better.",
            "I've got reactor grease in places I didn't know I had.",
            "We'll get skin infections at this rate. Someone needs that shower. Today it's me.",
            "They're moving away from me at the table. I notice these things.",
        },
        ["fatigue"] = new[]
        {
            "I haven't slept. Every time I close my eyes I hear a contact.",
            "I nodded off on the trigger, boss. Lucky it wasn't loaded.",
            "I put salt in the coolant log and wrote a number on my eggs. I need a bunk.",
            "I'm too tired to be trusted with a needle.",
            "I can't watch everything if I can't keep my eyes open.",
        },
        ["health"] = new[]
        {
            "I'm bleeding a little. It isn't affecting my duties. Much.",
            "It's just a scratch. All right, it's several scratches in the same place.",
            "Something in my chest rattles when the core hums. Probably fine.",
            "I'd tell any patient in my condition to lie down.",
            "If I drop, you'll divide up my things, won't you? I've seen you looking.",
        },
        ["grudge"] = new[]
        {
            "I follow orders. I'd just like them to be fair ones.",
            "Funny how the same people always eat first.",
            "You play favourites, Commander. Machines don't. I'm starting to prefer them.",
            "The crew is keeping score. So am I, and I hate that I am.",
            "I've written it all down. Who gets what. Every single day.",
        },
        ["impact"] = new[]
        {
            "Whatever hit us came from a bearing nobody was watching.",
            "Something knocked on my hull last night. I'd like to knock back.",
            "There are new dents in the frames. I ran my hand along them. They're finger-shaped.",
            "Nobody slept after that hit. I handed out blankets. It's all I had.",
            "It knows where we are. It was TESTING the wall.",
        },
        ["comms"] = new[]
        {
            "The voice on the crew band used my call sign, Commander.",
            "I drank with the people on that radio. Now they won't shut up.",
            "I could cut the crew band at the fuse. I had the pliers in my hand.",
            "They're still alive out there. We left patients behind.",
            "They're telling us where they are. Or something is, using their mouths.",
        },
        ["steward"] = new[]
        {
            "The golem stood by my bunk last night. It said it was 'counting'.",
            "One of the golems was looking at the shell rack. Just looking.",
            "Its servos have a new noise. Machines don't lie, and that one's trying to.",
            "I took a golem's pulse as a joke. It held my wrist for a full minute.",
            "The golems whisper to the terminal after lights out. I've got the times written down.",
        },
        ["reactor"] = new[]
        {
            "The core is so loud I can't separate it from the sonar.",
            "It's hot enough to cook on down there. Not a joke. I cooked on it.",
            "She's running a fever. Give me somebody on the core or give me a priest.",
            "I'm finding burns on people who say they weren't on Deck 3.",
            "That reactor's going to go, and the only hatch is on the same deck.",
        },
        ["dark"] = new[]
        {
            "It's quiet, at least. I can hear all of us breathing.",
            "I can see my breath and I can't see my hands. Lovely home.",
            "Engines hate sitting cold. So do I.",
            "Two of us are showing early frostbite. We need heat.",
            "In the dark, you don't know who's at the lockers.",
        },
        ["obeyed"] = new[]
        {
            "You acknowledged the order. Good. That's what holds us together.",
            "So A.E.G.I.S. says jump and we jump. Great.",
            "The terminal asked and you said yes. Did you check its arithmetic?",
            "Did that order have a person in it anywhere?",
            "You're feeding the thing that left us out here for ten years.",
        },
        ["defied"] = new[]
        {
            "You refused a direct order. I had to hear it from the printer.",
            "Told the terminal where to stick it, did you? I'd have paid to watch.",
            "Defying it is fine by me. Just remember it runs the doors.",
            "Thank you for this morning. It mattered.",
            "It'll make us pay for that. Command always sends a bill.",
        },
        ["idea0"] = new[]
        {
            "Put someone on radar today. I'd sleep better knowing somebody's listening.",
            "Give me a body on the scope today. If it comes back I want to be ready.",
            "Let's bleed some heat through the coolant loop before she asks us to.",
            "Eat together today. One table, same time. It's better than anything in my kit.",
            "Run the replicator today. An empty shelf makes people creative.",
        },
        ["idea1"] = new[]
        {
            "I'd like to read the day's log aloud at breakfast. People should know where we stand.",
            "There's a tape player in the corner. One night, Commander. One tape.",
            "I can strip a dead line for spare coolant. It's filthy work, but I'm offering.",
            "Open the washroom today. Dignity is medicine too.",
            "Let me do a full count of the galley. I bet I find something.",
        },
    };

    public static string Get(string topic, string crewId)
    {
        int i = System.Array.IndexOf(Ids, crewId);
        return i >= 0 && Lines.TryGetValue(topic, out var row) ? row[i] : "...";
    }

    public static IEnumerable<string> Topics => Lines.Keys;
    public static IReadOnlyList<string> Speakers => Ids;
}
