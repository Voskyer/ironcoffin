using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Mercy;

/// <summary>The captain's ledger: what happens when it has been carried out of the Small Mercy. The pages of it are the dossier page filed here and the
/// codex pages that `mercy_ledger` and `ledger_names` open (data/lore/codex.json); who is told, and what the back page says, is in
/// data/aegis/events_ledger.json. It gives evidence and never an answer.</summary>
public static class Ledger
{
    public static void Found(TankSim s)
    {
        if (!s.Story.Flags.Add("mercy_ledger")) return;
        var book = Sv.D(MercyBook.Data, "ledger");
        s.FileRecord("LOG", "mercy_ledger", "SMALL MERCY", Sv.S(book, "title"), Sv.S(book, "text"), Sv.S(book, "claim"), Sv.S(book, "note"));
        s.Story.Schedule("ledger_read", s.Day + 1);
        Lore.Unlock(s);
    }
}
