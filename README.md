# EVQI Conformance Tests

> **Language / Sprache:** **English (`README.md`)** | [Deutsch (`README.de.md`)](README.de.md)

Open conformance tests for charging stations, CSMSs and roaming partners. Whoever operates a product can retrace and repeat every test. The goal, the method and the way there are in the [work plan](PLAN.en.md).

**State:** the first slice of the module "transport and cryptography". There is no certificate yet, and no result here is one.

## What is tested today

The bench plays the other side of a connection, over `wss://` and over `ssh://`. It first behaves, then does exactly one thing wrong.

| Product | Transport | What the bench does wrong |
|---|---|---|
| Client, e.g. a station | WSS | certificate of a foreign CA, certificate for another server, subprotocol that was not offered, invalid UTF-8 |
| Client, e.g. a station | SSH | foreign host key, subprotocol that was not offered, no subprotocol, invalid UTF-8 |
| Server, e.g. a CSMS | WSS | wrong password, unknown subprotocol, invalid UTF-8 |
| Server, e.g. a CSMS | SSH | wrong key, unknown subprotocol, no subprotocol, invalid UTF-8 |

The twelve requirements behind it are in [`catalogue/EVQI-NET.yaml`](catalogue/EVQI-NET.yaml), in English and German. The first products under test are the charging station and the CSMS of Open Charging Cloud. What they do not meet is in the [findings](FINDINGS.en.md).

## How a verdict comes about

1. The bench writes everything that happens into a **transcript**: one JSON object per line, with microseconds on the clock of the bench. Passwords are never in it.
2. **Monitors** judge the transcript, and only the transcript. A monitor states a property, such as "after an invalid text, the connection ends within 10 s, and no message comes before that". It is not a script: messages it is not about do not disturb it.
3. Every run starts with a **control**, in which the product has to answer a request. Without a successful control the verdict is *Inconclusive*, never *Pass*.

| Verdict | Meaning |
|---|---|
| Pass | the requirement was put to the test and met |
| Fail | it was violated; the verdict names the events that show it |
| Inconclusive | the run proves nothing either way |
| NotApplicable | the requirement is not about this role, transport or case |
| Error | the bench itself failed |

The bench is tested, too: with clients and servers that are right and have to pass, and with ones that do one thing wrong and have to be found.

## Build and test

You need the .NET 11 SDK.

```powershell
git clone --recurse-submodules https://github.com/OpenChargingCloud/EVQIConformanceTests.git
```

The core has no further prerequisites:

```powershell
dotnet test conformance/EVQIConformance.Core.Tests
```

The transport tests build the station and the CSMS from the submodule. These need the ISO 15118 schemas, which are ISO's and must not be redistributed. See ["Two things that are not in this repository"](https://github.com/OpenChargingCloud/EVChargingTestEnvironment#two-things-that-are-not-in-this-repository). Then:

```powershell
dotnet test conformance/EVQIConformance.Transport.Tests -p:SkipFrontendBuild=true
```

The transcripts are then in `conformance/EVQIConformance.Transport.Tests/bin/Debug/net11.0/transcripts`. Everything runs on `127.0.0.1`; no time server and no name server is asked.

## Limits

- For SSH itself, the bench uses the same library as the first products under test (Hermod). A fault that both ends share does not show here. The WebSocket frames and the message frames over SSH are read by code of its own.
- There is no command line tool for third-party products yet; an adapter for a product is written in C#.
- So far this has only been run on Windows.

## Layout

```
catalogue/    the requirements
src/          EVQIConformance.Core    transcript, monitors, verdicts
              EVQIConformance.Bench   the bench and what it does wrong
conformance/  the tests of both, and of the first products
libs/         EVChargingTestEnvironment, with the products under test
```

## Licence

[GNU Affero General Public License 3.0](LICENSE)
