import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr';

/// Hinweise und Chat-Nachrichten in Echtzeit über WebSocket (SignalR). Die Oberfläche hört nur zu; ein Hinweis
/// enthält Art, Anfrage, Vorschlag und Zeitpunkt, die Daten lädt die Seite danach über die Schnittstelle. Gesendet
/// wird über die Schnittstelle. Bricht die Verbindung ab, baut der Client sie selbst wieder auf; ohne Verbindung
/// bleibt alles über die Schnittstelle abrufbar.

const pfad = '/api/echtzeit';
const anmeldung = '/api/echtzeit-anmeldung';
const neuerVersuchNachMs = 15_000;

let verbindung = null;
let wartet = null;

/// Verbindet mit dem Token des Kontos und meldet Hinweise an «hinweis», Chat-Nachrichten an «nachricht».
/// Eine bestehende Verbindung endet zuvor.
export async function echtzeitStarten(token, { hinweis, nachricht }) {
  await echtzeitBeenden();
  if (!token) {
    return;
  }

  const neu = new HubConnectionBuilder()
    // Nur WebSocket, ohne vorherige Aushandlung: Die Verbindung bleibt bei einer Instanz der Schnittstelle.
    .withUrl(pfad, {
      // Vor jedem Verbindungsaufbau ein kurzlebiges Cookie für die Echtzeit holen. Das Token steht so nie in der
      // Adresse; die leere Rückgabe verhindert, dass der Client es als Parameter anhängt.
      accessTokenFactory: async () => {
        await fetch(anmeldung, { method: 'POST', headers: { Authorization: `Bearer ${token}` } });
        return '';
      },
      transport: HttpTransportType.WebSockets,
      skipNegotiation: true
    })
    .withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000])
    // Verbindungsfehler zeigt die Oberfläche nicht in der Konsole; der Stand bleibt über die Schnittstelle abrufbar.
    .configureLogging(LogLevel.None)
    .build();
  neu.on('hinweis', (eintrag) => hinweis(eintrag));
  neu.on('nachricht', (eintrag) => nachricht(eintrag));
  verbindung = neu;

  const versuchen = async () => {
    wartet = null;
    if (verbindung !== neu) {
      return;
    }
    try {
      await neu.start();
    } catch {
      // Schnittstelle nicht erreichbar: später erneut versuchen, solange dieselbe Sitzung gilt.
      if (verbindung === neu) {
        wartet = setTimeout(versuchen, neuerVersuchNachMs);
      }
    }
  };
  await versuchen();
}

export async function echtzeitBeenden() {
  if (wartet) {
    clearTimeout(wartet);
    wartet = null;
  }
  const alt = verbindung;
  verbindung = null;
  if (alt) {
    try {
      await alt.stop();
    } catch {
      // Bereits getrennt
    }
  }
}
