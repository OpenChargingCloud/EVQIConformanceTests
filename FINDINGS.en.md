# Findings

> **Language / Sprache:** **English (`FINDINGS.en.md`)** | [Deutsch (`FINDINGS.de.md`)](FINDINGS.de.md)

What the tests found in products and specifications. The tests expect an open finding, and turn red when it is gone. A mended one stays here; if it comes back, they turn red as well.

F-01 and F-02 were found on 2026-12-26 under Windows: charging station and CSMS of [EVChargingTestEnvironment](https://github.com/OpenChargingCloud/EVChargingTestEnvironment) `4c3a2ce`, with Hermod `fd6bc3c1`. F-03 to F-08 were found on 2026-12-29, also under Windows: CSMS and EMSP of `cd1ff1a`, with WWCP_OCPI `d0d3387a` and Hermod `8d3cb9ea`.

| No. | Product | Requirement | Level | State |
|---|---|---|---|---|
| F-01 | Charging station | `EVQI-NET-OCPP-SSH-05` | should | mended on 2026-12-26 |
| F-02 | CSMS | `EVQI-NET-OCPP-SSH-05` | should | mended on 2026-12-26 |
| F-03 | CSMS, EMSP | `EVQI-NET-OCPI-07` | must | mended on 2026-12-31 |
| F-04 | CSMS, EMSP | `EVQI-NET-OCPI-10` | must | mended on 2026-12-31 |
| F-05 | CSMS, EMSP | `EVQI-NET-OCPI-01`, `-02` | must | mended on 2026-12-31 |
| F-06 | CSMS, EMSP | `EVQI-NET-OCPI-02` | must | mended on 2026-12-31 |
| F-07 | CSMS, EMSP | `EVQI-NET-OCPI-12` | must | mended on 2026-12-30 |
| F-08 | EMSP | `EVQI-NET-OCPI-09` | must | mended on 2026-12-30 |

No finding is open. The station and the CSMS meet all requirements over OCPP that are tested here, and the CSMS and the EMSP all those over OCPI. What is not tested is in the [README](README.md#limits). It was tested last with EVChargingTestEnvironment `1c23f67`, under Windows.

## F-01: The station goes on after a WELCOME without a subprotocol

The station offers `ocpp2.1` and `ocpp2.0.1`. When the server answers with a WELCOME that names no subprotocol, the station keeps the connection and sends a `StatusNotification`. Both sides then only assume which version of OCPP is spoken.

It should end the connection with CLOSE `1002` ([OCPP over SSH][paper], section 3.3). The cause is in Hermod's `SshMessageClient`: it checks the name of a subprotocol, but not whether there is one.

## F-02: The CSMS welcomes a HELLO without subprotocols

A client that offers no subprotocol gets a WELCOME without one. The CSMS should answer with REFUSED `unsupported-subprotocol` (same section). The cause is in Hermod's `SshMessageServer`: it chooses a subprotocol only where some were offered.

Both deviations were known before; the paper listed them in section 12.3. It was the task of the bench to find them without being told.

## How F-01 and F-02 were mended

Hermod's message layer has a new option on both sides, `RequireSubprotocol`. It is off by default, as a subsystem such as `wwcp@open.charging.cloud` needs no subprotocol. `WWCP_OCPP` always switches it on for OCPP. This is in Hermod since `8d3cb9ea` and in WWCP_OCPP since `65864c181`.

The client now also sends CLOSE `1002` when the server chooses a subprotocol that was not offered. Before, it hung up without a reason. `EVQI-NET-OCPP-SSH-01` was met by that already; now the server learns why.

## F-03: An action that names its version is not known

`GetLocations.v2.3.0` and `ocpi.GetLocations.v2.3.0` are `GetLocations` on a connection of `ocpi2.3.0` ([OCPI over WebSocket and SSH][ocpi], section 5.3). CSMS and EMSP answer both with `NotImplemented`. Section 12.2 of the paper already lists this as not built. It is the same whether the bench dials them or they dial the bench; the second could only be seen once F-07 was mended.

## F-04: Objects from the future are taken

The bench sends an object whose `last_updated` is 10 minutes ahead. CSMS and EMSP take it. They should refuse it with `FormationViolation` (section 10.6), as such an object blocks every later change until its time has come. No check for this was found in WWCP_OCPI. Here, too, it does not matter who dials. For the CSMS that could only be seen once F-07 was mended.

## F-05: OCPI goes on without a subprotocol

- **As servers**, CSMS and EMSP answer a HELLO without subprotocols with a WELCOME. They should refuse it with `unsupported-subprotocol` (section 3.2). Over a WebSocket both refuse rightly with `400`.
- **As clients**, both keep the connection when the server agrees on no subprotocol, over SSH and over a WebSocket. They should close it with `1002`.

Over SSH this is what F-01 and F-02 were for OCPP. Hermod has had the option `RequireSubprotocol` since then, but WWCP_OCPI does not switch it on.

## F-06: Over a WebSocket, a foreign subprotocol ends the connection without a CLOSE

When the server chooses a subprotocol that the client did not offer, CSMS and EMSP end the connection at once, but without CLOSE `1002` (section 3.2). The server does not learn why. Over SSH they send it. The cause is in Hermod's `WebSocketClient`: it cancels the connection.

## How F-03 to F-06 were mended

- **F-03:** WWCP_OCPI now reads the name of an action as the paper says: a namespace, the action and a version. `GetLocations.v2.3.0` and `ocpi.GetLocations.v2.3.0` are `GetLocations` then, and what a partner may do is checked for `GetLocations`, however it is written. An action of another version is still answered with `NotImplemented`, now with the versions there are.
- **F-04:** For OCPI 2.3.0, WWCP_OCPI refuses with `FormationViolation` what was changed more than 5 minutes in the future. This also goes for the EVSEs and connectors within a location, and for changes to a part of an object. What comes over HTTP is not checked for this.
- **F-05:** WWCP_OCPI now switches on `RequireSubprotocol` over SSH. Hermod's `WebSocketClient` has this option now as well; it is off by default, and on for OCPI.
- **F-06:** Hermod's `WebSocketClient` sends CLOSE `1002` before it hangs up. This goes for all protocols, not just for OCPI.

While mending F-05, another fault was found that the bench cannot see: after such an end, CSMS and EMSP would have shown the connection as connected. They now show it as refused, and say why.

This is in Hermod since `7e82fe28`, in WWCP_OCPI since `d0cc06a4` and in WWCP_Node since `8d67f05`.

## F-07: Who dials does not know who is at the other end

Where CSMS or EMSP dial, nobody can tell them which party the server is: their settings refuse a connection that names it. The paper asks for this in section 4.1. So they do not know who is asking them, and refuse with `SecurityError`: the CSMS a request for its locations, and the EMSP one for its tokens.

What fails is `EVQI-NET-OCPI-12`. Because the product also refuses requests that are right, these stay undecided for it as a client:

- CSMS: `EVQI-NET-OCPI-03`, `-04` and `-06` to `-11`
- EMSP: `EVQI-NET-OCPI-03`, `-04`, `-06` to `-08` and `-11`

## F-08: An EMSP that dials takes from one CPO what belongs to another

The EMSP has two CPOs as partners, and dials one of them. This one sends a location of the other one. The EMSP takes it. It should answer `SecurityError` (section 4.4): otherwise every CPO it dials can change the locations of all others.

The cause is F-07: without knowing who is at the other end, the EMSP only checks that the owner is one of its partners. Where the CPO dials, it refuses rightly.

## How F-07 and F-08 were mended

The settings of a connection over OCPI may now say which party is at its other end, e.g. `"remoteNodeId": "DE-GEF"`. CSMS and EMSP then treat what comes over it as coming from that party, and nobody else. This is in WWCP_Node since `a7cb185`, in WWCP_OCPI since `0617cc5c`, in the CSMS since `e1075ff` and in the EMSP since `aa9270b`.

Where a connection names no known party, both refuse with `SecurityError` whatever would read or change something. There are two exceptions, both at the EMSP: with only one CPO as a partner, it takes the other end to be that one, and it still answers whether a card may charge.

The bench now names itself when it has a product dial it, as an operator would. A connection without a name is not tested here.

[ocpi]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/OCPI/OCPI-over-WebSocket-and-SSH.md
[paper]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/SSH-Transport.md
