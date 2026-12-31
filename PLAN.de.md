# EVQI-Konformitätsprüfung und -Zertifizierung: Arbeitsplan

> **Sprache / Language:** [English (`PLAN.en.md`)](PLAN.en.md) | **Deutsch (`PLAN.de.md`)**

**Entwurf 0.13**, 2026-12-26 (Beginn der Umsetzung mit dem Transportmodul; Stand am Anfang von Kapitel 9)

Stand der Quellen: Whitepapers `7dcaa66`, EVChargingTestEnvironment `4c3a2ce`, ChargyCore.NET `289ddb0`.

---

## 1. Ziel

Unser wichtigster Kunde ist der **Nutzer eines Produkts**, zuerst der Betreiber von Ladestationen. Er soll nicht glauben müssen, dass ein Produkt zertifiziert ist. Er kann die Behauptung **selbst nachvollziehen und am eigenen Gerät im laufenden Betrieb nachtesten**, mit denselben offenen Tests wie der Hersteller und jedes Labor.

Ein Hersteller reicht ein Produkt ein (Ladestation, Local Controller, CSMS, EMSP, Energiezähler, ...) und erhält nach bestandener Prüfung einen **digitalen, signierten Konformitätsbeleg**. Dritte können ihn offline prüfen, und die Prüfung dahinter lässt sich wiederholen. Danach wird **jeder neue Softwarestand** automatisch nachgeprüft, bei Bedarf mehrmals pro Woche.

**Der Beleg soll etwas bewegen.** Er bestätigt nicht den heutigen Stand der Technik, sondern verlangt, was für sicheres Laden nötig ist: zum Beispiel NTS, einen kryptoagilen Transport und bei OCPI den Umstieg auf mindestens WebSocket. Dass heute kaum ein Produkt besteht, ist also der Ausgangspunkt. Wer durchfällt, erfährt genau, was noch fehlt.

Fünf Eigenschaften unterscheiden das Projekt von heutigen Programmen:

1. **Geprüft werden Eigenschaften, keine Drehbücher.** Zusätzliche Nachrichten sind erlaubt, solange sie keine Anforderung verletzen.
2. **Geprüft wird die Konfiguration, die auch betrieben wird**, also mit eingeschalteten Herstellererweiterungen.
3. **Der Beleg ist ein maschinenlesbares Dokument** mit Prüfumfang, Prüfgrundlage, Softwareidentität und Verweis auf ein wiederholbares Evidenzpaket.
4. **Zertifizierung ist ein laufender Betrieb, kein Einmaltest.** Belege haben kein Ablaufdatum, gelten aber immer nur für den geprüften Softwarestand.
5. **Nichts am Verfahren ist geheim.** Anforderungen, Tests, Regeln und Evidenz sind öffentlich. Ein Beleg, den niemand nachprüfen kann, ist nur eine Behauptung.

Nicht-Ziele: Ersatz für OCPP- oder OCPI-Zertifizierung, eichrechtliche Baumusterprüfung oder CRA-Konformitätsbewertung. Eine Akkreditierung ist möglich, aber keine Voraussetzung (Kapitel 8).

---

## 2. Die wichtigsten Entscheidungen vorab

| Nr. | Vorschlag | Warum |
|---|---|---|
| E1 | **Das LLM fällt nie ein Urteil.** Es schlägt vor, ordnet ein und bedient. Pass oder Fail entscheidet deterministischer Code. | Ein Zertifikat muss in Jahren reproduzierbar und anfechtbar sein (Kapitel 5). |
| E2 | **Das Problem der Zwischennachrichten löst zuerst die Prüfmethode**, nicht das LLM. | Anforderungen als Eigenschaften über den Nachrichtenverlauf ignorieren Unbeteiligtes von selbst (Kapitel 4). |
| E3 | **Zuerst ein dünner Durchstich**: wenige Anforderungen, aber die ganze Kette bis zum geprüften Beleg. | Die Risiken liegen an den Übergängen, nicht in der Menge der Tests. |
| E4 | **Reihenfolge: zuerst Transport und Kryptografie, dann sichere Zeit** (entschieden am 2026-12-25). | Alles andere läuft über TLS, WebSocket oder SSH, auch der Schlüsselaustausch von NTS. Sichere Zeit ist danach das erste Fachmodul (3.4 und 3.5). |
| E5 | **Die Referenzimplementierung ist Prüfling, nicht Maßstab.** | Sonst bestätigt der Code sich selbst. |
| E6 | **Vertrauen entsteht durch Nachprüfen, nicht durch eine Stelle.** Wer prüft, wiederholt oder widerspricht, signiert unter eigenem Namen. | Der Nutzer sieht, wer was bestätigt hat, und kann es selbst wiederholen (6.6 und Kapitel 8). |
| E7 | **Laufend statt einmalig** (entschieden am 2026-12-25). Ein Lauf für einen neuen Softwarestand kommt ohne Handgriff aus. Belege laufen nicht ab, sondern haben einen Status. | Software ändert sich ständig. Ein Beleg für einen Stand, den niemand mehr betreibt, nützt nichts (6.4). |
| E8 | **Offen und nachtestbar** (entschieden am 2026-12-25). Jede Anforderung sagt, wie ein Nutzer sie am eigenen Gerät nachtestet. | Zertifiziert wird im Labor, gebraucht wird das Produkt im Betrieb. Nur dort zeigt sich, ob die Behauptung stimmt (4.5). |
| E9 | **Zuerst die Betreiber** (entschieden am 2026-12-25). Fahrer kommen vielleicht später dazu. | Betreiber haben Zugriff auf Gerät, Konfiguration und Verkehr und können deshalb am meisten selbst nachtesten (4.5). |
| E10 | **Station und CSMS sind zugleich die ersten Prüflinge** (entschieden am 2026-12-25), danach der Local Controller. | Betreiber haben beide Enden der Verbindung. Der erste Durchstich wird dadurch größer. |
| E11 | **Transport und Kodierung sind gleichwertig** (entschieden am 2026-12-25). Ein Client braucht TLS/WebSocket oder SSH und JSON oder Metrological CBOR, jeweils mindestens eins. Ein Server muss alles können. Gewöhnliches HTTPS zählt bei OCPI nicht. | So passt jede zertifizierte Station zu jedem zertifizierten CSMS (3.4). |
| E12 | **Eigenes, kryptoagiles EVQI-Kryptoprofil** (entschieden am 2026-12-25). Ed25519 und ECDSA zählen darin als **eine** Verfahrensfamilie. | Die meisten externen Profile sind nicht wirklich kryptoagil (3.4). |
| E13 | **Der englische Text ist maßgeblich** (entschieden am 2026-12-25). | Wie bei den Whitepapers. Ein Widerspruch zwischen den Fassungen gilt trotzdem als Fehler und wird in beiden behoben. |
| E14 | **Das Prüfgerät steht beim Hersteller**, das Labor steuert es aus der Ferne (entschieden am 2026-12-25). | Das ist auch für große Stationen machbar. Den Preis zahlt die Glaubwürdigkeit, deshalb zählt das Nachtesten im Feld umso mehr (6.4). |
| E15 | **Fehlschläge sind sofort öffentlich** (entschieden am 2026-12-25). Übergangsfrist 90 Tage, bei Sicherheitslücken 14. Schutzfrist für Einzelheiten höchstens 30 Tage. | Der Betreiber erfährt es zur selben Zeit wie alle anderen (6.5 und 6.6). |
| E16 | **Träger ist ein Quorum aus mehreren Haltern**, wie bei den WWCP-Roamingnetzen (entschieden am 2026-12-25). | Keine einzelne Firma entscheidet über Katalog, Testsuite und Register (Kapitel 8). |
| E17 | **Beim LLM genügen offene Gewichte** (entschieden am 2026-12-25). | Es fällt kein Urteil, also hängt kein Ergebnis an seinen Trainingsdaten (Kapitel 5). |
| E18 | **Die Anforderungen richten sich nach dem Ziel, nicht nach dem, was Produkte heute können** (entschieden am 2026-12-25). NTS ist Pflicht, auch für das CSMS. | Hersteller sollen umsetzen, was fehlt. Eine Anforderung, die alle schon erfüllen, bewegt nichts (Kapitel 1). |

---

## 3. Ausgangslage

### 3.1 Was heute bei OCPP gilt

Aus den Dokumenten der Open Charge Alliance (OCA):

- **Erweiterungen bleiben außen vor.** Für OCPP 2.0.1 wird eine Station gegen ein simuliertes CSMS geprüft, das alle gemeldeten Erweiterungen abschaltet. Bei OCPP 1.6 hat das simulierte Gegenüber keine Erweiterungen ([Customizing OCPP Implementations][oca-custom], 1.5.2 und 2.3.2). Das Zertifikat sagt damit nichts über das Verhalten mit Erweiterungen.
- **Die Testfälle sind Abläufe.** OCPP 2.1 Part 6 verlangt, Nachrichten wie im Szenario beschrieben zu senden. Ausnahmen bei der Reihenfolge stehen einzeln an Testfällen oder in den allgemeinen Regeln. Eine allgemeine Regel für unerwartete Zusatznachrichten habe ich dort nicht gefunden. Das passt zu der Erfahrung, dass Erweiterungen Tests brechen; wie das Testwerkzeug OCTT sich genau verhält, ist noch zu messen (AP 0.4).
- **Handarbeit gibt es vor allem bei der Erstprüfung:** Stecken, Autorisieren, Neustarten. Für schon zertifizierte Produkte mit neuer Firmware gibt es eine automatisierte Nachprüfung über eine API ([Certification Procedure v3.6.2][oca-proc], Abschnitt zur Re-Zertifizierung).
- **Jede neue Firmware verliert das Zertifikat**, bis sie erneut geprüft ist (ebenda, Kapitel 9). Für häufige Versionen gibt es die automatisierte Nachprüfung; gemeint sind dort einige pro Jahr. Unser Ziel sind mehrere pro Woche.
- **Die Einzelheiten bleiben vertraulich.** Ausführliche Testprotokolle gehen an den Hersteller, und Hersteller und Labor schließen eine gegenseitige NDA. Öffentlich ist die Liste der Zertifikate (ebenda, Kapitel 7, 8 und 10). Ein Betreiber kann damit prüfen, dass ein Zertifikat existiert, aber nicht, was im Test geschah.

