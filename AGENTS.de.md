# AGENTS.md

> **Sprache / Language:** [English (`AGENTS.md`)](AGENTS.md) | **Deutsch (`AGENTS.de.md`)**

Regeln für KI-Agenten, die in diesem Repository programmieren. Was das Projekt tut, steht in der [README](README.de.md), warum und wie es weitergeht im [Arbeitsplan](PLAN.de.md), und was die Tests gefunden haben in den [Befunden](FINDINGS.de.md). Lies zuerst die README. Kapitel 2 des Plans nennt die schon getroffenen Entscheidungen (E1 bis E18); rolle sie nicht von dir aus neu auf. Maßgeblich ist die englische Fassung.

## Was sich nicht ändern darf

1. **Keine Tests nach Drehbuch.** Eine Anforderung ist eine Eigenschaft des Verlaufs, die ein Monitor prüft. Sie erwartet nie "Nachricht A, dann Nachricht B". Nachrichten, um die es einer Anforderung nicht geht, etwa die eines Herstellers, dürfen ihr Urteil nicht ändern.
2. **Das Urteil fällt deterministischer Code, nie ein LLM.** Ein LLM darf vorschlagen, einordnen und bedienen. Es kann nie ein `Fail` in ein `Pass` verwandeln, und alles muss auch ohne es funktionieren.
3. **Ein Monitor sieht nur den Verlauf.** Was ein Urteil braucht, muss der Prüfstand aufzeichnen. Passwörter und private Schlüssel kommen nie in einen Verlauf.
4. **Kein `Pass` ohne Beweis.** Ohne gelungenen Kontrolllauf lautet das Urteil `Inconclusive`. Ein Fehler des Prüfstands ist ein `Error`, kein `Fail` des Produkts.
5. **Die Anforderung führt, nicht das Produkt.** Schwäche nie eine Anforderung, eine Frist oder einen Monitor ab, weil ein Produkt durchfällt. Das gilt auch für die Produkte der Open Charging Cloud. Fällt ein Produkt durch, ist das ein Befund.
6. **Alles ist nachvollziehbar.** Wer ein Produkt nutzt, muss jeden Test wiederholen können. Nichts an einem Test, einer Anforderung oder einem Befund ist geheim.
7. **Tests werden ständig wiederholt.** Ein neuer Softwarestand wird unter Umständen mehrmals die Woche geprüft. Ein Lauf darf deshalb keinen Handgriff brauchen.

Drei Entscheidungen, die man leicht falsch macht:

- Bei OCPI zählt nur Version 2.3.0. Führe 2.1.1 und 2.2.1 nicht als Lücken auf.
- Gewöhnliches HTTPS mit Token zählt bei OCPI nicht als Transport; WebSocket über TLS und SSH zählen.
- NTS ist Pflicht, auch für das CSMS. Ed25519 und ECDSA zählen als eine Algorithmenfamilie.

## Aufbau

| Pfad | Inhalt |
|---|---|
| `catalogue/EVQI-NET.yaml` | die Anforderungen, auf Englisch und Deutsch |
| `src/EVQIConformance.Core` | Katalog, Verlauf, Monitore, Urteile; hängt nicht von `libs/` ab |
| `src/EVQIConformance.Bench` | der Prüfstand: die andere Seite der Verbindung und ihr Fehlverhalten |
| `conformance/EVQIConformance.Core.Tests` | Tests des Katalogs und der Monitore, mit von Hand geschriebenen Verläufen |
| `conformance/EVQIConformance.Transport.Tests` | Tests des Prüfstands und der ersten Prüflinge |
| `build/CommonSettings.props` | gemeinsame Einstellungen; absichtlich keine `Directory.Build.props` im Wurzelverzeichnis, denn die gälte auch für die Submodule |
| `libs/EVChargingTestEnvironment` | Submodul mit den Prüflingen, das selbst Submodule hat |

## Bauen und testen

Nötig ist das .NET 11 SDK. Warnungen sind Fehler.

```powershell
dotnet test conformance/EVQIConformance.Core.Tests
```

```powershell
dotnet test conformance/EVQIConformance.Transport.Tests -p:SkipFrontendBuild=true
```

