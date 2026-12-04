namespace Soforthilfe.Dienste.Koordination;

/// <summary>
/// Arbeitsplatz der Koordination in der eigenen Region: Übersicht, Helferprofile sperren und entsperren,
/// Beanstandungen als geklärt markieren.
/// </summary>
public interface IKoordinationDienst
{
    Task<KoordinationsUebersicht> UebersichtAsync(CancellationToken abbruch);

    Task<IReadOnlyList<HelferprofilZeile>> HelferprofileAsync(CancellationToken abbruch);

    Task<KoordinationFehler?> SperrenAsync(Guid profilId, Guid kontoId, string? grund, CancellationToken abbruch);

    Task<KoordinationFehler?> EntsperrenAsync(Guid profilId, CancellationToken abbruch);

    Task<KoordinationFehler?> BeanstandungKlaerenAsync(Guid anfrageId, CancellationToken abbruch);
}