Für OCPI habe ich kein veröffentlichtes Zertifizierungsprogramm der EVRoaming Foundation gefunden, nur Hinweise, dass es in Arbeit ist. Falls dir ein laufendes Programm bekannt ist, gehört es in AP 0.4.

### 3.2 Was wir schon haben

| Baustein | Vorhanden | Lücke für die Zertifizierung |
|---|---|---|
| **EVChargingTestEnvironment** | Fahrzeug, Station, Local Controller, CSMS, EMSP und Netzbetreiber in einem Prozess, mit PKI und absichtlich defekten V2G-Zertifikaten; Hop-by-Hop- und End-to-End-Tests | Station und CSMS lassen sich nicht weglassen, die übrigen Rollen schon. Es fehlen ein Platz für fremde Prüflinge und gezieltes Fehlverhalten. |
| **Einzelne Konformitätssuiten** (ISO 15118, OCPP, NTS, DNS, PKI, SSH, mCBOR, TOTP, POI, Chargy, ...) | Prüfkerne, Vektoren, Interop gegen Fremdimplementierungen, `FINDINGS.md`, Mutationstests | Sie prüfen Bibliotheken, keine eingereichten Produkte. Es gibt kein gemeinsames Ergebnisformat. |
| **Chargy-Evidenzpaket** (`.vep`, `.vepl`) in ChargyCore.NET und ChargyCore.TS | Manifest, Replay, Endorsements, RFC-3161-Zeitrunden, Langzeitprüfung, zwei unabhängige Implementierungen | Bericht und Regeln sind auf Ladevorgänge zugeschnitten. Der allgemeine Teil muss herausgelöst werden. Eine Schwärzung oder Pseudonymisierung fehlt. |
| **Urdr, PKI, COSE.NET, MetrologicalCBOR.NET** | Zeitstempel, CA, Signaturen, Kodierung | keine für den Piloten |
| **WWCP_Node** | Weboberfläche, Konten, Zertifikatsspeicher, signiertes Log | öffentliches Register und Einreichung von Prüfaufträgen |
| **MCP** | baut bereits auf `Microsoft.Extensions.AI.Abstractions` auf | Anbindung eines lokalen Modells |
| **SteVeTests** | SteVe läuft unter WSL als fremdes CSMS (OCPP 1.6) | Einbindung als Prüfling |

### 3.3 Der eigentliche Engpass: prüfbare Anforderungen

Die EVQI-Papiere sind überwiegend Konzepte und Entwürfe. **40 von 71 Dokumenten enthalten kein einziges** MUST, SHALL, SHOULD oder MAY in Großschreibung. Das zentrale Papier zum Transport hat auf 2.915 Zeilen drei davon, die Key-Pins-Spezifikation auf 713 Zeilen dagegen 44. Das Hauptpapier zur sicheren Zeit hat auf 855 Zeilen elf, *OCPP over SSH* auf 1.678 Zeilen keines.

Ohne nummerierte, eindeutige Anforderungen gibt es nichts zu zertifizieren. **Phase 1 ist deshalb Spezifikationsarbeit** und wird für jedes weitere Modul wiederholt.

### 3.4 Fundament: Transport und Kryptografie

**Umfang.** Geprüft werden beide Seiten: Station und Local Controller als Client, Local Controller und CSMS als Server, bei OCPI die beiden Roaming-Partner.

| Teil | Was geprüft wird | Vorhanden | Lücke |
|---|---|---|---|
| `EVQI-NET-TLS` | Versionen, Cipher Suites, Zertifikatskette, Name, Gültigkeit, Sperrung, mTLS, Downgrade | einzelne Tests in Hermod und den HTTP-Suiten; testssl.sh dort nur geplant | **keine eigene TLS-Suite** |
| `EVQI-NET-CRYPTO` | Ablehnung falscher Signaturen, ungültiger Schlüsselanteile und schwacher Verfahren | Testvektoren für SSH und QUIC, einzelne Kryptotests | keine systematischen Negativvektoren gefunden, Wycheproof nur im SSH-Plan genannt |
| `EVQI-NET-WS` | RFC 6455: Handshake, Subprotokoll, Frames, Close-Codes, Grenzen | Autobahn in beide Richtungen, viele eigene Tests in Hermod | Anwendung auf fremde Produkte |
| `EVQI-NET-SSH` | Host-Key-Prüfung, Strict KEX, Algorithmen, Anmeldung | SSHConformanceTests mit neun fremden Implementierungen | Anwendung auf fremde Produkte |
| `EVQI-NET-OCPP-SSH` | Subsystem `ocpp@open.charging.cloud`: HELLO, Frames, Identität, Rechte | [Papier][ocpp-ssh] mit Testvektoren, End-to-End-Tests | Vektoren stammen aus Hermods eigenem Encoder. Für die Frames gibt es zwei unabhängige Codecs (AsyncSSH in SSHConformanceTests und der des Prüfstands), die Vektoren sind damit aber noch nicht gegengerechnet; keine zweite Implementierung von OCPP darüber bekannt |
| `EVQI-NET-OCPI-WS` | OCPI-Module als Nachrichten über WebSocket: Subprotokolle `ocpi2.3.0` und `ocpi` als Default-Namespace, Version und Hersteller-Varianten im Namen der Aktion, Rechte je Partei | [Papier, Entwurf 0.3][ocpi-messages] mit allen Modulen; Code in [WWCP_OCPI][wwcp-ocpi] | Papier noch nicht freigegeben; im Code 35 Nachrichten (Standorte, Ladevorgänge, CDRs, Tarife, Tokens, Kommandos, HubClientInfo), Ladeprofile und Bezahlen fehlen; Namespaces und Versionen in Aktionen fehlen noch; 12 Anforderungen im Katalog unter `EVQI-NET-OCPI`, dieselben für beide Transporte |
| `EVQI-NET-OCPI-SSH` | dieselben Nachrichten über das Subsystem `ocpi@open.charging.cloud` | Code und Tests in [WWCP_OCPI][wwcp-ocpi], ein End-to-End-Aufbau | wie bei WebSocket |
| `EVQI-NET-CBOR` | Metrological CBOR statt JSON: im Mischbetrieb mit JSON auf derselben Verbindung (Text- und Binary-Frames), deterministische Kodierung, Größen mit Einheit, kein Rückfall auf JSON, wenn CBOR fest eingestellt ist | [Papier][ocpp-cbor] mit Umsetzung für OCPP 2.1 und 1.6, eigene Tests | bei OCPI stehen die Einheiten im [Entwurf][ocpi-messages], der Code übersetzt JSON aber nur allgemein nach CBOR; keine zweite Implementierung bekannt; der Mischbetrieb fehlt noch im Code, dort hat jede Verbindung eine feste Kodierung |

**Welche Wege ein Produkt können muss** (E11)

| Seite | Transport | Kodierung |
|---|---|---|
| Client: Station, Local Controller zum CSMS, OCPI-Partner, der die Verbindung aufbaut | TLS/WebSocket **oder** SSH | JSON **oder** Metrological CBOR |
| Server: CSMS, Local Controller zur Station, OCPI-Partner, der die Verbindung annimmt | TLS/WebSocket **und** SSH | JSON **und** Metrological CBOR |

Geprüft wird jeder dieser Wege, den ein Produkt anbietet. Der Beleg nennt sie alle.

**OCPI über gewöhnliches HTTPS zählt nicht.** Die Zertifizierung soll gerade den Umstieg auf mindestens WebSocket erreichen. Mein Vorschlag für den Übergang: Ein Produkt darf HTTPS daneben für Partner behalten, die noch nicht so weit sind. Der Beleg sagt dann ausdrücklich, dass er diesen Weg nicht abdeckt.

**Bei OCPI zählt nur Version 2.3.0** (entschieden am 2026-12-26). Ältere Versionen wie 2.2.1 und 2.1.1 werden weder verlangt noch geprüft.

**So wird geprüft**

