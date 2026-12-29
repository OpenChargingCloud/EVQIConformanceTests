# EVQI-Konformitätstests

> **Sprache / Language:** [English (`README.md`)](README.md) | **Deutsch (`README.de.md`)**

Offene Konformitätstests für Ladestationen, CSMS und Roaming-Partner. Wer ein Produkt betreibt, kann jeden Test nachvollziehen und wiederholen. Ziel, Methode und Weg stehen im [Arbeitsplan](PLAN.de.md). Maßgeblich ist die englische Fassung.

**Stand:** die ersten beiden Durchstiche des Moduls "Transport und Kryptografie": die Verbindung und OCPI 2.3.0 als Nachrichten darüber. Es gibt noch keinen Konformitätsbeleg, und kein Ergebnis hier ist einer.

## Was heute geprüft wird

Der Prüfstand spielt die andere Seite einer Verbindung, über `wss://` und über `ssh://`. Erst verhält er sich richtig, dann macht er genau eine Sache falsch.

| Produkt | Transport | Was der Prüfstand falsch macht |
|---|---|---|
| Client, z. B. eine Station | WSS | Zertifikat einer fremden CA, Zertifikat für einen anderen Server, nicht angebotenes Subprotokoll, ungültiges UTF-8 |
| Client, z. B. eine Station | SSH | fremder Host-Key, nicht angebotenes Subprotokoll, kein Subprotokoll, ungültiges UTF-8 |
| Server, z. B. ein CSMS | WSS | falsches Passwort, unbekanntes Subprotokoll, ungültiges UTF-8 |
| Server, z. B. ein CSMS | SSH | falscher Schlüssel, unbekanntes Subprotokoll, kein Subprotokoll, ungültiges UTF-8 |

Diese Fälle laufen für OCPP und für OCPI. Bei OCPI wird "kein Subprotokoll" auch über WSS geprüft.

Bei OCPI 2.3.0 ist der Prüfstand der EMSP, wenn das Produkt ein CPO ist, und umgekehrt. Dann prüft er auch die Nachrichten, über beide Transporte und unabhängig davon, wer die Verbindung aufgebaut hat:

| Was der Prüfstand sendet | Was das Produkt tun muss |
|---|---|
| eine Aktion, die niemand kennt, oder eine in unbekannter Version | mit `NotImplemented` antworten und verbunden bleiben |
| eine Anfrage ohne Payload oder mit einer Liste als Payload | mit `FormationViolation` antworten und verbunden bleiben |
| eine Antwort, auf die niemand wartet, oder einen Text, der kein Frame ist | sie ignorieren |
| Eigenschaften, die niemand kennt | antworten, als wären sie nicht da |
| `GetLocations.v2.3.0`, `ocpi.GetLocations.v2.3.0` | wie auf `GetLocations` antworten |
| eine Anfrage im Namen einer anderen Partei | mit `SecurityError` antworten |
| ein Objekt einer anderen Partei | mit `SecurityError` antworten |
| ein Objekt, das 10 Minuten in der Zukunft geändert wurde | mit `FormationViolation` antworten |
| eine Anfrage nach einem unbekannten Standort | mit `NotFound` und dem Statuscode 2003 antworten |
| eine Anfrage nach einer Liste | mit den Objekten und `total_count` antworten |

Vor den ersten neun sendet der Prüfstand jeweils die gleiche Art von Anfrage ohne Fehler. Ein Produkt, das auch diese ablehnt, hat nichts bewiesen.

Die 24 Anforderungen hinter alldem stehen auf Englisch und Deutsch in [`catalogue/EVQI-NET.yaml`](catalogue/EVQI-NET.yaml). Die zu OCPI stammen aus dem Papier [OCPI over WebSocket and SSH](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/OCPI/OCPI-over-WebSocket-and-SSH.md), das noch ein Entwurf ist. Die ersten Prüflinge sind die Ladestation, das CSMS und der EMSP der Open Charging Cloud. Was sie nicht erfüllen, steht in den [Befunden](FINDINGS.de.md).

