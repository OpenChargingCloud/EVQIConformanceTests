# Findings

> **Language / Sprache:** **English (`FINDINGS.en.md`)** | [Deutsch (`FINDINGS.de.md`)](FINDINGS.de.md)

What the tests found in products and specifications. The tests expect an open finding, and turn red when it is gone. A mended one stays here; if it comes back, they turn red as well.

Found on 2026-12-26 under Windows: charging station and CSMS of [EVChargingTestEnvironment](https://github.com/OpenChargingCloud/EVChargingTestEnvironment) `4c3a2ce`, with Hermod `fd6bc3c1`.

| No. | Product | Requirement | Level | State |
|---|---|---|---|---|
| F-01 | Charging station | `EVQI-NET-OCPP-SSH-05` | should | mended on 2026-12-26 |
| F-02 | CSMS | `EVQI-NET-OCPP-SSH-05` | should | mended on 2026-12-26 |

All other requirements that apply to the two products were met.

## F-01: The station goes on after a WELCOME without a subprotocol

The station offers `ocpp2.1` and `ocpp2.0.1`. When the server answers with a WELCOME that names no subprotocol, the station keeps the connection and sends a `StatusNotification`. Both sides then only assume which version of OCPP is spoken.

It should end the connection with CLOSE `1002` ([OCPP over SSH][paper], section 3.3). The cause is in Hermod's `SshMessageClient`: it checks the name of a subprotocol, but not whether there is one.

## F-02: The CSMS welcomes a HELLO without subprotocols

A client that offers no subprotocol gets a WELCOME without one. The CSMS should answer with REFUSED `unsupported-subprotocol` (same section). The cause is in Hermod's `SshMessageServer`: it chooses a subprotocol only where some were offered.

Both deviations were known before; the paper listed them in section 12.3. It was the task of the bench to find them without being told.

## How both were mended

Hermod's message layer has a new option on both sides, `RequireSubprotocol`. It is off by default, as a subsystem such as `wwcp@open.charging.cloud` needs no subprotocol. `WWCP_OCPP` always switches it on for OCPP. This is in Hermod since `8d3cb9ea` and in WWCP_OCPP since `65864c181`.

The client now also sends CLOSE `1002` when the server chooses a subprotocol that was not offered. Before, it hung up without a reason. `EVQI-NET-OCPP-SSH-01` was met by that already; now the server learns why.

[paper]: https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/SSH-Transport.md
