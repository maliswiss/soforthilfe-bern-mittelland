using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Hält einen Statuswechsel im Verlauf fest. Der Eintrag wird mit der nächsten Speicherung geschrieben, in derselben
/// Region wie die Anfrage und, wo vorhanden, in derselben Transaktion wie der Wechsel selbst.
/// </summary>
public static class Statusverlauf
{
    public static void Festhalten(SoforthilfeDbContext datenbank, Guid anfrageId, Guid regionId, AnfrageStatus? bisher,
        AnfrageStatus neu, Statusausloeser ausloeser, DateTimeOffset zeitpunkt)
    {
        if (!Statusregeln.InDenVerlauf(bisher, neu))
        {
            return;
        }

        datenbank.Statusverlauf.Add(new Statuseintrag
        {
            Id = Guid.NewGuid(),
            RegionId = regionId,
            AnfrageId = anfrageId,
            Status = neu,
            Zeitpunkt = zeitpunkt,
            Ausloeser = ausloeser,
        });
    }
}