- Die Tests des Prüfkerns dauern normalerweise wenige Sekunden und brauchen kein Submodul. Führe sie nach jeder Änderung aus.
- Die Transporttests dauern deutlich unter einer Minute, der erste Build aber länger. Sie brauchen die Submodule und die ISO-15118-Schemas; woher die kommen, steht in der [README](README.de.md#bauen-und-testen). Fehlen die Schemas, sag es dem Nutzer. Lade sie nicht herunter: Die Lizenz der ISO kann nur der Nutzer annehmen.
- Führe beide aus, bevor du eine Änderung fertig nennst. Sag, welche Tests liefen und welche nicht.
- Tests bleiben auf `127.0.0.1`. Frage nie einen öffentlichen Zeitserver oder Nameserver.
- Scheitert ein Test an einem belegten Port, wiederhole ihn, bevor du einen Fehler suchst. Jeder andere Fehlschlag gilt als echt, bis er erklärt ist.

## Eine Anforderung ergänzen

1. **Katalog:** Trage sie in `catalogue/EVQI-NET.yaml` ein, mit neuer ID, Quelle und dem Text in beiden Sprachen. `MUST` und `MUSS`/`DARF` sowie `SHOULD` und `SOLLTE` müssen gleich oft vorkommen. Eine veröffentlichte ID wird nie für etwas anderes wiederverwendet.
2. **Monitor:** Trage die ID in die Tabelle in `TransportMonitors.cs` ein. Nimm einen vorhandenen Monitor, wenn die Eigenschaft dieselbe ist.
3. **Tests des Monitors:** Ergänze Verläufe in `Cases()` in `TransportMonitorTests.cs`, mindestens einen, der besteht, und einen, der durchfällt. Dazu einen mit `Inconclusive`, wo der Lauf vielleicht nichts beweist.
4. **Prüfstand:** Ist ein neues Fehlverhalten nötig, ergänze seinen Fall in `TransportRuns.cs`. Der Prüfstand macht je Fall genau eine Sache falsch, und je Rolle und Transport gehört ein Fall zu genau einer Anforderung.
5. **Tests des Prüfstands:** In `BenchTests.cs` muss ein richtiges Produkt bestehen, und eines, das genau diesen Punkt falsch macht, muss auffallen.
6. **Dokumente:** Aktualisiere die Tabelle und die Zahl der Anforderungen in beiden READMEs.

## Befunde

- Was ein Produkt nicht erfüllt, kommt mit Nummer (`F-03`, ...), Anforderung und den Ständen des Produkts in `FINDINGS.en.md` und `FINDINGS.de.md`.
- Trage dann Rolle und Anforderung in `known` in `OpenChargingCloudTests.cs` ein. Der Test erwartet den Fehlschlag nun und wird rot, sobald er verschwunden ist.
- Ein behobener Befund bleibt im Dokument stehen und wird als behoben gekennzeichnet. Nimm ihn aus `known` heraus.
- Vergewissere dich zuerst, dass der Fehler nicht im Prüfstand liegt. Bei SSH nutzen Prüfstand und erste Prüflinge dieselbe Bibliothek (Hermod); ein Fehler, den beide teilen, fällt nicht auf.

## Das Submodul

- Ändere hier nichts unter `libs/`. Ein Produkt wird in seinem eigenen Repository behoben und dort gepusht, erst danach wird der Verweis angehoben.
- Baue nach dem Anheben alles und führe alle Tests aus. Die Commit-Nachricht nennt den alten und den neuen Stand und was damit gekommen ist.
- Verweise nur auf Commits, die schon gepusht sind; sonst kann niemand sonst das Repository klonen.

## Stil

**C#**

- `String`, `Boolean`, `Int32` statt `string`, `bool`, `int`; Namespaces mit Klammern; `#region`; Parameter beginnen mit einem Großbuchstaben.
- Jede Datei beginnt mit dem AGPL-Kopf. Neue Dateien sind UTF-8 ohne Byte Order Mark; Git speichert LF.
- XML-Kommentare sagen in einfachen Worten, wozu etwas da ist, und nicht, was der Code schon zeigt.
- Testnamen sind Aussagen, z. B. `AClientThatIsWrong_IsFound`.

**Dokumente**

- Jedes Dokument gibt es auf Englisch und Deutsch: `NAME.en.md` und `NAME.de.md`. `README.md` und `AGENTS.md` sind die englischen Fassungen von `README.de.md` und `AGENTS.de.md`, weil Werkzeuge nach diesen Namen suchen.
- Ändere immer beide im selben Commit. Maßgeblich ist der englische Text, und ein Widerspruch ist ein Mangel in beiden.
- Kurze Sätze und einfache Worte. Behaupte nicht mehr, als geprüft wurde, und nenne die Grenzen.

Code, Kommentare und Commit-Nachrichten sind auf Englisch. Mit dem Maintainer sprichst du Deutsch.

## Git

- Committe und pushe nur, wenn du darum gebeten wirst.
- Commits sind signiert. Scheitert das Signieren, sag es; umgehe es nie.
- Die Betreffzeile ist ein einfacher englischer Satz, der sagt, was jetzt anders ist, ohne Präfix wie `feat:`.
- Ein Push geht an alle drei Remotes: `origin`, `git1` und `git2`. Erzwinge ihn nie. Wird einer abgelehnt, sieh dir zuerst an, was dort neu ist.

**Nie committen:**

- die ISO-15118-Schemas, die der ISO gehören und nicht weitergegeben werden dürfen
- OCPP-Dokumente, die nur für Mitglieder der Open Charge Alliance bestimmt sind, etwa die in einem Ordner `specs_localOnly`
- private Schlüssel, Passwörter oder Verläufe aus jemandes Realbetrieb

Befehle, die du dem Maintainer gibst, müssen in Windows PowerShell 5.1 laufen: kein `&&` oder `||`, ein Befehl je Block, und `git -C <Pfad>` statt `cd`.
