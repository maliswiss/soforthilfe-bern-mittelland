using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Datenzugriff;

/// <summary>
/// Datenbankkontext der Plattform (PostgreSQL mit PostGIS).
/// Konten, Helferprofile, Verifizierungen, Anfragen, Vorschläge, Statusverlauf, Nachrichten, Bewertungen und
/// Protokolleinträge sind strikt nach Region (Mandant) getrennt.
/// </summary>
public sealed class SoforthilfeDbContext : DbContext
{
    private readonly IMandantenKontext _mandant;

    public SoforthilfeDbContext(DbContextOptions<SoforthilfeDbContext> optionen, IMandantenKontext mandant)
        : base(optionen)
    {
        _mandant = mandant;
    }

    public DbSet<Region> Regionen => Set<Region>();

    public DbSet<Konto> Konten => Set<Konto>();

    public DbSet<Kategorie> Kategorien => Set<Kategorie>();

    public DbSet<Skill> Skills => Set<Skill>();

    public DbSet<Helferprofil> Helferprofile => Set<Helferprofil>();

    public DbSet<Verifizierung> Verifizierungen => Set<Verifizierung>();

    public DbSet<Anfrage> Anfragen => Set<Anfrage>();

    public DbSet<Vorschlag> Vorschlaege => Set<Vorschlag>();

    public DbSet<Statuseintrag> Statusverlauf => Set<Statuseintrag>();

    public DbSet<Nachricht> Nachrichten => Set<Nachricht>();

    public DbSet<Bewertung> Bewertungen => Set<Bewertung>();

    public DbSet<Protokolleintrag> Protokoll => Set<Protokolleintrag>();

    public DbSet<Ortschaft> Ortschaften => Set<Ortschaft>();

    public DbSet<Sprache> Sprachen => Set<Sprache>();

