using Godot;
using IronCoffin.Core;

namespace IronCoffin.Audio;

/// <summary>The four mixer buses behind the Options sliders: Master, with SFX, Ambience and UI feeding it.</summary>
public static class AudioBuses
{
    public const string Sfx = "SFX", Ambience = "Ambience", Ui = "UI";

    public static void Ensure()
    {
        foreach (var name in new[] { Sfx, Ambience, Ui })
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            int i = AudioServer.BusCount;
            AudioServer.AddBus(i);
            AudioServer.SetBusName(i, name);
            AudioServer.SetBusSend(i, "Master");
        }
        // engines, footfalls and guns together can go past full scale, and clipped bass is what sounds thin and harsh
        if (AudioServer.GetBusEffectCount(0) == 0) AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f });
    }

    public static void ApplyVolumes()
    {
        Ensure();
        Set("Master", Settings.Master);
        Set(Sfx, Settings.Sfx);
        Set(Ambience, Settings.Ambience);
        Set(Ui, Settings.Ui);
    }

    static void Set(string bus, float linear)
    {
        int i = AudioServer.GetBusIndex(bus);
        if (i < 0) return;
        AudioServer.SetBusMute(i, linear <= 0.001f);
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(linear, 0.001f)));
    }

    /// <summary>Current slider-equivalent level of a bus (0 when muted).</summary>
    public static float Level(string bus)
    {
        int i = AudioServer.GetBusIndex(bus);
        return i < 0 || AudioServer.IsBusMute(i) ? 0f : Mathf.DbToLinear(AudioServer.GetBusVolumeDb(i));
    }
}
