using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Chat;

/// <summary>
/// Chat je Anfrage in der Region der laufenden Anfrage. Beteiligt sind nur die anfragende Person und die Person, die
/// zugesagt hat; für alle anderen gilt der Chat als nicht vorhanden. Der Text erscheint weder im Protokoll noch in
/// Hinweisen.
/// </summary>
public sealed class ChatDienst(
    SoforthilfeDbContext datenbank,
    INachrichtenVersand versand,
    TimeProvider zeit) : IChatDienst
{
    public async Task<ChatErgebnis<IReadOnlyList<NachrichtInfo>>> VerlaufAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var beteiligung = await BeteiligungAsync(anfrageId, kontoId, abbruch);
        if (beteiligung is null || !Chatregeln.KannLesen(beteiligung.Status, beteiligung.Seite))
        {
            return ChatErgebnis<IReadOnlyList<NachrichtInfo>>.Mit(ChatFehler.NichtGefunden);
        }

        var liste = await datenbank.Nachrichten
            .AsNoTracking()
            .Where(n => n.AnfrageId == anfrageId)
            .OrderBy(n => n.GesendetAm)
            .ToListAsync(abbruch);
        return ChatErgebnis<IReadOnlyList<NachrichtInfo>>.Erfolg(
            liste.Select(n => Abbilden(n, n.Seite == beteiligung.Seite)).ToList());
    }

    public async Task<ChatErgebnis<NachrichtInfo>> SendenAsync(Guid anfrageId, Guid kontoId, string? text, CancellationToken abbruch)
    {
        var beteiligung = await BeteiligungAsync(anfrageId, kontoId, abbruch);
        if (beteiligung is null || !Chatregeln.KannLesen(beteiligung.Status, beteiligung.Seite))
        {
            return ChatErgebnis<NachrichtInfo>.Mit(ChatFehler.NichtGefunden);
        }

        if (!Chatregeln.KannSchreiben(beteiligung.Status))
        {
            return ChatErgebnis<NachrichtInfo>.Mit(ChatFehler.NichtOffen);
        }

        var bereinigt = Chatregeln.Bereinigen(text);
        if (bereinigt is null)
        {
            return ChatErgebnis<NachrichtInfo>.Mit(ChatFehler.TextUngueltig);
        }

        var jetzt = zeit.GetUtcNow();
        var seit = jetzt.AddMinutes(-1);
        var letzteMinute = await datenbank.Nachrichten
            .CountAsync(n => n.AbsenderKontoId == kontoId && n.GesendetAm > seit, abbruch);
        if (Chatregeln.ZuViele(letzteMinute))
        {
            return ChatErgebnis<NachrichtInfo>.Mit(ChatFehler.ZuViele);
        }

        var nachricht = new Nachricht
        {
            Id = Guid.NewGuid(),
            RegionId = beteiligung.RegionId,
            AnfrageId = anfrageId,
            Seite = beteiligung.Seite,
            AbsenderKontoId = kontoId,
            Text = bereinigt,
            GesendetAm = jetzt,
        };
        datenbank.Nachrichten.Add(nachricht);
        await datenbank.SaveChangesAsync(abbruch);

        // Beide Seiten in Echtzeit, auch weitere offene Fenster der sendenden Person.
        await versand.AnKontoAsync(kontoId, Abbilden(nachricht, eigene: true), abbruch);
        if (beteiligung.GegenueberKontoId is Guid gegenueber)
        {
            await versand.AnKontoAsync(gegenueber, Abbilden(nachricht, eigene: false), abbruch);
        }

        return ChatErgebnis<NachrichtInfo>.Erfolg(Abbilden(nachricht, eigene: true));
    }

    // Seite der Person in dieser Anfrage und das Konto der anderen Seite; null, wenn die Person nicht beteiligt ist.
    private async Task<Beteiligung?> BeteiligungAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var anfrage = await datenbank.Anfragen
            .AsNoTracking()
            .Where(a => a.Id == anfrageId)
            .Select(a => new { a.KontoId, a.RegionId, a.Status, a.AngenommenVonHelferprofilId })
            .FirstOrDefaultAsync(abbruch);
        if (anfrage?.AngenommenVonHelferprofilId is not Guid profilId)
        {
            return null;
        }

        var helfendKonto = await datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => p.Id == profilId)
            .Select(p => (Guid?)p.KontoId)
            .FirstOrDefaultAsync(abbruch);

        if (anfrage.KontoId == kontoId)
        {
            return new Beteiligung(Chatseite.Anfragende, anfrage.Status, anfrage.RegionId, helfendKonto);
        }

        return helfendKonto == kontoId
            ? new Beteiligung(Chatseite.Helfende, anfrage.Status, anfrage.RegionId, anfrage.KontoId)
            : null;
    }

    private static NachrichtInfo Abbilden(Nachricht n, bool eigene) =>
        new(n.Id, n.AnfrageId, n.Text, n.GesendetAm, (int)n.Seite, eigene);

    private sealed record Beteiligung(Chatseite Seite, AnfrageStatus Status, Guid RegionId, Guid? GegenueberKontoId);
}
