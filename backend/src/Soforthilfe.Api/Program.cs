using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Prometheus;
using Soforthilfe.Api.Anmeldung;
using Soforthilfe.Api.Betrieb;
using Soforthilfe.Api.Echtzeit;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Api.Konfiguration;
using Soforthilfe.Api.Mandanten;
using Soforthilfe.Dienste;
using Soforthilfe.Dienste.Betrieb;
using Soforthilfe.Dienste.Echtzeit;
using Soforthilfe.Dienste.Helfende;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Orte;

var builder = WebApplication.CreateBuilder(args);

// Lokale Entwicklung: Werte aus der .env im Repository übernehmen.
// Bereits gesetzte Umgebungsvariablen haben Vorrang, darum wird die Quelle danach neu eingelesen.
if (builder.Environment.IsDevelopment())
{
    UmgebungsDatei.Laden();
    builder.Configuration.AddEnvironmentVariables();
}

// Kein Serverkopf mit Produktname und Version in den Antworten.
builder.WebHost.ConfigureKestrel(optionen => optionen.AddServerHeader = false);

// Ausserhalb der Entwicklung als JSON protokollieren, damit die Protokolle maschinell auswertbar sind.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole();
}

// Fehler beim Lesen des JSON nennen keine internen Typen; Texte mit Steuerzeichen ergeben 400 statt eines Serverfehlers.
builder.Services.AddControllers().AddJsonOptions(optionen =>
{
    optionen.AllowInputFormatterExceptionMessages = false;
    optionen.JsonSerializerOptions.Converters.Add(new TextOhneSteuerzeichen());
});

// Anmeldung mit JWT: Schlüssel, Herausgeber und Zielgruppe stammen aus der Umgebung.
var jwt = JwtEinstellungen.Lesen(builder.Configuration);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenDienst>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(optionen =>
    {
        // Kurze Namen («sub», «role», «region») unverändert übernehmen.
        optionen.MapInboundClaims = false;
        optionen.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Herausgeber,
            ValidateAudience = true,
            ValidAudience = jwt.Zielgruppe,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.Schluessel,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };

        // Echtzeit: Beim Aufbau einer WebSocket-Verbindung kann der Browser keinen Kopf setzen. Das Token kommt darum
        // nie in die Adresse (dort stünde es in Protokollen), sondern aus einem kurzlebigen Cookie, das nur für diesen
        // Pfad gilt (siehe EchtzeitAnmeldung). Überall sonst gilt nur der Kopf Authorization.
        optionen.Events = new JwtBearerEvents
        {
            OnMessageReceived = kontext =>
            {
                if (kontext.Request.Path.StartsWithSegments(EchtzeitHub.Pfad)
                    && kontext.Request.Cookies.TryGetValue(EchtzeitAnmeldung.Cookie, out var token)
                    && !string.IsNullOrEmpty(token))
                {
                    kontext.Token = token;
                }

                return Task.CompletedTask;
            },

            // Ein gelöschtes Konto meldet sich nicht mehr an, auch nicht mit einem noch gültigen Token.
            OnTokenValidated = async kontext =>
            {
                var konten = kontext.HttpContext.RequestServices.GetRequiredService<IKontoDienst>();
                if (!Guid.TryParse(kontext.Principal?.FindFirst("sub")?.Value, out var kontoId)
                    || !await konten.BestehtAsync(kontoId, kontext.HttpContext.RequestAborted))
                {
                    kontext.Fail("Das Konto besteht nicht mehr.");
                }
            },
        };
    });
builder.Services.AddAuthorization();

// Zentrale Fehlerbehandlung: Fehler werden einheitlich als «application/problem+json» beantwortet.
// Jedes Problem-Dokument enthält «fehler» (Text für die Oberfläche) und bei Eingabefehlern «feld».
builder.Services.AddProblemDetails(optionen => optionen.CustomizeProblemDetails = FehlerAntwort.Ergaenzen);
builder.Services.AddExceptionHandler<ZentraleFehlerbehandlung>();

// Zustandsprüfungen; weitere Prüfungen (zum Beispiel die Datenbank) tragen den Tag «bereit».
builder.Services.AddHealthChecks();

// Fachdienste inklusive Datenzugriff. Die Schnittstelle kennt nur die Dienstschicht.
builder.Services.AddDienste(builder.Configuration);

