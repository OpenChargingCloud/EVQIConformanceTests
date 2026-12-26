# Befunde

> **Sprache / Language:** [English (`FINDINGS.en.md`)](FINDINGS.en.md) | **Deutsch (`FINDINGS.de.md`)**

Was die Tests in Produkten und Spezifikationen gefunden haben. Einen offenen Befund erwarten die Tests, und sie werden rot, sobald er verschwunden ist. Ein behobener bleibt hier stehen; taucht er wieder auf, werden sie ebenfalls rot.

Gefunden am 2026-12-26 unter Windows: Ladestation und CSMS aus [EVChargingTestEnvironment](https://github.com/OpenChargingCloud/EVChargingTestEnvironment) `4c3a2ce`, mit Hermod `fd6bc3c1`.

| Nr. | Produkt | Anforderung | Stufe | Stand |
|---|---|---|---|---|
| F-01 | Ladestation | `EVQI-NET-OCPP-SSH-05` | should | behoben am 2026-12-26 |
| F-02 | CSMS | `EVQI-NET-OCPP-SSH-05` | should | behoben am 2026-12-26 |

Alle anderen Anforderungen, die für die beiden Produkte gelten, wurden erfüllt.

## F-01: Die Station macht nach einem WELCOME ohne Subprotokoll weiter

Die Station bietet `ocpp2.1` und `ocpp2.0.1` an. Antwortet der Server mit einem WELCOME, das kein Subprotokoll nennt, behält die Station die Verbindung und sendet eine `StatusNotification`. Beide Seiten vermuten dann nur, welche OCPP-Version gesprochen wird.

Sie sollte die Verbindung mit CLOSE `1002` beenden ([OCPP over SSH][paper], Abschnitt 3.3). Die Ursache liegt in Hermods `SshMessageClient`: Er prüft den Namen eines Subprotokolls, aber nicht, ob es eines gibt.

## F-02: Das CSMS nimmt ein HELLO ohne Subprotokolle an

Ein Client, der kein Subprotokoll anbietet, bekommt ein WELCOME ohne Subprotokoll. Das CSMS sollte mit REFUSED `unsupported-subprotocol` antworten (derselbe Abschnitt). Die Ursache liegt in Hermods `SshMessageServer`: Er wählt nur dann ein Subprotokoll, wenn welche angeboten wurden.

Beide Abweichungen waren vorher bekannt; das Papier nannte sie in Abschnitt 12.3. Aufgabe des Prüfstands war es, sie ohne diesen Hinweis zu finden.

## Wie beide behoben wurden

Hermods Nachrichtenschicht hat auf beiden Seiten die neue Option `RequireSubprotocol`. Sie ist normalerweise aus, denn ein Subsystem wie `wwcp@open.charging.cloud` braucht kein Subprotokoll. `WWCP_OCPP` schaltet sie für OCPP immer ein. Das ist in Hermod seit `8d3cb9ea` und in WWCP_OCPP seit `65864c181` so.

Der Client sendet jetzt auch CLOSE `1002`, wenn der Server ein nicht angebotenes Subprotokoll wählt. Vorher legte er ohne Angabe eines Grundes auf. Die Anforderung `EVQI-NET-OCPP-SSH-01` war damit schon erfüllt, nun erfährt der Server auch, warum.

[paper]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/SSH-Transport.md
