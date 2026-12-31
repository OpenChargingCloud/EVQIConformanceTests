# Befunde

> **Sprache / Language:** [English (`FINDINGS.en.md`)](FINDINGS.en.md) | **Deutsch (`FINDINGS.de.md`)**

Was die Tests in Produkten und Spezifikationen gefunden haben. Einen offenen Befund erwarten die Tests, und sie werden rot, sobald er verschwunden ist. Ein behobener bleibt hier stehen; taucht er wieder auf, werden sie ebenfalls rot.

F-01 und F-02 wurden am 2026-12-26 unter Windows gefunden: Ladestation und CSMS aus [EVChargingTestEnvironment](https://github.com/OpenChargingCloud/EVChargingTestEnvironment) `4c3a2ce`, mit Hermod `fd6bc3c1`. F-03 bis F-08 wurden am 2026-12-29 gefunden, ebenfalls unter Windows: CSMS und EMSP aus `cd1ff1a`, mit WWCP_OCPI `d0d3387a` und Hermod `8d3cb9ea`.

| Nr. | Produkt | Anforderung | Stufe | Stand |
|---|---|---|---|---|
| F-01 | Ladestation | `EVQI-NET-OCPP-SSH-05` | should | behoben am 2026-12-26 |
| F-02 | CSMS | `EVQI-NET-OCPP-SSH-05` | should | behoben am 2026-12-26 |
| F-03 | CSMS, EMSP | `EVQI-NET-OCPI-07` | must | behoben am 2026-12-31 |
| F-04 | CSMS, EMSP | `EVQI-NET-OCPI-10` | must | behoben am 2026-12-31 |
| F-05 | CSMS, EMSP | `EVQI-NET-OCPI-01`, `-02` | must | behoben am 2026-12-31 |
| F-06 | CSMS, EMSP | `EVQI-NET-OCPI-02` | must | behoben am 2026-12-31 |
| F-07 | CSMS, EMSP | `EVQI-NET-OCPI-12` | must | behoben am 2026-12-30 |
| F-08 | EMSP | `EVQI-NET-OCPI-09` | must | behoben am 2026-12-30 |

Kein Befund ist offen. Ladestation und CSMS erfüllen über OCPP alle Anforderungen, die hier getestet werden, CSMS und EMSP über OCPI ebenso. Was nicht getestet wird, steht in der [README](README.de.md#grenzen). Zuletzt getestet wurde mit EVChargingTestEnvironment `1c23f67`, unter Windows.

## F-01: Die Station macht nach einem WELCOME ohne Subprotokoll weiter

Die Station bietet `ocpp2.1` und `ocpp2.0.1` an. Antwortet der Server mit einem WELCOME, das kein Subprotokoll nennt, behält die Station die Verbindung und sendet eine `StatusNotification`. Beide Seiten vermuten dann nur, welche OCPP-Version gesprochen wird.

Sie sollte die Verbindung mit CLOSE `1002` beenden ([OCPP over SSH][paper], Abschnitt 3.3). Die Ursache liegt in Hermods `SshMessageClient`: Er prüft den Namen eines Subprotokolls, aber nicht, ob es eines gibt.

## F-02: Das CSMS nimmt ein HELLO ohne Subprotokolle an

Ein Client, der kein Subprotokoll anbietet, bekommt ein WELCOME ohne Subprotokoll. Das CSMS sollte mit REFUSED `unsupported-subprotocol` antworten (derselbe Abschnitt). Die Ursache liegt in Hermods `SshMessageServer`: Er wählt nur dann ein Subprotokoll, wenn welche angeboten wurden.

Beide Abweichungen waren vorher bekannt; das Papier nannte sie in Abschnitt 12.3. Aufgabe des Prüfstands war es, sie ohne diesen Hinweis zu finden.

## Wie beide behoben wurden

Hermods Nachrichtenschicht hat auf beiden Seiten die neue Option `RequireSubprotocol`. Sie ist normalerweise aus, denn ein Subsystem wie `wwcp@open.charging.cloud` braucht kein Subprotokoll. `WWCP_OCPP` schaltet sie für OCPP immer ein. Das ist in Hermod seit `8d3cb9ea` und in WWCP_OCPP seit `65864c181` so.

Der Client sendet jetzt auch CLOSE `1002`, wenn der Server ein nicht angebotenes Subprotokoll wählt. Vorher legte er ohne Angabe eines Grundes auf. Die Anforderung `EVQI-NET-OCPP-SSH-01` war damit schon erfüllt, nun erfährt der Server auch, warum.

## F-03: Eine Aktion mit Versionsangabe ist nicht bekannt

`GetLocations.v2.3.0` und `ocpi.GetLocations.v2.3.0` sind auf einer Verbindung mit `ocpi2.3.0` dasselbe wie `GetLocations` ([OCPI over WebSocket and SSH][ocpi], Abschnitt 5.3). CSMS und EMSP antworten auf beide mit `NotImplemented`. In Abschnitt 12.2 des Papiers steht das schon als nicht gebaut. Es ist gleich, ob der Prüfstand die Verbindung aufbaut oder das Produkt; das Zweite war erst zu sehen, als F-07 behoben war.

## F-04: Objekte aus der Zukunft werden angenommen

Der Prüfstand sendet ein Objekt, dessen `last_updated` 10 Minuten voraus ist. CSMS und EMSP nehmen es an. Sie müssten es mit `FormationViolation` ablehnen (Abschnitt 10.6), denn ein solches Objekt blockiert jede spätere Änderung, bis seine Zeit gekommen ist. In WWCP_OCPI fand sich keine Prüfung dafür. Auch hier ist es gleich, wer die Verbindung aufbaut. Beim CSMS war das erst zu sehen, als F-07 behoben war.

## F-05: OCPI läuft ohne Subprotokoll weiter

- **Als Server** antworten CSMS und EMSP auf ein HELLO ohne Subprotokolle mit einem WELCOME. Sie müssten es mit `unsupported-subprotocol` ablehnen (Abschnitt 3.2). Über einen WebSocket lehnen beide richtig mit `400` ab.
- **Als Clients** behalten beide die Verbindung, wenn der Server kein Subprotokoll bestätigt, über SSH und über einen WebSocket. Sie müssten sie mit `1002` schließen.

Über SSH ist das dasselbe wie F-01 und F-02 bei OCPP. Seitdem hat Hermod die Option `RequireSubprotocol`, aber WWCP_OCPI schaltet sie nicht ein.

## F-06: Über einen WebSocket endet die Verbindung bei fremdem Subprotokoll ohne CLOSE

Wählt der Server ein Subprotokoll, das der Client nicht angeboten hat, beenden CSMS und EMSP die Verbindung sofort, aber ohne CLOSE `1002` (Abschnitt 3.2). Der Server erfährt nicht, warum. Über SSH senden sie es. Die Ursache liegt in Hermods `WebSocketClient`: Er bricht die Verbindung ab.

## Wie F-03 bis F-06 behoben wurden

- **F-03:** WWCP_OCPI liest den Namen einer Aktion jetzt so, wie das Papier es sagt: Namensraum, Aktion und Version. `GetLocations.v2.3.0` und `ocpi.GetLocations.v2.3.0` sind damit `GetLocations`, und was ein Partner darf, wird für `GetLocations` geprüft, egal wie es geschrieben ist. Eine Aktion einer anderen Version wird weiterhin mit `NotImplemented` beantwortet, jetzt aber mit den Versionen, die es gibt.
- **F-04:** WWCP_OCPI lehnt bei OCPI 2.3.0 mit `FormationViolation` ab, was mehr als 5 Minuten in der Zukunft geändert wurde. Das gilt auch für die EVSEs und Stecker in einem Standort und für Änderungen an einem Teil eines Objekts. Was über HTTP kommt, wird darauf nicht geprüft.
- **F-05:** WWCP_OCPI schaltet `RequireSubprotocol` über SSH jetzt ein. Auch Hermods `WebSocketClient` hat diese Option jetzt; sie ist normalerweise aus und für OCPI an.
- **F-06:** Hermods `WebSocketClient` sendet CLOSE `1002`, bevor er auflegt. Das gilt für alle Protokolle, nicht nur für OCPI.

Beim Beheben von F-05 fand sich ein weiterer Fehler, den der Prüfstand nicht sehen kann: Nach einem solchen Ende hätten CSMS und EMSP die Verbindung als verbunden angezeigt. Sie zeigen sie jetzt als abgelehnt an und sagen, warum.

Das ist in Hermod seit `7e82fe28`, in WWCP_OCPI seit `d0cc06a4` und in WWCP_Node seit `8d67f05` so.

## F-07: Wer die Verbindung aufbaut, weiß nicht, wer am anderen Ende ist

Bauen CSMS oder EMSP die Verbindung auf, kann ihnen niemand sagen, welche Partei der Server ist: Ihre Einstellungen lehnen eine Verbindung ab, die das angibt. Das Papier verlangt es in Abschnitt 4.1. Sie wissen also nicht, wer sie fragt, und lehnen mit `SecurityError` ab: das CSMS die Frage nach seinen Standorten, der EMSP die nach seinen Tokens.

Verletzt ist damit `EVQI-NET-OCPI-12`. Weil das Produkt auch richtige Anfragen ablehnt, bleiben für es als Client offen:

- CSMS: `EVQI-NET-OCPI-03`, `-04` und `-06` bis `-11`
- EMSP: `EVQI-NET-OCPI-03`, `-04`, `-06` bis `-08` und `-11`

## F-08: Ein EMSP, der die Verbindung aufbaut, nimmt von einem CPO an, was einem anderen gehört

Der EMSP hat zwei CPOs als Partner und baut die Verbindung zu einem davon auf. Dieser sendet einen Standort des anderen. Der EMSP nimmt ihn an. Er müsste mit `SecurityError` antworten (Abschnitt 4.4): Sonst kann jeder CPO, den er anwählt, die Standorte aller anderen ändern.

Die Ursache ist F-07: Ohne zu wissen, wer am anderen Ende ist, prüft der EMSP nur, ob der Eigentümer einer seiner Partner ist. Baut der CPO die Verbindung auf, lehnt der EMSP richtig ab.

## Wie F-07 und F-08 behoben wurden

Die Einstellungen einer Verbindung über OCPI dürfen jetzt sagen, welche Partei am anderen Ende ist, z. B. `"remoteNodeId": "DE-GEF"`. CSMS und EMSP behandeln dann alles, was darüber kommt, als von dieser Partei und von niemandem sonst. Das ist in WWCP_Node seit `a7cb185`, in WWCP_OCPI seit `0617cc5c`, im CSMS seit `e1075ff` und im EMSP seit `aa9270b` so.

Nennt eine Verbindung keine bekannte Partei, lehnen beide mit `SecurityError` ab, was etwas lesen oder ändern würde. Es gibt zwei Ausnahmen, beide beim EMSP: Hat er nur einen CPO als Partner, hält er das andere Ende für diesen, und er beantwortet weiterhin, ob eine Karte laden darf.

Der Prüfstand gibt jetzt an, wer er ist, wenn er ein Produkt die Verbindung aufbauen lässt, so wie es ein Betreiber täte. Eine Verbindung ohne diese Angabe wird hier nicht getestet.

[ocpi]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/OCPI/OCPI-over-WebSocket-and-SSH.md
[paper]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/SSH-Transport.md