    protected override void OnModelCreating(ModelBuilder modell)
    {
        // PostGIS wird über die Migrationen in der Datenbank aktiviert, nicht von Hand.
        modell.HasPostgresExtension("postgis");

        modell.Entity<Region>(region =>
        {
            region.ToTable("Regionen");
            region.Property(r => r.Kennung).HasMaxLength(50);
            region.Property(r => r.Name).HasMaxLength(100);
            region.HasIndex(r => r.Kennung).IsUnique();
            region.HasData(Stammdaten.Regionen);
        });

        modell.Entity<Konto>(konto =>
        {
            konto.ToTable("Konten");
            konto.Property(k => k.EMail).HasMaxLength(254);
            konto.Property(k => k.Anzeigename).HasMaxLength(100);
            konto.Property(k => k.Telefon).HasMaxLength(30);

            // Rollen als Text speichern, damit die Daten auch ohne Code lesbar bleiben.
            konto.Property(k => k.Rolle).HasConversion<string>().HasMaxLength(30);

            // Eine E-Mail-Adresse gehört zu genau einem Konto.
            konto.HasIndex(k => k.EMail).IsUnique();

            // Regionen mit Konten dürfen nicht gelöscht werden.
            konto.HasOne(k => k.Region).WithMany().HasForeignKey(k => k.RegionId).OnDelete(DeleteBehavior.Restrict);

            // Mandantenfilter: Gelesen wird nur die Region der laufenden Anfrage.
            konto.HasQueryFilter(k => _mandant.Uebergreifend || k.RegionId == _mandant.RegionId);
        });

        modell.Entity<Kategorie>(kategorie =>
        {
            kategorie.ToTable("Kategorien");
            kategorie.Property(k => k.Kennung).HasMaxLength(50);
            kategorie.Property(k => k.Bezeichnung).HasMaxLength(100);
            kategorie.HasIndex(k => k.Kennung).IsUnique();
            kategorie.HasMany(k => k.Skills).WithOne(s => s.Kategorie).HasForeignKey(s => s.KategorieId);
            kategorie.HasData(Stammdaten.Kategorien);
        });

        modell.Entity<Skill>(skill =>
        {
            skill.ToTable("Skills");
            skill.Property(s => s.Kennung).HasMaxLength(50);
            skill.Property(s => s.Bezeichnung).HasMaxLength(100);
            skill.HasIndex(s => s.Kennung).IsUnique();
            skill.HasData(Stammdaten.Skills);
        });

        modell.Entity<Helferprofil>(profil =>
        {
            profil.ToTable("Helferprofile");
            profil.Property(h => h.Postleitzahl).HasMaxLength(4);
            profil.Property(h => h.Ort).HasMaxLength(120);
            profil.Property(h => h.Betriebsname).HasMaxLength(200);
            profil.Property(h => h.Beschreibung).HasMaxLength(1000);
            profil.Property(h => h.Adresse).HasMaxLength(250);
            profil.Property(h => h.Standort).HasColumnType("geography (Point, 4326)");
            profil.Property(h => h.AnfahrtChf).HasPrecision(8, 2);
            profil.Property(h => h.StundenansatzChf).HasPrecision(8, 2);

            // Als Text speichern; bestehende Profile gelten als Privatperson.
            profil.Property(h => h.Typ).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(Helfertyp.Privatperson).ValueGeneratedNever();
            profil.Property(h => h.Verifizierung).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(Verifizierungsstatus.Unverifiziert).ValueGeneratedNever();
            profil.Property(h => h.Sperrgrund).HasMaxLength(300);
            profil.Property(h => h.VerifizierungVorSperre).HasConversion<string>().HasMaxLength(20);

            // Ein Konto hat höchstens ein Helferprofil.
            profil.HasOne(h => h.Konto).WithOne().HasForeignKey<Helferprofil>(h => h.KontoId).OnDelete(DeleteBehavior.Cascade);
            profil.HasOne(h => h.Region).WithMany().HasForeignKey(h => h.RegionId).OnDelete(DeleteBehavior.Restrict);

            // Zuordnung Profil zu Fähigkeiten in einer eigenen Tabelle.
            profil.HasMany(h => h.Skills).WithMany().UsingEntity(zuordnung => zuordnung.ToTable("HelferprofilSkills"));

            profil.HasQueryFilter(h => _mandant.Uebergreifend || h.RegionId == _mandant.RegionId);
        });

        modell.Entity<Verifizierung>(nachweis =>
        {
            nachweis.ToTable("Verifizierungen");
            nachweis.Property(v => v.Art).HasConversion<string>().HasMaxLength(30);
            nachweis.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
            nachweis.Property(v => v.Nachweiswert).HasMaxLength(200);
            nachweis.Property(v => v.Bemerkung).HasMaxLength(500);

            // Die Koordination liest offene Nachweise je Region, älteste zuerst.
            nachweis.HasIndex(v => new { v.RegionId, v.Status, v.EingereichtAm });

            nachweis.HasOne(v => v.Helferprofil).WithMany(p => p.Verifizierungen).HasForeignKey(v => v.HelferprofilId)
                .OnDelete(DeleteBehavior.Cascade);
            nachweis.HasOne<Region>().WithMany().HasForeignKey(v => v.RegionId).OnDelete(DeleteBehavior.Restrict);

            nachweis.HasQueryFilter(v => _mandant.Uebergreifend || v.RegionId == _mandant.RegionId);
        });

        modell.Entity<Anfrage>(anfrage =>
        {
            anfrage.ToTable("Anfragen");
            anfrage.Property(a => a.Freitext).HasMaxLength(2000);
            anfrage.Property(a => a.Postleitzahl).HasMaxLength(4);
            anfrage.Property(a => a.Ort).HasMaxLength(120);
            anfrage.Property(a => a.Adresse).HasMaxLength(250);
            anfrage.Property(a => a.Zeitfenster).HasMaxLength(120);
            anfrage.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            anfrage.Property(a => a.Prioritaet).HasConversion<string>().HasMaxLength(10);
            anfrage.Property(a => a.Erfassungsweg).HasConversion<string>().HasMaxLength(30);

            // Auftragswert in Franken mit Rappen, höchstens 100 000
            anfrage.Property(a => a.Auftragswert).HasPrecision(10, 2);

            // Vermittlungsgebühr in Franken mit Rappen und Satz in Prozent mit zwei Nachkommastellen
            anfrage.Property(a => a.Vermittlungsgebuehr).HasPrecision(10, 2);
            anfrage.Property(a => a.Gebuehrensatz).HasPrecision(5, 2);
            anfrage.Property(a => a.Beanstandungsgrund).HasMaxLength(500);

            // Abfragen laufen immer je Region; der Index unterstützt die Mandantentrennung.
            anfrage.HasIndex(a => a.RegionId);

            anfrage.HasOne(a => a.Region).WithMany().HasForeignKey(a => a.RegionId).OnDelete(DeleteBehavior.Restrict);
            anfrage.HasOne(a => a.Konto).WithMany().HasForeignKey(a => a.KontoId).OnDelete(DeleteBehavior.Restrict);
            anfrage.HasOne(a => a.Kategorie).WithMany().HasForeignKey(a => a.KategorieId).OnDelete(DeleteBehavior.Restrict);

            // Wird ein Helferprofil gelöscht, bleibt die Anfrage mit ihrem Verlauf erhalten.
            anfrage.HasOne(a => a.AngenommenVon).WithMany().HasForeignKey(a => a.AngenommenVonHelferprofilId)
                .OnDelete(DeleteBehavior.SetNull);

            anfrage.HasQueryFilter(a => _mandant.Uebergreifend || a.RegionId == _mandant.RegionId);
        });

        modell.Entity<Vorschlag>(vorschlag =>
        {
            vorschlag.ToTable("Vorschlaege");
            vorschlag.Property(v => v.Begruendung).HasMaxLength(400);
            // Vorhandene Vorschläge gelten nach der Migration als «Vorgeschlagen».
            vorschlag.Property(v => v.Status).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(Vorschlagsstatus.Vorgeschlagen).ValueGeneratedNever();

            // Eine helfende Person erscheint höchstens einmal je Anfrage; gelesen wird je Anfrage nach Rang.
            vorschlag.HasIndex(v => new { v.AnfrageId, v.HelferprofilId }).IsUnique();
            vorschlag.HasIndex(v => v.RegionId);

            // Offene Anfragen einer helfenden Person werden je Profil und Stand gelesen.
            vorschlag.HasIndex(v => new { v.HelferprofilId, v.Status });

            vorschlag.HasOne(v => v.Anfrage).WithMany().HasForeignKey(v => v.AnfrageId).OnDelete(DeleteBehavior.Cascade);
            vorschlag.HasOne(v => v.Helferprofil).WithMany().HasForeignKey(v => v.HelferprofilId).OnDelete(DeleteBehavior.Cascade);
            vorschlag.HasOne<Region>().WithMany().HasForeignKey(v => v.RegionId).OnDelete(DeleteBehavior.Restrict);

            vorschlag.HasQueryFilter(v => _mandant.Uebergreifend || v.RegionId == _mandant.RegionId);
        });

        // Statusverlauf je Anfrage, ohne Personen: nur Status, Zeitpunkt und auslösende Seite.
        modell.Entity<Statuseintrag>(eintrag =>
        {
            eintrag.ToTable("Statusverlauf");
            eintrag.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
            eintrag.Property(e => e.Ausloeser).HasConversion<string>().HasMaxLength(20);

            // Gelesen wird je Anfrage in zeitlicher Reihenfolge.
            eintrag.HasIndex(e => new { e.AnfrageId, e.Zeitpunkt });
            eintrag.HasIndex(e => e.RegionId);

            eintrag.HasOne(e => e.Anfrage).WithMany().HasForeignKey(e => e.AnfrageId).OnDelete(DeleteBehavior.Cascade);
            eintrag.HasOne<Region>().WithMany().HasForeignKey(e => e.RegionId).OnDelete(DeleteBehavior.Restrict);

            eintrag.HasQueryFilter(e => _mandant.Uebergreifend || e.RegionId == _mandant.RegionId);
        });

        // Chat je Anfrage: nur zwischen den beiden Beteiligten, in der Region der Anfrage.
        modell.Entity<Nachricht>(nachricht =>
        {
            nachricht.ToTable("Nachrichten");
            nachricht.Property(n => n.Seite).HasConversion<string>().HasMaxLength(20);
            nachricht.Property(n => n.Text).HasMaxLength(1000);

            // Gelesen wird je Anfrage in zeitlicher Reihenfolge; die Begrenzung zählt die letzte Minute je Absender.
            nachricht.HasIndex(n => new { n.AnfrageId, n.GesendetAm });
            nachricht.HasIndex(n => new { n.AbsenderKontoId, n.GesendetAm });
            nachricht.HasIndex(n => n.RegionId);

            nachricht.HasOne(n => n.Anfrage).WithMany().HasForeignKey(n => n.AnfrageId).OnDelete(DeleteBehavior.Cascade);
            nachricht.HasOne<Konto>().WithMany().HasForeignKey(n => n.AbsenderKontoId).OnDelete(DeleteBehavior.SetNull);
            nachricht.HasOne<Region>().WithMany().HasForeignKey(n => n.RegionId).OnDelete(DeleteBehavior.Restrict);

            nachricht.HasQueryFilter(n => _mandant.Uebergreifend || n.RegionId == _mandant.RegionId);
        });

        // Bewertung je Anfrage durch die anfragende Person, in der Region der Anfrage.
        modell.Entity<Bewertung>(bewertung =>
        {
            bewertung.ToTable("Bewertungen", tabelle =>
                tabelle.HasCheckConstraint("CK_Bewertungen_Sterne", "\"Sterne\" BETWEEN 1 AND 5"));
            bewertung.Property(b => b.Text).HasMaxLength(500);

            // Höchstens eine Bewertung je Anfrage; gelesen wird auch je Helferprofil.
            bewertung.HasIndex(b => b.AnfrageId).IsUnique();
            bewertung.HasIndex(b => b.HelferprofilId);
            bewertung.HasIndex(b => b.RegionId);

            bewertung.HasOne(b => b.Anfrage).WithOne(a => a.Bewertung).HasForeignKey<Bewertung>(b => b.AnfrageId)
                .OnDelete(DeleteBehavior.Cascade);
            bewertung.HasOne(b => b.Helferprofil).WithMany().HasForeignKey(b => b.HelferprofilId).OnDelete(DeleteBehavior.Cascade);
            bewertung.HasOne<Region>().WithMany().HasForeignKey(b => b.RegionId).OnDelete(DeleteBehavior.Restrict);

            bewertung.HasQueryFilter(b => _mandant.Uebergreifend || b.RegionId == _mandant.RegionId);
        });

        // Sprachen gelten für die ganze Plattform, ohne Regionsfilter.
        modell.Entity<Sprache>(sprache =>
        {
            sprache.ToTable("Sprachen");
            sprache.HasKey(s => s.Code);
            sprache.Property(s => s.Code).HasMaxLength(2);
            sprache.Property(s => s.Name).HasMaxLength(40);
            sprache.Property(s => s.Texte).HasColumnType("jsonb");
        });

        modell.Entity<Protokolleintrag>(eintrag =>
        {
            eintrag.ToTable("Protokoll");
            eintrag.Property(p => p.Aktion).HasMaxLength(100);
            eintrag.Property(p => p.Objekt).HasMaxLength(50);
            eintrag.Property(p => p.ObjektId).HasMaxLength(50);
            eintrag.Property(p => p.Detail).HasMaxLength(250);

            // Gelesen wird je Region und neueste zuerst.
            eintrag.HasIndex(p => new { p.RegionId, p.Zeitpunkt });

            eintrag.HasOne(p => p.Region).WithMany().HasForeignKey(p => p.RegionId).OnDelete(DeleteBehavior.Restrict);

            // Einträge ohne Region sieht nur der Plattformbetrieb.
            eintrag.HasQueryFilter(p => _mandant.Uebergreifend || p.RegionId == _mandant.RegionId);
        });

        // Referenzdaten von swisstopo, für alle Regionen gleich und darum ohne Mandantenfilter.
        modell.Entity<Ortschaft>(ortschaft =>
        {
            ortschaft.ToTable("Ortschaften");
            ortschaft.Property(o => o.Postleitzahl).HasMaxLength(4);
            ortschaft.Property(o => o.Zusatzziffer).HasMaxLength(2);
            ortschaft.Property(o => o.Name).HasMaxLength(120);
            ortschaft.Property(o => o.Gemeinde).HasMaxLength(120);
            ortschaft.Property(o => o.Kanton).HasMaxLength(2);
            ortschaft.Property(o => o.Sprache).HasMaxLength(10);
            ortschaft.Property(o => o.Standort).HasColumnType("geography (Point, 4326)");

            // Eine Zeile je Postleitzahl, Zusatzziffer und Gemeinde.
            ortschaft.HasIndex(o => new { o.Postleitzahl, o.Zusatzziffer, o.BfsNummer }).IsUnique();

            // Räumlicher Index für die Suche nach der nächsten Ortschaft.
            ortschaft.HasIndex(o => o.Standort).HasMethod("gist");
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        KontrolliereMandant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        KontrolliereMandant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    // Schreiben ist nur innerhalb der Region der laufenden Anfrage erlaubt; der Filter allein schützt nur das Lesen.
    private void KontrolliereMandant()
    {
        if (_mandant.Uebergreifend)
        {
            return;
        }

        foreach (var eintrag in ChangeTracker.Entries())
        {
            if (eintrag.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            Guid? region;
            switch (eintrag.Entity)
            {
                case Konto konto:
                    region = konto.RegionId;
                    break;
                case Helferprofil profil:
                    region = profil.RegionId;
                    break;
                case Anfrage anfrage:
                    region = anfrage.RegionId;
                    break;
                case Verifizierung nachweis:
                    region = nachweis.RegionId;
                    break;
                case Vorschlag vorschlag:
                    region = vorschlag.RegionId;
                    break;
                case Statuseintrag statuseintrag:
                    region = statuseintrag.RegionId;
                    break;
                case Nachricht nachricht:
                    region = nachricht.RegionId;
                    break;
                case Bewertung bewertung:
                    region = bewertung.RegionId;
                    break;
                case Protokolleintrag protokoll:
                    // Ein Notfall-Stopp ohne Anmeldung und Referenzdaten werden ohne Region protokolliert.
                    if (protokoll.RegionId != _mandant.RegionId)
                    {
                        throw new MandantenVerletzung("Schreibzugriff ausserhalb der Region der Anfrage.");
                    }

                    continue;
                default:
                    continue;
            }

            if (region is null || region != _mandant.RegionId)
            {
                throw new MandantenVerletzung("Schreibzugriff ausserhalb der Region der Anfrage.");
            }
        }
    }
}