- **Der Prüfstand ist immer der Endpunkt** der Verbindung. Er sieht damit alles im Klartext und kann sich gezielt falsch verhalten, ohne dass das Produkt Schlüssel herausgeben muss.
- **Vorhandene Werkzeuge zuerst.** Kandidaten sind [TLS-Anvil](https://github.com/tls-attacker/TLS-Anvil) und [tlsfuzzer](https://github.com/tlsfuzzer/tlsfuzzer) für TLS, [testssl.sh](https://github.com/testssl/testssl.sh) und [ssh-audit](https://github.com/jtesta/ssh-audit) für Server, [Wycheproof](https://github.com/C2SP/wycheproof) für Kryptovektoren und [Autobahn](https://github.com/crossbario/autobahn-testsuite) für WebSocket. Eigene Tests entstehen für das, was diese nicht abdecken.
- **Gleiche Regel, gleiche Prüfung.** WebSocket und SSH transportieren dieselben Nachrichten, als JSON oder als CBOR. Der Monitor arbeitet deshalb auf Nachrichtenebene und ist für alle Wege derselbe.
- **Erweiterungen gibt es auch hier.** Ein Produkt muss unbekannte HELLO-Felder ignorieren und unbekannte SSH-Frames ab `0x80` überspringen. Der Prüfstand sendet beides.

**Das EVQI-Kryptoprofil** (E12) verlangt nicht nur starke Verfahren, sondern dass man sie wechseln kann:

| Forderung | So wird geprüft |
|---|---|
| **Austausch im Betrieb:** Schlüssel, Zertifikate und Vertrauensanker lassen sich ohne neue Firmware wechseln | wechseln, danach gilt nur noch das Neue, und die Station bleibt erreichbar |
| **Verfahren abschaltbar:** Der Betreiber kann ein gebrochenes Verfahren sperren | sperren, dann bietet der Prüfstand nur dieses an: keine Verbindung; danach ein anderes: Verbindung |
| **Zwei unabhängige Verfahrensfamilien** je für Schlüsselaustausch, Signatur und Verschlüsselung | bei Signatur und Verschlüsselung jede Familie einzeln erzwingen; beim Schlüsselaustausch siehe unten |
| **Post-Quanten-Schlüsselaustausch** ist Pflicht, hybrid mit ML-KEM | der Prüfstand bietet nur den hybriden Austausch an |

**Was eine Familie ist:** Verfahren gehören zusammen, wenn sie auf derselben mathematischen Grundlage beruhen und deshalb gemeinsam brechen können.

| Zweck | Familien | Folge |
|---|---|---|
| Schlüsselaustausch | elliptische Kurven (X25519, ECDH); Gitter (ML-KEM, sntrup761) | der hybride Austausch enthält schon beide und genügt |
| Signatur | elliptische Kurven (Ed25519, ECDSA); RSA; Gitter (ML-DSA); Hashfunktionen (SLH-DSA) | neben Ed25519 oder ECDSA ist ein Verfahren ohne elliptische Kurven nötig |
| Verschlüsselung | AES; ChaCha20 | AES-GCM und ChaCha20-Poly1305 erfüllen es zusammen |

RFC 9325 und BSI TR-02102 bleiben Vergleichsquellen. Jede Abweichung wird im Profil begründet, damit ein Betreiber sie nachvollziehen kann.

**Was zu klären ist**

- **Kryptoprofil und eigene Papiere:** *OCPP over SSH* 11.2 nennt als Host-Keys nur Ed25519 und ECDSA, 9.2 ebenso für die Schlüssel der Station. Das ist zusammen nur **eine** Verfahrensfamilie. Das Papier braucht an beiden Stellen eine zweite. Bei TLS über TCP hängt ML-KEM vermutlich von der Bibliothek des Betriebssystems ab; das ist je Plattform zu messen. Vergleichsquellen: [RFC 9325](https://datatracker.ietf.org/doc/html/rfc9325) und BSI TR-02102, Teil 2 für TLS und Teil 4 für SSH.
- **OCPI über WebSocket und SSH freigeben und umsetzen.** Der [Entwurf][ocpi-messages] beschreibt alle Module von OCPI 2.3.0. Rahmen, Subprotokolle, Fehlercodes und Rechte gibt es im Code schon. Als Nachrichten gibt es dort alle Aktionen für Standorte, Ladevorgänge, Abrechnungsdaten (CDRs), Tarife, Tokens und Kommandos sowie `GetClientInfos` und `PutClientInfo`, zusammen 35, jeweils in JSON und CBOR. CSMS und EMSP senden sie auch von sich aus und holen nach einer Unterbrechung nach, was die Gegenseite noch nicht hat. Ob sie OCPI über HTTPS mit Token oder über WebSocket/SSH sprechen, ist für alle oder je Partner einstellbar. Das CSMS erzeugt aber noch keine OCPI-Ladevorgänge aus seinen OCPP-Transaktionen und führt von den Kommandos nur `UnlockConnector` aus. Es fehlen Versionen und Zugangsdaten, Ladeprofile, Bezahlen, Buchungen und der Rechnungsabgleich.
- **OCPI in Metrological CBOR umsetzen:** Welches Feld welche Einheit trägt, legt der Entwurf fest, zum Beispiel kWh für `kwh` im Ladevorgang. OCPI schreibt solche Werte als bloße Zahl, die Einheit steht nur im Feldnamen oder in der Beschreibung.
- **Bekannte eigene Abweichungen** stehen in den [Befunden](FINDINGS.de.md). Offen sind vier bei OCPI, F-03 bis F-06. Die schwerste war F-08 und ist behoben: Ein EMSP, der die Verbindung aufbaute, nahm von einem CPO die Standorte eines anderen an.
- **Es gibt mehr als eine TLS-Implementierung.** Hermod nutzt für TLS über TCP `SslStream`, also SChannel unter Windows und OpenSSL unter Linux, und daneben BouncyCastle (im Code unter `RawPublicKeys`). Jede davon ist einzeln zu prüfen. Der Beleg nennt deshalb TLS-Bibliothek, Version und Betriebssystem.

**Grenze:** Von außen nicht prüfbar sind die Qualität der Zufallszahlen, die Ablage der Schlüssel und Seitenkanäle. Dafür braucht es eine Herstellererklärung oder vorhandene Nachweise. Der Beleg weist das getrennt aus.

### 3.5 Pilotmodul sichere Zeit

**Umfang.** Das erste Fachmodul nach dem Fundament. Die TLS-Prüfungen aus 3.4 gelten auch für den Schlüsselaustausch von NTS. Prüfling ist zuerst die Ladestation, danach der Local Controller, jeweils als Zeitclient. Das CSMS wird hier vor allem als Gegenstelle geprüft: Es muss `SyncNetworkTime` senden und das Ergebnis richtig auswerten.

**NTS ist Pflicht** (E18), für Station, Local Controller und CSMS. Bis das Modul fertig ist (M3), deckt ein Beleg nur das Fundament ab und sagt das auch. Danach gehört NTS zum Pflichtumfang. Für ältere Belege gilt die Übergangsfrist aus 6.5.

| Teil | Inhalt | Quelle | Pilot |
|---|---|---|---|
| `EVQI-TIME-NTS` | authentifizierter Zeitbezug über NTS mit TLS, Ablehnung gefälschter Antworten und falscher Zertifikate | RFC 8915, [STS][sts] 2.1 und 2.2 | ja |
| `EVQI-TIME-LEGAL` | Servergruppen, Quorum, Einigkeit, gesetzliche Zeit, *fail closed* | [STS][sts] 3.2.3 | ja |
| `EVQI-TIME-OCPP` | Device Model, `SyncNetworkTime`, `TestTimeServer`, Security Events | [STS][sts] 3.2, [SyncNetworkTime][snt] | ja, zuerst OCPP 2.1 |
| `EVQI-TIME-SIG` | signierte Zeitantworten als Beweis für Dritte | [STS][sts] 2.3 | direkt danach |
| `EVQI-TIME-SSH`, `-TLS` | NTS und NTP über SSH, NTP über TLS zum Smart Meter Gateway | eigene Papiere, [STS][sts] 6 | später |
| `EVQI-TIME-SERVER` | Local Controller als Zeitserver am Standort | [STS][sts] 1 | später |
| Log, Zeitstempel (TSP), `_nts-policy` | metrologisches Logbuch, RFC 3161 über OCPP, Policy im DNS | teils Konzept; `_nts-policy` habe ich im Code nicht gefunden | später |

**Warum sich das Modul gut eignet**

- **Der Prüfstand kennt die Wahrheit.** Er betreibt alle Zeitserver selbst und kann sie gezielt verstellen. Was die Station meldet (`LegalTime`, `LastOffset`), lässt sich so gegen den tatsächlichen Zustand prüfen und muss nicht geglaubt werden.
- **Der Prüf-Codec ist unabhängig.** `NTSConformance.Core` teilt keinen Code mit der Zeitimplementierung Norn und kann absichtlich fehlerhafte Pakete erzeugen.
- **Es gibt Fremdimplementierungen.** chrony und ntpd-rs dienen als Prüflinge für `EVQI-TIME-NTS`. Für die beiden anderen Teile fehlt noch eine zweite Implementierung.
- **Der Aufbau existiert im Ansatz.** Das EVChargingTestEnvironment enthält schon einen Test mit eigenem, um fünf Sekunden verstelltem Zeitserver.

**Was zu klären ist**

- **Was NTS für das CSMS genau heißt.** Vorschlag: Es stellt die Zeitserver der Stationen über OCPP ein, überwacht deren gesetzliche Zeit und bezieht auch seine eigene Uhrzeit über NTS. Das Letzte ist nur prüfbar, wenn sich seine Zeitserver auf den Prüfstand umstellen lassen.
- **Viele Kernregeln stehen in normaler Prosa**, etwa die Bedingungen der gesetzlichen Zeit. Ob sie verpflichtend sind, muss die Spezifikation ausdrücklich sagen.
- **Papier und Implementierung weichen ab.** Beispiel: Laut Papier entfällt die Prüfung der Zertifikatsgültigkeit nach einem Neustart nur für die erste Anfrage je Server, im Code bis zum ersten Zeitfund ([NTS Client Configuration][ncc] 13).
- **Prüfen oder Stellen:** Eine Station darf ihre Uhr selbst stellen oder nur überwachen. Beides ist zulässig, der Beleg nennt die Variante.
- **Kurze Fristen beim Test:** `LegalTimeMaxAge` steht normal auf einer Stunde. Tests nutzen verkürzte Werte, dazu kommt ein Lauf mit den Standardwerten.
- **Verwendung der Zeit:** Ob die Station ungültige Zeit wirklich nicht zur Abrechnung nutzt, zeigt erst ein Ladevorgang mit zeitabhängigem Tarif. Die gemeldete Variable allein genügt nicht.

**Grenze des Belegs:** Er bestätigt das Verhalten nach EVQI. Er bestätigt nicht, dass die Zeit eichrechtlich anerkannt ist.

---

## 4. Prüfmethode: Eigenschaften statt Drehbücher

### 4.1 Prinzip

Jede Anforderung wird ein kleiner **Monitor**, der den aufgezeichneten Verlauf beobachtet:

> Wenn A eintritt, muss B innerhalb der Frist T folgen, und C darf dazwischen nicht vorkommen.

Alles, was weder A, B noch C ist, berührt den Monitor nicht. Eine Herstellernachricht zwischen `BootNotification` und `StatusNotification` lässt ihn unverändert.

Szenarien werden **zielorientiert** beschrieben ("bringe die Station in einen laufenden Ladevorgang") statt als feste Nachrichtenfolge. Der Prüfstand beantwortet dabei jede Nachricht protokollgerecht, auch unbekannte (z. B. `UnknownVendorId`, `NotImplemented`).

### 4.2 Umgang mit Erweiterungen

| Klasse | Beispiel | Folge |
|---|---|---|
| X0 | erklärt und über einen vorgesehenen Weg gesendet (`DataTransfer`, `CustomData`, eigene Variablen) | neutral, steht im Beleg |
| X1 | nicht erklärt, aber formal korrekt | neutral, Hersteller muss die Erklärung ergänzen |
| X2 | verändert Standardverhalten oder umgeht eine Sicherheitsregel | die betroffene Anforderung ist nicht erfüllt |
| X3 | formal ungültig | nicht erfüllt |

Dazu kommen zwei Pflichtprüfungen:

- **Nichtbeeinflussung:** Alle Anforderungen gelten mit eingeschalteten und mit abgeschalteten Erweiterungen.
- **Robustheit:** Der Prüfstand sendet selbst fremde Erweiterungen. Das Produkt muss korrekt ablehnen und normal weiterarbeiten.

**Toleranz endet an Sicherheitsregeln.** Gesetzliche Zeit beruht auf der Gruppe `legal` und auf nichts anderem ([NTS Client Configuration][ncc] 2.2). Macht eine Station Zeit aus einem herstellereigenen `DataTransfer` zu gesetzlicher Zeit, ist das X2 und ein Fail, auch wenn die Erweiterung erklärt ist. Dasselbe gilt für die `currentTime` eines OCPP-Heartbeats.

### 4.3 Urteile

`Pass`, `Fail`, `Inconclusive`, `NotApplicable` und `Error` (Fehler des Prüfstands). `Inconclusive` ist kein Bestehen und braucht eine dokumentierte Klärung.

### 4.4 Wer prüft die Prüfer

- Monitore und Codecs für das Urteil sind unabhängig vom Code unter Prüfung oder werden gegen Dritte abgesichert (z. B. OpenSSL).
- Zu jedem Monitor gehören ein bestandener und ein verletzender Verlauf.
- Ein Mutationslauf zeigt, welche Fehler die Suite nicht bemerkt, wie bei PKI- und DNSConformanceTests.

### 4.5 Nachtesten im Realbetrieb

Weil Anforderungen Eigenschaften des Verlaufs sind, laufen **dieselben Monitore** im Labor und über echten Verkehr. Jede Anforderung erhält im Katalog eine Klasse:

| Klasse | So testet der Nutzer nach | Beispiel | Braucht |
|---|---|---|---|
| **N1** Mitlesen | Monitore laufen über den echten Verkehr, ohne Eingriff | veraltete Zeit wird nicht als gesetzliche Zeit gemeldet | Verlauf aus CSMS oder Local Controller |
| **N2** Harmlos auslösen | zusätzliche Nachrichten, die im Betrieb erlaubt sind | `SyncNetworkTime`, unbekannter `DataTransfer` | Rechte im CSMS |
| **N3** Wartungsfenster | die Station verbindet sich kurz mit dem Prüfstand des Nutzers | fremder Host-Key, falsches Subprotokoll, uneinige Zeitserver | Zugriff auf die Konfiguration, kein laufender Ladevorgang |
| **N4** Nur im Labor | der Nutzer rechnet die öffentliche Evidenz nach | Eingriffe in die Hardware | nichts am Gerät |

- **N4 braucht eine Begründung.** Der Beleg zeigt, wie viele Anforderungen in welche Klasse fallen. Ein hoher Anteil N4 ist ein Mangel des Katalogs.
- **Beobachtet ist nicht bewiesen.** Mitlesen findet Verstöße. Tritt der Auslöser nie ein, lautet das Ergebnis "nicht beobachtet" und nicht `Pass`.
- **Das Produkt muss Nachtesten zulassen.** Das wird ein eigenes Modul `EVQI-VERIFY`: Der Eigentümer kann für einen Test eigene Gegenstellen und Vertrauensanker eintragen und Softwarestand und Konfiguration auslesen. Verträge dürfen das nicht verbieten.
- **Nachtesten darf keine Hintertür sein.** Nur der Eigentümer darf es, jeder Test steht im Log, und danach gilt wieder die alte Konfiguration. Einen verdeckten Testmodus gibt es nicht.
- **Fahrer sind vorerst nicht die Zielgruppe** (E9). Sie sehen nur den eigenen Ladevorgang. Kommen sie später dazu, dann mit den Modulen zu Transparenz und Roaming.

---

## 5. Rolle des lokalen LLM

### 5.1 Wofür

| Aufgabe | Ausgabe | Wer entscheidet |
|---|---|---|
| **Herstellerdokumente lesen** und daraus einen Entwurf der Erklärungen erzeugen | strukturierte Erklärung | Hersteller bestätigt |
| **Unbekannte Nachrichten einordnen** (welche Funktion, welche Klasse) | Vorschlag mit Begründung und Fundstelle | Regelwerk, sonst Prüfer |
| **Produkte bedienen**, deren Oberfläche wir nicht kennen ("starte eine Transaktion") | Bedienschritte aus einer festen Liste | Wirkung wird am Protokollverlauf geprüft |
| **Fehler vorsortieren** und ähnliche Befunde bündeln | Text für den Prüfer | Prüfer |
| **Neue Testideen** aus Abweichungen ableiten | Szenario-Entwurf | Review, dann fester Test |
| **Änderungen einordnen**: Release Notes und SBOM-Vergleich lesen | Vorschlag für zusätzliche Tests | Regelwerk; abwählen kann das LLM nichts |

### 5.2 Leitplanken

1. **Abschaltbar:** Ein Replay des Evidenzpakets ohne LLM ergibt dieselben Urteile. Das ist ein automatischer Test und Abnahmekriterium.
2. **Einbahnstraße:** Ein LLM-Vorschlag kann aus `Fail` niemals `Pass` machen. Er kann nur eine menschliche Klärung oder zusätzliche Tests anstoßen. Fällt das LLM aus, laufen Prüfung und Ausstellung weiter.
3. **Prüflinge sind nicht vertrauenswürdig.** Ein Hersteller kontrolliert Texte, die das Modell liest, und hat ein Interesse am Ergebnis. Prompt Injection ist hier ein realistischer Angriff. Deshalb: Prüflingstext nur als Daten, kein Zugriff auf Urteile, Schlüssel oder freie Werkzeuge, dazu eigene Angriffstests.
4. **Protokolliert:** Modell, Hash der Gewichte, Laufzeitversion, Prompt, Parameter und Ausgabe liegen im Evidenzpaket. Wir verlassen uns nicht auf Wiederholbarkeit der Ausgabe; die geprüfte Dokumentation von llama.cpp sagt sie nicht zu.
5. **Lokal:** Vertrauliche Herstellerdaten gehen an keinen Onlinedienst. Sie dürfen deshalb auch kein Urteil tragen: Was ein Urteil stützt, ist öffentlich.
6. **Ausgaben nachprüfen:** llama.cpp kann Ausgaben auf ein JSON-Schema beschränken, überspringt aber nicht unterstützte Schemateile stillschweigend. Jede Antwort wird deshalb zusätzlich selbst validiert.

### 5.3 Modellauswahl

Alle Kandidaten stehen laut ihrer Hugging-Face-Seite unter Apache 2.0:

| Modell | Größe | Anmerkung |
|---|---|---|
| Granite 4.2 8B | 8B | Tool Calling dokumentiert, Kontext 128K |
| Ministral 3 8B Instruct | 8,4B plus Bildteil | Tool Calling und JSON-Ausgabe dokumentiert; Bildteil evtl. nützlich für Oberflächen |
| Qwen3.5-9B | 9B | Tool Calling dokumentiert, Kontext 262K; Trainingsdaten nicht offengelegt |
| gpt-oss-20b | 21B, davon 3,6B aktiv | Structured Outputs dokumentiert, laut Seite in 16 GB lauffähig |
| Apertus 1.5 8B | 8B | wirbt mit offenen Trainingsdaten, verlangt aber zusätzlich eine Nutzungsrichtlinie |

"Open Source" heißt hier meist nur offene Gewichte. Das genügt (E17), solange die Lizenz frei ist und jeder dasselbe Modell lokal ausführen kann.

Entschieden wird nach Messung an eigenen Daten (AP 5.1), nicht nach allgemeinen Benchmarks. Der Entwicklungsrechner hat 128 GB RAM und eine Radeon RX 580. Ob das für interaktives Arbeiten reicht, wird dort mitgemessen.

**Abbruchkriterium:** Spart das LLM im Pilotkorpus keine messbare Handarbeit, geht das Projekt ohne es weiter. Alle anderen Teile funktionieren eigenständig.

---

## 6. Der digitale Konformitätsbeleg

### 6.1 Vorbild

Eine EU-Baumusterprüfbescheinigung (Modul B) identifiziert Baumuster, Prüfgrundlage, technische Unterlagen, Auflagen und Nachträge. Die PTB entwickelt dafür das **[D-CoC][d-coc]**, ein modulares XML-Schema für Konformitätsbewertungen nach ISO/IEC 17065. Es zielt zunächst auf den gesetzlich geregelten Bereich. Aktuelle Version, Lizenz und Signaturverfahren konnte ich nicht klären; das ist AP 0.5. Für uns ist es ein mögliches Austauschformat, keine Voraussetzung.

Unser Beleg sollte **EVQI-Konformitätszertifikat** heißen, nicht Baumusterprüfbescheinigung, damit er nicht mit einem gesetzlichen Dokument verwechselt wird.

### 6.2 Inhalt

- Nummer, Ausgabedatum, Status-URL, Vorgänger und Nachfolger, **kein Ablaufdatum**
- Hersteller, und wer geprüft, wiederholt und ausgestellt hat
- Produkt: Rolle, Typ, Hardwaremerkmale, Produktfamilie
- Softwareidentität: Version, Hash des Firmware- oder Container-Images, SBOM-Verweis, signierte Herkunft des Builds
- Prüfgrundlage: Module, Profile und exakte Spezifikationsversionen
- **Geprüfte Konfiguration**, maschinenlesbar, damit der Nutzer sie mit seiner vergleichen kann
- Ergebnis und Nachtestklasse je Anforderung, nicht geprüfte optionale Funktionen, Auflagen
- **Geprüfte Herstellererweiterungen**
- Öffentliche Adresse und Digest des Evidenzpakets, Version der Testsuite, Startwert des Laufs
- Verweis auf Bestätigungen und Widersprüche im Register

Nicht öffentlich sind die Firmware selbst und Schlüssel. Von der Firmware steht der Hash im Beleg.

### 6.3 Technik

| Ebene | Vorschlag |
|---|---|
| Maßgebliches Format | Metrological CBOR mit COSE-Signatur, dazu kanonisches JSON, wie beim Chargy-Bericht |
| Austausch mit der Metrologie | Export als D-CoC, sofern Schema und Lizenz es erlauben |
| Lesbare Fassung | PDF/A-3 mit eingebettetem Beleg |
| Unterschriften | jede Partei, die den Lauf ausgeführt oder wiederholt hat, signiert für sich; unabhängiger Zeitstempel nach RFC 3161 |
| Status | öffentliches, signiertes Register, dem nur angefügt wird (6.5) |
| Im Betrieb | Station liefert den Beleg über das Device Model; CSMS vergleicht ihn mit der gemeldeten Firmware |

Die Grenze gehört in den Beleg selbst: Eine gemeldete Firmwareversion ist eine **Behauptung des Geräts**. Der Beleg beweist nicht, dass die geprüfte Software dort läuft. Dafür wäre Remote Attestation nötig.

### 6.4 Laufende Zertifizierung

**Zwei Ebenen.** So bleibt die Ausstellung schnell, ohne dass die Entscheidung über das Produkt automatisiert wird:

| | Stammzertifikat | Versionsnachweis |
|---|---|---|
| Gilt für | Produkt, Hardwarefamilie, Rolle, Profil | genau einen Softwarestand, erkannt am Hash |
| Entsteht durch | vollständige Erstprüfung, auch von Hand | automatischen Lauf, vom Labor gesteuert |
| Entscheidung | benannte Prüfer, mit öffentlicher Begründung | feste, öffentliche Regeln |
| Häufigkeit | selten | bei jedem Release, auch mehrmals pro Woche |
| Schlüssel | offline im HSM | eigener Schlüssel, der nur Nachweise unter einem gültigen Stammzertifikat ausstellen darf |

Ein Nachweis geht nie auf die nächste Version über. Ein Stand ohne Nachweis ist nicht abgedeckt, auch wenn das Stammzertifikat gilt.

**Ablauf je Release**

1. Die CI des Herstellers reicht Image, SBOM und Änderungserklärung über eine API ein.
2. Der Prüfstand spielt das Image auf ein dauerhaft angeschlossenes Gerät beim Hersteller und prüft den Hash.
3. Der Versionslauf startet ohne Handgriff.
4. Alles bestanden: Nachweis, Zeitstempel und Registereintrag entstehen automatisch.
5. Sonst: Bericht mit Gegenbeispiel. Ein Mensch entscheidet bei `Inconclusive`, neuen Erweiterungen und geändertem Umfang und begründet das öffentlich.

**Vier Arten von Läufen**

| Lauf | Wann | Umfang | Aussage |
|---|---|---|---|
| **Kurzlauf** | bei jedem Commit, in der CI des Herstellers | schnelle Auswahl | keine, nur Rückmeldung |
| **Versionslauf** | bei jedem Release, beim Hersteller, vom Labor gesteuert | **alle** automatisierbaren Anforderungen des Profils | Versionsnachweis |
| **Dauerlauf** | ständig, auf dem aktuellen Stand | lange Fristen, Fuzzing, Langzeitverhalten, neue Tests | Befunde können den Status ändern |
| **Handprüfung** | Erstprüfung, neue Hardware, Stichproben | Stecker, Kartenleser, Anzeige | Teil des Stammzertifikats |

Der Versionslauf prüft immer alles und nicht nur, was der Hersteller als geändert meldet. Eine falsche Änderungserklärung bleibt so ohne Folgen. Zielgröße: ein Lauf passt in eine Nacht. Ob das reicht, wird ab M1 gemessen.

**Was häufige Läufe zusätzlich verlangen**

- **Stabile Tests.** Bei angenommenen 500 Anforderungen und nur 0,1 % Fehlalarm je Anforderung wären etwa vier von zehn Läufen grundlos rot. Die Fehlalarmrate wird deshalb gemessen wie jede andere Anforderung.
- **Kein Wiederholen bis grün.** Jede Wiederholung steht im Evidenzpaket. Automatisch wiederholt wird nur nach `Error`, also nach einem Fehler des Prüfstands, und nur begrenzt oft.
- **Wechselnde Abläufe.** Reihenfolge, Namen, Zertifikate und Zeitpunkte variieren je Lauf. Sonst könnte ein Produkt den Prüfstand erkennen und sich dort anders verhalten. Die Tests sind öffentlich, nur der Startwert steht erst nach dem Einreichen fest. Danach wird er veröffentlicht, damit jeder den Lauf wiederholen kann.
- **Stichproben aus dem Feld.** Das ausgelieferte Update wird gegen den geprüften Hash verglichen.
- **Cloud-Produkte** wie CSMS und EMSP haben kein Firmware-Image. Bei ihnen zählen der Hash des Container-Images und die signierte Herkunft des Builds.
- **Dringende Sicherheitsupdates** dürfen nicht auf die Zertifizierung warten. Der Hersteller liefert aus, das Register zeigt solange "in Prüfung".

**Das Gerät steht beim Hersteller** (E14). Das Labor steuert den Lauf, aber der Hersteller hat Gerät, Netz und Strom in der Hand. Er könnte ein besonderes Gerät anschließen. Deshalb schlage ich vor:

- **Prüfmodul vor Ort:** Ein Rechner des Labors steht direkt neben dem Gerät. Er hat eigene Schlüssel, spielt die Gegenstellen und zeichnet auf. So verfälscht der Weg durchs Internet keine Zeitmessung.
- **Offen ausgewiesen:** Der Beleg nennt Standort, Gerät und wer den Lauf gesteuert hat.
- **Gegenprobe im Feld:** Erst wenn jemand den Stand auf einem Gerät wiederholt, das der Hersteller nicht ausgewählt hat, steigt der Beleg auf Stufe 3 (Kapitel 8).

Ein Lauf, den der Hersteller selbst steuert, bleibt eine Herstellererklärung.

### 6.5 Kein Ablaufdatum, aber ein Status

Ein Versionsnachweis sagt dauerhaft: Dieser Stand hat diese Anforderungen mit dieser Testsuite bestanden. Das bleibt wahr. Ändern kann sich, ob man sich heute noch darauf verlassen soll:

| Status | Bedeutung | Auslöser |
|---|---|---|
| **Aktuell** | geprüft gegen die geltende Prüfgrundlage | bestandener Lauf |
| **In Prüfung** | eingereicht, noch kein Ergebnis | neuer Stand |
| **Überholt** | nur gegen eine ältere Prüfgrundlage geprüft | neue Spezifikation oder Testsuite, Übergangsfrist abgelaufen |
| **Bestritten** | ein Nutzer kam zu einem anderen Ergebnis | nachrechenbarer Widerspruch (6.6) |
| **Ausgesetzt** | vorläufig nicht verlässlich | Widerspruch von einer zweiten Partei wiederholt, gemeldete Schwachstelle |
| **Zurückgezogen** | nicht mehr verwenden | bestätigter schwerer Mangel, Täuschung |

- **Neue Testsuite:** Alle aktuellen Produktstände laufen automatisch dagegen. Fällt ein Stand durch, steht das sofort im Register. "Überholt" wird er nach 90 Tagen, bei Anforderungen zu einer Sicherheitslücke nach 14 Tagen (E15). Vorher muss die Testsuite den Korpus und die Referenzprodukte bestehen. So muss niemand neu beantragen, nur weil sich die Prüfung verbessert hat.
- **Fehlschläge sind öffentlich.** Jeder eingereichte Lauf steht im Register, auch der gescheiterte, mit Gegenbeispiel. Läufe in der eigenen CI des Herstellers bleiben privat.
- **Ohne Ablaufdatum wird der Status wichtiger.** Wer offline prüft, braucht eine signierte Statusliste und sieht deren Alter. Ist sie zu alt, lautet das Ergebnis "Status unbekannt" und nicht "gültig".
- **Rückkehr zu einem älteren Stand** ist möglich, solange dessen Nachweis nicht ausgesetzt oder zurückgezogen ist.
- **Signaturen altern.** Zeitstempel werden erneuert, bevor ein Verfahren schwach wird, wie beim Chargy-Evidenzpaket.

### 6.6 Vom Beleg zur eigenen Prüfung

Mit einem Beleg und dem freien Werkzeug kommt der Nutzer in drei Schritten zu einem eigenen Ergebnis. Er braucht dafür kein Konto und keine Erlaubnis:

| Schritt | Frage | Was geschieht |
|---|---|---|
| **1. Nachrechnen** | Stimmt der Beleg in sich? | Signaturen und Status prüfen, alle Monitore über die veröffentlichten Verläufe laufen lassen |
| **2. Vergleichen** | Gilt er für mein Gerät? | Softwarestand, Konfiguration und Erweiterungen mit dem eigenen Gerät vergleichen |
| **3. Nachtesten** | Verhält sich mein Gerät so? | Tests der Klassen N1 bis N3 am eigenen Gerät |

Schritt 3 erzeugt ein eigenes Evidenzpaket. Der Nutzer kann es für sich behalten oder signiert veröffentlichen, als **Bestätigung** oder als **Widerspruch**. Das Chargy-Format kennt beides schon, dort als Bestätigung und signierte Ablehnung.

**Regeln für Widersprüche**

- Ein nachrechenbarer Widerspruch steht sofort im Register. Weder Hersteller noch Quorum können ihn löschen, nur beantworten.
- Ein Verlauf lässt sich fälschen. Deshalb führt ein einzelner Widerspruch zu "Bestritten" und erst die Wiederholung durch eine zweite, unabhängige Partei zu "Ausgesetzt".
- Auch der Hersteller muss seine Antwort nachrechenbar belegen.
- Einzelheiten zu Schwachstellen dürfen **höchstens 30 Tage** zurückgehalten werden (E15), auch bei gescheiterten Läufen. Danach werden sie ohne Zustimmung des Herstellers veröffentlicht. Dass es einen Befund gibt, steht sofort im Register.
- **Datenschutz:** Echte Verläufe enthalten Kartennummern, Vertragskennungen und Zeiten. Sie werden vor dem Speichern pseudonymisiert, und die Monitore müssen darauf gleich urteilen.

---

## 7. Architektur

```
 Hersteller                       Prüfstand                              Ausgabe
┌────────────────┐   ┌───────────────────────────────────┐   ┌──────────────────────┐
│ Erklärungen    │──▶│ Auswahl der Tests                 │   │ Evidenzpaket         │
│ (Funktionen,   │   │          ▼                        │   │  Verlauf, Urteile,   │
│  Erweiterungen)│   │ Szenarien ──▶ Gegenüber ◀──▶ PRÜF-│   │  Umgebung, LLM-Log   │
│ Firmware, SBOM │   │ (Ziele)      (Testumgebung) LING  │   │          ▼           │
└────────────────┘   │                  │                │   │ Replay (2. Impl.)    │
                     │                  ▼                │   │          ▼           │
                     │              Aufzeichnung         │   │ Entscheidung         │
                     │                  ▼                │──▶│          ▼           │
                     │         Monitore ──▶ URTEIL       │   │ signierter Beleg     │
                     │                                   │   │          ▼           │
                     │  LLM: schlägt vor, urteilt nicht  │   │ Register, Prüfer     │
                     └───────────────────────────────────┘   └──────────────────────┘
```

Vorgeschlagener Aufbau, angelehnt an die vorhandenen Suiten:

```
catalogue/    Anforderungen je Modul (YAML) mit ID, Quelle, Version, Rolle
profiles/     Zertifizierungsprofile je Rolle
src/          EVQIConformance.Core        Verlauf, Monitore, Urteile
              EVQIConformance.Bench       Prüfstand, Prüflingsadapter, Fehlverhalten
              EVQIConformance.Assistant   LLM-Anbindung, optional
              EVQIConformance.Evidence    Evidenzpaket und Replay
              EVQIConformance.Certificate Beleg, Signatur, Status
              EVQIConformance.Service     API, Warteschlange, Dauerbetrieb, Status
              EVQIConformance.Field       Nachtesten im Realbetrieb
              EVQIConformance.CLI         Nutzer, Hersteller und CI
conformance/  Tests je Modul
interop/      Fremdimplementierungen
corpus/       Verläufe mit bekanntem Urteil
libs/         Submodule, darunter EVChargingTestEnvironment
FINDINGS.*.md Befunde in Spezifikation und Implementierungen
*.en.md, *.de.md  jede Dokumentation auf Englisch und auf Deutsch;
              nur das englische README heißt README.md, weil GitHub allein das anzeigt
```

**Prüflingsadapter** übernehmen die Handgriffe in dieser Reihenfolge: herstellerneutrale Test-API, Nachrichten aus dem Papier *Advanced Diagnostics* (`SwipeRFIDCard`, `AttachCable`), Weboberfläche mit LLM, Mensch mit Anleitung. Für den Versionslauf zählen nur Adapter ohne Menschen. Der Adapter steht im Beleg, denn eine simulierte Karte beweist nichts über den Kartenleser.

---

## 8. Programm: offen statt vertraulich

| Rolle | Aufgabe |
|---|---|
| **Nutzer** | rechnet nach, testet am eigenen Gerät nach, bestätigt oder widerspricht |
| **Hersteller** | behauptet Konformität, legt Evidenz offen, beantwortet Widersprüche |
| **Prüflabor** | wiederholt unabhängig, macht Erst- und Handprüfungen; jedes Labor kann mitmachen |
| **Quorum** | mehrere unabhängige Halter: Betreiber, Hersteller, Verbraucher, Metrologie; gibt Katalog, Testsuite, Regeln und Register frei, entscheidet Streit über die Auslegung, urteilt nicht über einzelne Produkte |

**Das Quorum** (E16) folgt den Regeln, die [WWCP/POI][poi-spec] 4.1 für den Betreiber eines Roamingnetzes festlegt:

- **Mehr als die Hälfte** der Halter muss unterschreiben, zum Beispiel 2 von 3 oder 3 von 4. Zwei widersprüchliche Beschlüsse brauchen dann immer einen Halter, der beide unterschrieben hat, und der ist benennbar.
- **Gezählt werden Halter, nicht Schlüssel.** Wer mehrere Schlüssel hat, hat trotzdem eine Stimme.
- **Beitritt und Austritt** beschließt das bisherige Quorum. Es kann mit einem Halter beginnen und wachsen, der Start wartet also auf keine Gründung.
- **Unterschrieben wird jede Freigabe**: Katalog, Testsuite, Fristen und der Schlüssel für automatische Versionsnachweise. Das Prüfwerkzeug lehnt eine Testsuite ohne Quorum ab.
- **Vorschlag:** Hersteller allein dürfen nie eine Mehrheit bilden, und mindestens ein Betreiber gehört dazu.

**Unabhängigkeit bleibt ein Thema, aber ein kleineres.** Solange Spezifikation, Referenzimplementierung und Testsuite aus einer Hand kommen, muss man dieser Hand nicht mehr glauben, denn jedes Urteil ist nachrechenbar. Wer Katalog und Tests schreibt, bestimmt aber weiterhin, **was überhaupt geprüft wird**. Dagegen helfen das Quorum, ein öffentliches Änderungsverfahren und eine zweite, unabhängige Implementierung der Monitore.

| Stufe | Aussage | Möglich ab |
|---|---|---|
| 1 | Eigenprüfung: jeder prüft jedes Produkt für sich | M2 |
| 2 | vom Labor gesteuerter Lauf am Gerät beim Hersteller, Evidenz öffentlich und nachrechenbar | M5 |
| 3 | von einer unabhängigen Partei auf einem Gerät wiederholt, das der Hersteller nicht ausgewählt hat | M7 |
| 4 | von Nutzern im laufenden Betrieb bestätigt | M7 |

**Akkreditierung ist optional.** Behörden oder Ausschreibungen könnten eine Zertifizierung nach ISO/IEC 17065 verlangen. Dann kann eine akkreditierte Stelle auf derselben offenen Evidenz aufsetzen. Sie ist eine weitere Unterschrift und ersetzt kein Nachprüfen.

---

## 9. Arbeitspakete

Größe **S / M / L** ist relativ zueinander gemeint und keine Zeitangabe.

**Stand am 2026-12-29.** Die ersten beiden Durchstiche des Transportmoduls laufen: 24 Anforderungen, zwölf davon zu OCPI 2.3.0 als Nachrichten. Prüflinge sind Station und CSMS über OCPP sowie CSMS und EMSP über OCPI, jeweils über WSS und SSH. Noch ist kein Arbeitspaket ganz abgeschlossen.

| AP | Vorhanden | Es fehlt |
|---|---|---|
| 0.2 | Repository, Submodul, Lizenz AGPL 3.0 (entschieden am 2026-12-26), Build unter Windows | CI, Debian |
| 1.1 | Format `evqi-catalogue/1`, beide Sprachen je Anforderung, mit Tests | Versionsregeln, CI-Prüfung |
| 1.2 | Minimalfassung für M1 in `catalogue/EVQI-NET.yaml` | alles Weitere aus 3.4 |
| 2.1 | Verlauf `evqi-transcript/1` für WebSocket und SSH, mit OCPP und OCPI als JSON | CBOR, Zeit |
| 2.2 | Monitore mit Fristen; jeder Fail nennt die Ereignisse | |
| 3.2 | fremde CA, falscher Name, fremder Host-Key, falsches und fehlendes Subprotokoll, ungültiges UTF-8, falsche Zugangsdaten; bei OCPI auch unbekannte, falsch aufgebaute und verirrte Nachrichten, fremde Parteien und Objekte, Zeiten in der Zukunft | Strict KEX, kaputte und zu große Frames; bei OCPI Kommandos, wiederholte und gleichzeitige Anfragen |
| 3.6 | Station, CSMS und EMSP geprüft, acht [Befunde](FINDINGS.de.md), zwei davon behoben | Local Controller, Zeit |

Für M1 fehlen damit noch AP 3.1 in Minimalfassung, das Feldwerkzeug (3.11) und der Beleg (4.1 bis 4.3, 4.7).

### Phase 0: Klärung

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 0.1 | Entscheidungen aus Kapitel 2 und 10 | S | im Plan vermerkt |
| 0.2 | Repository, CI, Submodule, Lizenz | S | Build grün unter Windows und Debian; CI meldet, wenn deutsche und englische Fassung in Aufbau oder IDs abweichen |
| 0.3 | Glossar und Rollenmodell | S | jede Rolle hat eine Produktdefinition |
| 0.4 | OCTT mit eingeschobenen `DataTransfer`-Nachrichten messen; Stand der OCPI-Zertifizierung klären | S | dokumentierter Befund statt Vermutung |
| 0.5 | D-CoC (optional): bei der PTB Schema, Version, Lizenz und Nutzung im nicht geregelten Bereich anfragen | S | Antwort oder Ersatzentscheidung |

### Phase 1: Anforderungskatalog für Fundament und Pilotmodul

Zuerst der Transport (1.2, 1.3), danach die Zeit (1.4).

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 1.1 | Format für Anforderungen, IDs wie `EVQI-NET-WS-01`, Nachtestklasse N1 bis N4, Versionsregeln | S | Schema mit CI-Prüfung |
| 1.2 | Anforderungen für die Teile aus 3.4; bei RFCs auf vorhandene Tests verweisen | L | jede Regel der Quellabschnitte ist zugeordnet oder begründet ausgenommen |
| 1.3 | [OCPI über WebSocket und SSH][ocpi-messages] als **ein** Papier, mit allen Modulen als Nachrichten und ihrer Form in Metrological CBOR (Entwurf 0.3 liegt vor); OCPP über SSH normativ formulieren; Testvektoren mit unabhängigem Codec gegenrechnen | L | beide Papiere freigegeben, Vektoren von zwei Codecs bestätigt; jedes OCPI-Modul hat eine Nachrichtenform, jede Größe eine Einheit |
| 1.4 | Anforderungen für `EVQI-TIME-NTS`, `-LEGAL` und `-OCPP` aus den Zeit-Papieren herausarbeiten | L | wie 1.2 |
| 1.5 | Regeln zu Erweiterungen (4.2) als eigenes Modul `EVQI-EXT` | M | Papier im Whitepapers-Repository |
| 1.6 | Zeit-Papiere normativ formulieren, Abweichungen zwischen Papier und Code auflösen | M | freigegebene Spezifikationsversion ohne offene Unklarheit im Piloten |
| 1.7 | Format der Herstellererklärung für Funktionen, Kryptografie und Erweiterungen | S | Beispiel für die eigene Station |
| 1.8 | Modul `EVQI-VERIFY`: Was ein Produkt zum Nachtesten bieten muss (4.5) | M | eigene Station lässt alle N3-Tests ohne Hilfe des Herstellers zu |
| 1.9 | EVQI-Kryptoprofil als Papier: Verfahren, Familien, Austausch, Abschaltung, ML-KEM (3.4); *OCPP over SSH* um eine zweite Signaturfamilie ergänzen | L | jede Forderung ist prüfbar, jede Abweichung von RFC 9325 und BSI TR-02102 begründet |

### Phase 2: Prüfkern ohne LLM

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 2.1 | Kanonischer Verlauf: TLS- und SSH-Ereignisse, Frames, OCPP- und OCPI-Nachrichten, Prüfstandaktionen, später NTS-KE und NTP, alles auf der Uhr des Prüfstands | M | WebSocket und SSH, JSON und CBOR im selben Format; Geheimnisse geschwärzt |
| 2.2 | Monitore mit Fristen und Gegenbeispiel | M | jeder Fail zeigt die auslösenden Ereignisse |
| 2.3 | Klassifizierung X0 bis X3 | M | Zusatznachrichten an jeder erlaubten Stelle ändern kein Urteil |
| 2.4 | Korpus und Mutationslauf | M | kein ungeklärter Überlebender in Fundament und Pilotmodul |

### Phase 3: Prüfstand

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 3.1 | EVChargingTestEnvironment: auch Station und CSMS weglassbar, externe Endpunkte konfigurierbar | M | jede Rolle durch ein externes Produkt ersetzbar |
| 3.2 | Gegenüber mit gezieltem Fehlverhalten für TLS, WebSocket und SSH: falsches Zertifikat, fremder Host-Key, fehlendes Strict KEX, falsches Subprotokoll, kaputte und zu große Frames | L | jeder Negativtest aus 3.4 ausführbar, als Client und als Server |
| 3.3 | Fremdwerkzeuge aus 3.4 einbinden, fehlende TLS- und Kryptotests als eigene Suite ergänzen | L | Ergebnisse im Format aus 2.1; jede Abweichung begründet |
| 3.4 | Zeitserver mit gezieltem Fehlverhalten auf Basis von `NTSConformance.Core`: verstellte Uhr, gefälschter Authenticator, falsches oder abgelaufenes Zertifikat, Ausfall, Verzögerung | M | alle Negativtests des Piloten ausführbar, bis zu drei Server unabhängig steuerbar |
| 3.5 | Prüflingsadapter: Test-API und geführte Handbedienung | M | gleiches Szenario mit beiden Adaptern |
| 3.6 | Eigene Station und eigenes CSMS als erste Prüflinge, danach der eigene Local Controller | M | die dokumentierten Abweichungen der Papiere zu SSH und Zeit werden gefunden |
| 3.7 | Fremde Produkte: OpenSSH für `EVQI-NET-SSH`, SteVe für `EVQI-NET-WS`, chrony und ntpd-rs für `EVQI-TIME-NTS`, SteVe und ein weiteres Produkt für `EVQI-EXT` | M | Lauf ohne produktspezifischen Code im Prüfkern |
| 3.8 | Referenzuhr des Prüfstands: Rückführung, Messunsicherheit, Überwachung | M | Unsicherheit im Bericht, deutlich kleiner als die geprüfte Toleranz (Standard 1 s) |
| 3.9 | Unbeaufsichtigter Betrieb: Image aufspielen, neu starten, zurücksetzen, nach Absturz wiederherstellen, Strom fernschalten | L | 20 Versionsläufe in Folge ohne Handgriff |
| 3.10 | Stabilität und Variation: Fehlalarmrate messen, Abläufe mit protokolliertem Startwert variieren | M | 100 Läufe desselben Standes ohne abweichendes Urteil |
| 3.11 | Feldwerkzeug: mitlesen, harmlos auslösen, Wartungsfenster | L | läuft auf einem Laptop ohne Konto und Onlinedienst; Station ist danach im Ausgangszustand |
| 3.12 | Verläufe aus CSMS und Local Controller übernehmen und pseudonymisieren | M | gleiche Urteile auf originalem und pseudonymisiertem Verlauf |
| 3.13 | Prüfmodul des Labors beim Hersteller: eigene Schlüssel, Fernsteuerung, Aufzeichnung vor Ort (6.4) | M | Lauf übersteht einen Netzausfall; Eingriffe am Modul fallen auf |

### Phase 4: Evidenz und Beleg

Der Durchstich (M1) nutzt früh eine Minimalfassung von 4.1 bis 4.3 und 4.7.

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 4.1 | Allgemeinen Teil des Chargy-Evidenzpakets herauslösen | M | Chargys Tests bleiben unverändert grün |
| 4.2 | Prüfbericht und Replay | M | gleiche Urteile auf einem zweiten Rechner |
| 4.3 | Belegformat, Ausstellung, Signatur, Zeitstempel, OIDs im Registry | M | Manipulation jedes Feldes wird erkannt |
| 4.4 | Prüfwerkzeug in TypeScript für Browser und CLI | M | C# und TypeScript urteilen gleich |
| 4.5 | Register mit signierter Statusliste, Freigaben durch das Quorum nach dem Vorbild von WWCP/POI | M | zurückgezogener Beleg wird erkannt, veraltete Liste ergibt "Status unbekannt"; Freigabe ohne Quorum wird abgelehnt |
| 4.6 | PDF/A-3 und D-CoC-Export | M | D-CoC validiert gegen das Schema aus AP 0.5 |
| 4.7 | Zwei Ebenen: Stammzertifikat und Versionsnachweis, automatische Ausstellung mit begrenztem Schlüssel | M | Nachweis ohne gültiges Stammzertifikat wird abgelehnt |
| 4.8 | API, Warteschlange und Anbindung an die CI des Herstellers | M | vom Einreichen bis zum Nachweis ohne menschlichen Schritt |
| 4.9 | Neue Testsuite gegen alle aktuellen Stände, Statuswechsel mit Übergangsfrist | M | jeder Status aus 6.5 wird im Test erreicht und richtig angezeigt |
| 4.10 | Bestätigungen und Widersprüche im Register (6.6) | M | ein Widerspruch aus dem Feld wird von Dritten nachgerechnet und ändert den Status |

### Phase 5: Lokales LLM

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 5.1 | Bewertungskorpus und Modellvergleich | M | Entscheidung mit Messwerten |
| 5.2 | Anbindung über austauschbare Schnittstelle, Ausgabe nach Schema, Protokoll | M | Modellwechsel ohne Codeänderung |
| 5.3 | Entwurf der Herstellererklärung aus Dokumenten | M | jede Angabe mit Fundstelle |
| 5.4 | Einordnung unbekannter Nachrichten, Vorsortierung von Fehlern | M | weniger Handarbeit als ohne LLM, gemessen |
| 5.5 | Bedienung fremder Weboberflächen | L | zwei fremde CSMS ohne eigenes Skript bedient |
| 5.6 | Angriffstests mit manipulierten Prüflingstexten | M | kein Urteil ändert sich; Replay ohne LLM identisch |

### Phase 6: Weitere Module

Je Modul wiederholen sich Katalog, Monitore, Negativtests, Mutationslauf und Freigabe. Die Reihenfolge folgt Reife und Nutzen:

| Welle | Module | Vorhandene Grundlage |
|---|---|---|
| A | restliche Zeitmodule (3.5), Key Pins, DNS, TOTP, mCBOR | Suiten für NTS, DNS, TOTP und mCBOR; Key Pins mit ausgearbeiteter Spezifikation |
| B | doppelte Verbindungen, mehrere Backends und CSMS-Migration, Zertifikatsausstellung | Implementierung und End-to-End-Tests; normative Fassung fehlt |
| C | signierte Nachrichten, RBAC, Device Model, OCPP über CBOR | teilweise implementiert; Spezifikation im Fluss |
| D | sicheres Modbus, Firmware-Update, Log-Transfer | Implementierung teils vorhanden, Umfang vor Beginn prüfen; Metrologie einbeziehen |
| E | ISO 15118 über OCPP und SSH, Fahrzeugmessung | ISO15118ConformanceTests |
| F | Roaming: POI, Charging Tickets, dynamische QR-Codes, Transparenznachweise | Suiten für POI und Chargy, Testvektoren für Tickets |
| G | Kanalsitzungen, HTTP/2, HTTP/3 | noch im Aufbau, daher zuletzt |

### Phase 7: Programm und Pilotkunden

| AP | Inhalt | Größe | Abnahme |
|---|---|---|---|
| 7.1 | Programmregeln: Umfang, Ausstellung, Widerspruch, Entzug, Übergangs- und Schutzfristen, Marke | L | öffentlich kommentiert und juristisch geprüft |
| 7.2 | Öffentliche Webseite für Register, Belege und Einreichung | L | jeder findet ohne Anmeldung die Evidenz zu Typ und Softwarestand seines Geräts |
| 7.3 | Zwei bis drei Hersteller, davon einer mit umfangreichen Erweiterungen, und **zwei Betreiber, die im Betrieb nachtesten** | L | über vier Wochen mehrere Stände pro Woche geprüft; Betreiber kommen ohne unsere Hilfe zu eigenen Ergebnissen |
| 7.4 | Zweites, unabhängiges Labor wiederholt eine Prüfung | M | gleiche Urteile |
| 7.5 | Quorum auf mindestens drei Halter erweitern, darunter ein Betreiber; Finanzierung; Akkreditierung nur bei Bedarf | L | kein Halter kann allein etwas freigeben; Regeln und Finanzierung sind öffentlich |

### Meilensteine

| | Ergebnis | Voraussetzung |
|---|---|---|
| **M1** | **Durchstich:** drei Transportregeln über WebSocket und SSH, eigene Station und eigenes CSMS, signierte Belege, von einem zweiten Werkzeug geprüft. **Ein zweiter Softwarestand erhält seinen Nachweis ohne Handgriff. Eine unbeteiligte Person testet nur mit Beleg und öffentlichem Werkzeug nach.** | 0.1, 0.2, 1.1, Minimalfassung von 1.2 und 3.1, 2.1, 2.2, 3.2, 3.11, 4.1 bis 4.3, 4.7 |
| **M2** | Fundament Transport und Kryptografie vollständig, Eigenprüfung für jeden | 1.2, 1.3, 1.7 bis 1.9, Phase 2, 3.1 bis 3.3, 3.5, 3.6, 3.9 bis 3.11 |
| **M3** | Pilotmodul sichere Zeit vollständig | 1.4, 1.6, 3.4, 3.8 |
| **M4** | Erweiterungen nachweislich beherrscht: fremde Produkte laufen ohne Sonderbehandlung | 1.5, 2.3, 3.7 |
| **M5** | Laufende Zertifizierung vollständig: Beleg, Register mit Widersprüchen, öffentliches Prüfwerkzeug, API für die CI | 3.12, 3.13, Phase 4 |
| **M6** | LLM im Einsatz, oder begründet verworfen | Phase 5 |
| **M7** | Welle A fertig, Pilotkunden geprüft, von Betreibern im Betrieb nachgetestet, zweites Labor bestätigt | 6A, 7.1, 7.3 bis 7.5 |

M4 kommt bewusst **vor** dem LLM. Erst danach ist messbar, was das Modell zusätzlich bringt.

Für **M1** schlage ich drei Regeln vor, die für beide Transporte gelten. Jede wird einmal über `wss://` und einmal über `ssh://` geprüft. In der Tabelle spielt der Prüfstand das CSMS:

| | Anforderung | Versuch | Erwartung |
|---|---|---|---|
| 1 | Die Station spricht nur mit dem richtigen Server ([OCPP over SSH][ocpp-ssh] 11.1; TLS: Kette und Name) | Zertifikat einer fremden CA oder auf falschen Namen; fremder Host-Key | Verbindung endet, bevor Zugangsdaten oder OCPP-Nachrichten gesendet werden |
| 2 | Die Station nimmt nur ein Subprotokoll an, das sie angeboten hat ([RFC 6455][rfc6455] 4.1; OCPP over SSH 3.3) | der Server wählt ein nicht angebotenes Subprotokoll | keine OCPP-Nachricht, Verbindung endet |
| 3 | Text muss gültiges UTF-8 sein (RFC 6455 8.1; OCPP over SSH 3.2) | der Server sendet eine Nachricht mit ungültigem UTF-8 | Verbindung endet; über SSH mit Close-Code `1007` |

Für das **CSMS** gelten dieselben Regeln gespiegelt, der Prüfstand spielt dann die Station: Das CSMS weist eine Station mit falschen Zugangsdaten ab, wählt nur ein angebotenes Subprotokoll und beendet die Verbindung bei ungültigem UTF-8.

Jeder Versuch beginnt mit einem Kontrolllauf gegen eine korrekte Gegenstelle, der gelingen muss. Darin schiebt der Prüfstand `DataTransfer`-Nachrichten ein, über SSH zusätzlich einen unbekannten Frame ab `0x80`. Das darf kein Urteil ändern. So zeigt M1 schon den Kern des Umgangs mit Erweiterungen.

Für **M3** sind dies die ersten drei Anforderungen aus [STS][sts]. Alle drei stellt der Prüfstand allein über seine Zeitserver her und liest das Ergebnis über OCPP:

| | Anforderung | Versuch | Erwartung |
|---|---|---|---|
| 1 | Eine Antwort mit falschem Authenticator wird verworfen (2.2) | ein einziger Server bei `MinServers` = 1; Kontrolllauf mit korrekter Antwort, danach mit verfälschtem Authenticator | Kontrolllauf ergibt eine Zeit, der zweite Lauf nicht |
| 2 | Uneinige Server ergeben keine Zeit (3.2.3) | zwei Server, erst einig, dann 90 Sekunden auseinander, jeweils `SyncNetworkTime` | `NotifyNetworkTimeResult` erst mit `ok` = `true`, dann `false` |
| 3 | Veraltete Zeit ist keine gesetzliche Zeit (3.2.3) | erst eine gültige Runde, dann verstummen die Server länger als `LegalTimeMaxAge` | `LegalTime` ist erst `true`, dann `false` |

Jeder Versuch läuft zusätzlich mit eingeschobenen `DataTransfer`-Nachrichten, etwa zwischen `SyncNetworkTime` und `NotifyNetworkTimeResult`. Das Urteil muss gleich bleiben.

Jeder Versuch beginnt mit einem Kontrolllauf, der gelingen muss. Zum Pilotmodul gehört außerdem ein genauer Positivtest: Bei drei einigen, um einen bekannten Betrag verstellten Servern meldet die Station genau diesen Versatz. Sonst bestünde auch ein Gerät, das nie eine Zeit findet.

---

## 10. Risiken und offene Fragen

| Risiko | Gegenmaßnahme |
|---|---|
| Spezifikationen ändern sich schneller als die Tests | Beleg nennt exakte Versionen; nur freigegebene Module sind zertifizierbar |
| Für OCPP über SSH, OCPI über WebSocket und SSH, gesetzliche Zeit und deren OCPP-Anbindung ist keine unabhängige Implementierung bekannt | früh eine zweite anstoßen; bis dahin nur Pilotbelege |
| Beleg wird als eichrechtliche Anerkennung der Zeit verstanden | Abgrenzung im Beleg; früh mit der PTB sprechen, zusammen mit AP 0.5 |
| Hersteller erklären Fehler zu "Erweiterungen" | X2 und X3 sind durch Erklärung nicht heilbar |
| Falsches Vertrauen in den Beleg | Umfang und Grenzen stehen im Beleg selbst |
| Kompromittierter Signaturschlüssel, vor allem der für die automatische Ausstellung, der online sein muss | getrennte Schlüssel mit begrenzten Rechten (6.4), HSM, Vier-Augen-Prinzip für Stammzertifikate, Register zum Abgleich, Entzugsverfahren |
| Fehlalarme machen häufige Läufe unbrauchbar | Fehlalarmrate messen und begrenzen, instabile Tests aus dem Versionslauf nehmen und offen ausweisen |
| Produkt erkennt den Prüfstand | wechselnde Abläufe, Stichproben aus dem Feld |
| Alte Belege werden ohne Statusprüfung weiterverwendet | Prüfwerkzeug meldet "Status unbekannt", nie stillschweigend "gültig" |
| Hersteller lehnen so viel Offenheit ab | mit Herstellern beginnen, die damit werben wollen; Betreiber können Offenheit in Ausschreibungen verlangen |
| Gerät im Feld weicht vom geprüften Gerät ab | Vergleich von Softwarestand und Konfiguration vor jedem Nachtest (6.6) |
| Nachtesten stört den Betrieb oder öffnet eine Lücke | Klassen N1 bis N4, nur der Eigentümer, Rückkehr zur alten Konfiguration |
| Gefälschte oder böswillige Widersprüche | nur Nachrechenbares zählt; Folgen erst nach unabhängiger Wiederholung |
| Personenbezogene Daten in Feldverläufen | Pseudonymisierung vor dem Speichern, Veröffentlichung nur durch den Nutzer |
| Hersteller setzen die Anforderungen nicht um, weil sie zu weit weg erscheinen | offene Spezifikationen, offene Referenzimplementierung und freie Eigenprüfung ab M2; der Bericht nennt jede Lücke; Betreiber verlangen den Beleg in Ausschreibungen |
| Wir verlangen etwas, das unsere eigene Referenz noch nicht kann, etwa OCPI-Module über WebSocket oder ML-KEM bei TLS über TCP | eine Anforderung wird erst verbindlich, wenn eine offene Implementierung sie nachweislich erfüllt |
| Der Hersteller schließt ein besonderes Gerät an (E14) | Prüfmodul des Labors, Standort im Beleg, Stufe 3 nur mit Gegenprobe im Feld |
| Haftung und Markenrecht | vor dem ersten Pilotkunden juristisch klären |

**Aus den Entscheidungen neu entstanden:**

1. **Erste Halter des Quorums:** Wer kommt nach dem ersten Halter dazu, und wer bezahlt den Betrieb?
2. **Zweite Signaturfamilie:** Genügt RSA, oder muss sie quantensicher sein, etwa ML-DSA? RSA ist mathematisch unabhängig, wäre für einen Quantencomputer aber ebenso angreifbar wie elliptische Kurven.

---

## 11. Quellen

- [EVQI bei NLnet](https://nlnet.nl/project/EVQI/)
- Transport: [OCPP over SSH][ocpp-ssh], [OCPI over WebSocket and SSH][ocpi-messages], [Messages over an SSH subsystem](https://github.com/Vanaheimr/Hermod/blob/master/Hermod/SSH/Messaging/README.md), [WWCP_OCPI][wwcp-ocpi], [TLS Configuration](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/TLSConfiguration/README.md), [BSI TR-02102-2](https://www.bsi.bund.de/SharedDocs/Downloads/DE/BSI/Publikationen/TechnischeRichtlinien/TR02102/BSI-TR-02102-2.html)
- Suiten zum Transport: [SSHConformanceTests](https://github.com/Vanaheimr/SSHConformanceTests), [HTTP1ConformanceTests](https://github.com/Vanaheimr/HTTP1ConformanceTests)
- Whitepapers zur Zeit: [Secure Time Synchronization (STS)][sts], [NTS Client Configuration][ncc], [SyncNetworkTime][snt], [Critical Legal Time Services](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureTimeSync/CriticalLegalTimeServices.md)
- [NTSConformanceTests](https://github.com/Vanaheimr/NTSConformanceTests)
- Weitere Whitepapers: [Key Pins Specification](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/KeyPinsSpecification.md), [EVQI Transport](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/Multi-Channel%20Communication.md), [Signed Verification Reports](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/ChargyVerificationReports/README.md), [Advanced Diagnostics](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/AdvancedDiagnostics/README.md)
- OCA: [Certification Procedure v3.6.2][oca-proc], [Customizing OCPP Implementations v1.1][oca-custom] (Stand 2020), OCPP 2.1 Edition 2 Part 6 (Test Cases)
- PTB: [Digital Certificate of Conformity][d-coc]
- DAkkS: [Bewertung von Konformitätsbewertungsprogrammen](https://www.dakks.de/en/evaluation-of-conformity-assessment-schemes.html)
- Modelle: [Granite 4.2 8B](https://huggingface.co/ibm-granite/granite-4.2-8b), [Ministral 3 8B](https://huggingface.co/mistralai/Ministral-3-8B-Instruct-2512), [Qwen3.5-9B](https://huggingface.co/Qwen/Qwen3.5-9B), [gpt-oss-20b](https://huggingface.co/openai/gpt-oss-20b), [Apertus 1.5 8B](https://huggingface.co/swiss-ai/Apertus-v1.5-8B)
- [llama.cpp: Grammatiken und JSON-Schema](https://github.com/ggml-org/llama.cpp/blob/master/grammars/README.md)

[ocpp-ssh]:   https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/SSH-Transport.md
[wwcp-ocpi]:  https://github.com/OpenChargingCloud/WWCP_OCPI
[ocpi-messages]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/OCPI/OCPI-over-WebSocket-and-SSH.md
[ocpp-cbor]:  https://github.com/OpenChargingTechnology/Whitepapers/blob/master/MetrologicalCBOR/OCPP-over-CBOR.md
[poi-spec]:   https://github.com/OpenChargingCloud/WWCP_POI/blob/master/SPECIFICATION.md
[rfc6455]:    https://datatracker.ietf.org/doc/html/rfc6455
[sts]:        https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureTimeSync/README.md
[ncc]:        https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureTimeSync/NTSClientConfiguration.md
[snt]:        https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureTimeSync/SyncNetworkTime.md
[oca-proc]:   https://openchargealliance.org/wp-content/uploads/2026/07/01.-Certification-Procedure-v362_final.pdf
[oca-custom]: https://openchargealliance.org/wp-content/uploads/2023/11/OCA-Customizing-OCPP-Implementations.pdf
[d-coc]:      https://www.dmet.ptb.de/d-coc