## Wie ein Urteil entsteht

1. Der Prüfstand schreibt alles, was geschieht, in einen **Verlauf**: ein JSON-Objekt je Zeile, mit Mikrosekunden auf der Uhr des Prüfstands. Passwörter stehen nie darin.
2. **Monitore** beurteilen den Verlauf, und nur ihn. Ein Monitor beschreibt eine Eigenschaft, etwa "nach einem ungültigen Text endet die Verbindung innerhalb von 10 s, und vorher kommt keine Nachricht". Er ist kein Drehbuch: Nachrichten, um die es nicht geht, stören ihn nicht.
3. Jeder Lauf beginnt mit einer **Kontrolle**, in der das Produkt eine Anfrage beantworten muss. Ohne gelungene Kontrolle lautet das Urteil *Inconclusive*, nie *Pass*.

| Urteil | Bedeutung |
|---|---|
| Pass | die Anforderung wurde auf die Probe gestellt und erfüllt |
| Fail | sie wurde verletzt; das Urteil nennt die Ereignisse, die es zeigen |
| Inconclusive | der Lauf beweist nichts, weder so noch so |
| NotApplicable | die Anforderung betrifft diese Rolle, diesen Transport oder diesen Fall nicht |
| Error | der Prüfstand selbst hat versagt |

Auch der Prüfstand wird geprüft: mit Clients und Servern, die alles richtig machen und bestehen müssen, und mit solchen, die eine Sache falsch machen und auffallen müssen.

## Bauen und testen

Nötig ist das .NET 11 SDK.

```powershell
git clone --recurse-submodules https://github.com/OpenChargingCloud/EVQIConformanceTests.git
```

Der Prüfkern braucht sonst nichts:

```powershell
dotnet test conformance/EVQIConformance.Core.Tests
```

Die Transporttests bauen Station, CSMS und EMSP aus dem Submodul. Dafür sind die ISO-15118-Schemas nötig, die der ISO gehören und nicht weitergegeben werden dürfen. Siehe ["Two things that are not in this repository"](https://github.com/OpenChargingCloud/EVChargingTestEnvironment#two-things-that-are-not-in-this-repository). Danach:

```powershell
dotnet test conformance/EVQIConformance.Transport.Tests -p:SkipFrontendBuild=true
```

Die Verläufe liegen dann in `conformance/EVQIConformance.Transport.Tests/bin/Debug/net11.0/transcripts`. Alles läuft auf `127.0.0.1`; weder Zeitserver noch Nameserver werden gefragt.

## Grenzen

- Für SSH selbst nutzt der Prüfstand dieselbe Bibliothek wie die ersten Prüflinge (Hermod). Ein Fehler, den beide Enden teilen, fällt hier nicht auf. Die WebSocket-Frames und die Nachrichten-Frames über SSH liest eigener Code.
- OCPI wird nur als JSON geprüft. Noch nicht geprüft werden CBOR, die Kommandos und ihre späteren Ergebnisse, `response_url`, wiederholte und gleichzeitige Anfragen, ob die Listen vollständig sind und ob die Module tun, wofür sie da sind.
- Wo ein Produkt wegen eines Befundes gar nicht erst antwortet, bleiben die Anforderungen dahinter *Inconclusive*. Zurzeit ist das so, wenn CSMS und EMSP die Verbindung über OCPI selbst aufbauen (F-07).
- Ein Kommandozeilenwerkzeug für fremde Produkte gibt es noch nicht; ein Adapter für ein Produkt wird in C# geschrieben.
- Bisher lief alles nur unter Windows.

## Aufbau

```
catalogue/    die Anforderungen
src/          EVQIConformance.Core    Verlauf, Monitore, Urteile
              EVQIConformance.Bench   der Prüfstand und sein Fehlverhalten
conformance/  die Tests von beiden und der ersten Prüflinge
libs/         EVChargingTestEnvironment mit den Prüflingen
```

## Lizenz

[GNU Affero General Public License 3.0](LICENSE)