// Betriebskennzahlen für Prometheus: die Kennzahlen der Fachlogik sowie Prozess und .NET-Laufzeit. Die
// Messwerte der ASP.NET-Bibliotheken und Ereigniszähler bleiben aus, die Anfragen zählt bereits der Lastverteiler.
Metrics.SuppressDefaultMetrics(new SuppressDefaultMetricOptions { SuppressMeters = true, SuppressEventCounters = true });
builder.Services.AddSingleton<IKennzahlen, PrometheusKennzahlen>();

// Hinweise und Chat in Echtzeit (SignalR): Verbindungen gehören zum Konto aus dem Token; die Dienste senden über
// IHinweisDienst und INachrichtenVersand. PostgreSQL verteilt jede Sendung an alle Instanzen (NOTIFY und LISTEN),
// jede Instanz stellt sie ihren eigenen Verbindungen zu.
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, KontoKennung>();
builder.Services.AddEchtzeit<EchtzeitZustellung>();

var app = builder.Build();

// Kennzahlen gleich beim Start anlegen: Prometheus sieht sie ab dem ersten Abruf, auch vor der ersten Anfrage.
app.Services.GetRequiredService<IKennzahlen>();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Reihenfolge: zuerst das Token prüfen, dann die Region festlegen, dann die Berechtigungen.
app.UseAuthentication();
app.UseMiddleware<MandantenMiddleware>();
app.UseAuthorization();

app.MapControllers();

// Nur WebSocket: Jede Verbindung bleibt bei einer Instanz, ohne Zuordnung im Lastverteiler. Läuft das Token ab,
// wird die Verbindung geschlossen; die Oberfläche meldet sich neu an und verbindet sich wieder.
// Kurzlebiges Cookie für den Aufbau der Verbindung; der Aufruf braucht das Token im Kopf Authorization.
app.MapPost(EchtzeitAnmeldung.Pfad, EchtzeitAnmeldung.Setzen).RequireAuthorization();

app.MapHub<EchtzeitHub>(EchtzeitHub.Pfad, optionen =>
{
    optionen.Transports = HttpTransportType.WebSockets;
    optionen.CloseOnAuthenticationExpiration = true;
});

// Kennzahlen für Prometheus im internen Netz (api-1:8080, api-2:8080). Der Lastverteiler leitet nur /api und
// /health an die Schnittstelle; /metrics ist von aussen nicht erreichbar.
app.MapMetrics("/metrics");

// Lebt der Prozess? Ohne weitere Prüfungen.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

// Ist die Anwendung bereit? Führt alle Prüfungen mit dem Tag «bereit» aus.
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = eintrag => eintrag.Tags.Contains("bereit") });

// Mehrere Instanzen starten gleichzeitig: Die Startsperre in PostgreSQL lässt die folgenden Arbeiten immer nur eine
// Instanz ausführen; die anderen warten und finden danach Schema, Verzeichnis und Testdaten vor.
await using (await app.Services.StartsperreAsync(app.Configuration))
{
    // Im Container entsteht das Schema beim Start aus den Migrationen (Datenbank__MigrationBeimStart=true).
    if (app.Configuration.GetValue<bool>("Datenbank:MigrationBeimStart"))
    {
        await app.Services.MigriereDatenbankAsync();
    }

    // Amtliches Ortschaftenverzeichnis (swisstopo): Referenzdaten, in jeder Umgebung einmal eingelesen.
    await app.Services.LeseOrtschaftenEinAsync(app.Configuration);

    // Testdaten mit fiktiven Personen nur auf ausdrücklichen Wunsch laden (Testdaten__Laden=true).
    var testdatenGeladen = app.Configuration.GetValue<bool>("Testdaten:Laden")
        && await app.Services.LadeTestdatenAsync(app.Configuration["TESTDATEN_PASSWORT"]);

    // Helferprofile ohne Standort erhalten den Punkt ihrer Postleitzahl, damit die Kandidatensuche sie findet.
    await app.Services.ErgaenzeStandorteAsync();

    // Neu geladene Testanfragen erhalten danach ihre Vorschläge wie jede erfasste Anfrage.
    if (testdatenGeladen)
    {
        await app.Services.ErzeugeTestvorschlaegeAsync();
    }
}

await app.RunAsync();
