# EVQI Conformance Testing and Certification: Work Plan

> **Language / Sprache:** **English (`PLAN.en.md`)** | [Deutsch (`PLAN.de.md`)](PLAN.de.md)

**Draft 0.13**, 2026-12-26 (implementation started with the transport module; state at the beginning of chapter 9)

State of the sources: Whitepapers `7dcaa66`, EVChargingTestEnvironment `4c3a2ce`, ChargyCore.NET `289ddb0`.

---

## 1. Goal

Our most important customer is the **user of a product**, first of all the operator of charging stations. They should not have to believe that a product is certified. They can **retrace the claim themselves and retest it on their own device in live operation**, with the same open tests as the manufacturer and every laboratory.

A manufacturer submits a product (charging station, Local Controller, CSMS, EMSP, energy meter, ...) and, once it has passed, receives a **digital, signed certificate of conformity**. Third parties can verify it offline, and the test behind it can be repeated. After that, **every new software version** is retested automatically, several times a week if needed.

**The certificate is meant to change something.** It does not confirm today's state of the art, but demands what secure charging needs: for example NTS, a crypto-agile transport and, for OCPI, the move to at least WebSocket. That hardly any product passes today is therefore the starting point. Whoever fails learns exactly what is still missing.

Five properties set the project apart from today's programmes:

1. **Properties are tested, not scripts.** Additional messages are allowed as long as they violate no requirement.
2. **The configuration tested is the one in operation**, that is, with vendor extensions switched on.
3. **The certificate is a machine-readable document** with the scope, the basis of the test, the identity of the software and a reference to a repeatable evidence package.
4. **Certification is a continuous operation, not a one-time test.** Certificates have no expiry date, but always apply only to the software version that was tested.
5. **Nothing about the process is secret.** Requirements, tests, rules and evidence are public. A certificate nobody can check is only a claim.

Non-goals: replacing OCPP or OCPI certification, type examination under legal metrology, or conformity assessment under the CRA. Accreditation is possible, but not a prerequisite (chapter 8).

---

## 2. The most important decisions up front

| No. | Proposal | Why |
|---|---|---|
| E1 | **The LLM never gives a verdict.** It suggests, classifies and operates. Deterministic code decides pass or fail. | A certificate must be reproducible and open to challenge years later (chapter 5). |
| E2 | **The test method solves the problem of messages in between first**, not the LLM. | Requirements written as properties of the message trace ignore anything unrelated by themselves (chapter 4). |
| E3 | **A thin end-to-end slice first**: few requirements, but the whole chain up to the verified certificate. | The risks lie at the interfaces, not in the number of tests. |
| E4 | **Order: transport and cryptography first, then secure time** (decided on 2026-12-25). | Everything else runs over TLS, WebSocket or SSH, including the key exchange of NTS. Secure time is then the first domain module (3.4 and 3.5). |
| E5 | **The reference implementation is a product under test, not the yardstick.** | Otherwise the code confirms itself. |
| E6 | **Trust comes from checking, not from an authority.** Whoever tests, repeats or objects signs under their own name. | The user sees who confirmed what and can repeat it themselves (6.6 and chapter 8). |
| E7 | **Continuous instead of one-time** (decided on 2026-12-25). A run for a new software version needs no manual step. Certificates do not expire but have a status. | Software changes all the time. A certificate for a version nobody operates any more is of no use (6.4). |
| E8 | **Open and retestable** (decided on 2026-12-25). Every requirement says how a user retests it on their own device. | Certification happens in the laboratory, but the product is needed in operation. Only there does it show whether the claim is true (4.5). |
| E9 | **Operators first** (decided on 2026-12-25). Drivers may be added later. | Operators have access to device, configuration and traffic and can therefore retest the most themselves (4.5). |
| E10 | **Station and CSMS are the first products under test together** (decided on 2026-12-25), followed by the Local Controller. | Operators have both ends of the connection. This makes the first end-to-end slice larger. |
| E11 | **Transports and encodings are of equal value** (decided on 2026-12-25). A client needs TLS/WebSocket or SSH, and JSON or Metrological CBOR, at least one of each. A server must support all of them. Ordinary HTTPS does not count for OCPI. | Every certified station thus fits every certified CSMS (3.4). |
| E12 | **A crypto-agile EVQI crypto profile of our own** (decided on 2026-12-25). In it, Ed25519 and ECDSA count as **one** family of algorithms. | Most external profiles are not really crypto-agile (3.4). |
| E13 | **The English text is authoritative** (decided on 2026-12-25). | As with the white papers. A contradiction between the versions still counts as a defect and is fixed in both. |
| E14 | **The device under test is located at the manufacturer**, the laboratory controls it remotely (decided on 2026-12-25). | This is feasible for large stations as well. Credibility pays the price, so retesting in the field matters all the more (6.4). |
| E15 | **Failures are public at once** (decided on 2026-12-25). Transition period 90 days, 14 for vulnerabilities. Protection period for details 30 days at most. | The operator learns about it at the same time as everybody else (6.5 and 6.6). |
| E16 | **The body behind it is a quorum of several holders**, as in the WWCP roaming networks (decided on 2026-12-25). | No single company decides about catalogue, test suite and register (chapter 8). |
| E17 | **Open weights are enough for the LLM** (decided on 2026-12-25). | It gives no verdict, so no result depends on its training data (chapter 5). |
| E18 | **The requirements follow the goal, not what products can do today** (decided on 2026-12-25). NTS is mandatory, for the CSMS as well. | Manufacturers are meant to implement what is missing. A requirement everybody already meets changes nothing (chapter 1). |

---

## 3. Starting point

### 3.1 How OCPP does it today

From the documents of the Open Charge Alliance (OCA):

- **Extensions are left out.** For OCPP 2.0.1, a station is tested against a simulated CSMS that switches off all reported extensions. For OCPP 1.6, the simulated counterpart has no extensions ([Customizing OCPP Implementations][oca-custom], 1.5.2 and 2.3.2). The certificate therefore says nothing about the behaviour with extensions.
- **The test cases are sequences.** OCPP 2.1 Part 6 requires messages to be sent as described in the scenario. Exceptions to the order are listed at individual test cases or in the general rules. I did not find a general rule for unexpected additional messages there. This fits the experience that extensions break tests; how the test tool OCTT behaves exactly remains to be measured (WP 0.4).
- **Manual work is mainly needed for the first test:** plugging in, authorizing, rebooting. For products already certified, there is automated retesting of new firmware over an API ([Certification Procedure v3.6.2][oca-proc], section on re-certification).
- **Every new firmware loses the certificate** until it has been tested again (ibid., chapter 9). Automated retesting exists for frequent versions, which there means a few per year. Our goal is several per week.
- **The details stay confidential.** Detailed test logs go to the manufacturer, and manufacturer and laboratory sign a mutual NDA. The list of certificates is public (ibid., chapters 7, 8 and 10). An operator can thus check that a certificate exists, but not what happened in the test.

For OCPI, I found no published certification programme of the EVRoaming Foundation, only hints that one is in progress. If you know of a running programme, it belongs in WP 0.4.

### 3.2 What we already have

| Building block | Available | Gap for certification |
|---|---|---|
| **EVChargingTestEnvironment** | vehicle, station, Local Controller, CSMS, EMSP and grid operator in one process, with a PKI and deliberately broken V2G certificates; hop-by-hop and end-to-end tests | Station and CSMS cannot be left out, the other roles can. A place for third-party products and deliberate misbehaviour are missing. |
| **Individual conformance suites** (ISO 15118, OCPP, NTS, DNS, PKI, SSH, mCBOR, TOTP, POI, Chargy, ...) | test cores, vectors, interop with third-party implementations, `FINDINGS.md`, mutation tests | They test libraries, not submitted products. There is no common result format. |
| **Chargy evidence package** (`.vep`, `.vepl`) in ChargyCore.NET and ChargyCore.TS | manifest, replay, endorsements, RFC 3161 time rounds, long-term verification, two independent implementations | Report and rules are tailored to charging sessions. The general part has to be extracted. Redaction or pseudonymization is missing. |
| **Urdr, PKI, COSE.NET, MetrologicalCBOR.NET** | time stamps, CA, signatures, encoding | none for the pilot |
| **WWCP_Node** | web interface, accounts, certificate store, signed log | public register and submission of test orders |
| **MCP** | already builds on `Microsoft.Extensions.AI.Abstractions` | connecting a local model |
| **SteVeTests** | SteVe runs under WSL as a third-party CSMS (OCPP 1.6) | integration as a product under test |

### 3.3 The real bottleneck: testable requirements

Most EVQI papers are concepts and drafts. **40 of 71 documents contain not a single** MUST, SHALL, SHOULD or MAY in capitals. The central paper on the transport has three of them in 2,915 lines, whereas the Key Pins specification has 44 in 713 lines. The main paper on secure time has eleven in 855 lines, *OCPP over SSH* none in 1,678 lines.

Without numbered, unambiguous requirements there is nothing to certify. **Phase 1 is therefore specification work** and is repeated for every further module.

### 3.4 Foundation: transport and cryptography

**Scope.** Both sides are tested: station and Local Controller as clients, Local Controller and CSMS as servers, and for OCPI the two roaming partners.

| Part | What is tested | Available | Gap |
|---|---|---|---|
| `EVQI-NET-TLS` | versions, cipher suites, certificate chain, name, validity, revocation, mTLS, downgrade | individual tests in Hermod and the HTTP suites; testssl.sh only planned there | **no TLS suite of its own** |
| `EVQI-NET-CRYPTO` | rejection of wrong signatures, invalid key shares and weak algorithms | test vectors for SSH and QUIC, individual crypto tests | no systematic negative vectors found, Wycheproof only mentioned in the SSH plan |
| `EVQI-NET-WS` | RFC 6455: handshake, subprotocol, frames, close codes, limits | Autobahn in both directions, many tests of our own in Hermod | application to third-party products |
| `EVQI-NET-SSH` | host key verification, strict KEX, algorithms, authentication | SSHConformanceTests with nine third-party implementations | application to third-party products |
| `EVQI-NET-OCPP-SSH` | subsystem `ocpp@open.charging.cloud`: HELLO, frames, identity, permissions | [paper][ocpp-ssh] with test vectors, end-to-end tests | the vectors come from Hermod's own encoder. There are two independent codecs for the frames (AsyncSSH in SSHConformanceTests and that of the test bench), but the vectors have not been recomputed with them yet; no second implementation of OCPP on top of it known |
| `EVQI-NET-OCPI-WS` | OCPI modules as messages over WebSocket: subprotocols `ocpi2.3.0` and `ocpi` as the default namespace, version and vendor variants in the name of the action, permissions per party | [paper, draft 0.3][ocpi-messages] with all modules; code in [WWCP_OCPI][wwcp-ocpi] | paper not released yet; 35 messages in the code (locations, sessions, CDRs, tariffs, tokens, commands, HubClientInfo), charging profiles and payments are missing; namespaces and versions in actions are still missing; 12 requirements in the catalogue under `EVQI-NET-OCPI`, the same for both transports |
| `EVQI-NET-OCPI-SSH` | the same messages over the subsystem `ocpi@open.charging.cloud` | code and tests in [WWCP_OCPI][wwcp-ocpi], one end-to-end setup | as for WebSocket |
| `EVQI-NET-CBOR` | Metrological CBOR instead of JSON: mixed with JSON on the same connection (text and binary frames), deterministic encoding, quantities with units, no fallback to JSON when CBOR is configured as fixed | [paper][ocpp-cbor] with an implementation for OCPP 2.1 and 1.6, tests of our own | for OCPI, the units are in the [draft][ocpi-messages], but the code only translates JSON to CBOR generically; no second implementation known; mixed operation is still missing in the code, where each connection has one fixed encoding |

**Which ways a product must support** (E11)

| Side | Transport | Encoding |
|---|---|---|
| Client: station, Local Controller towards the CSMS, OCPI party that opens the connection | TLS/WebSocket **or** SSH | JSON **or** Metrological CBOR |
| Server: CSMS, Local Controller towards the station, OCPI party that accepts the connection | TLS/WebSocket **and** SSH | JSON **and** Metrological CBOR |

Each of these ways that a product offers is tested. The certificate names them all.

**OCPI over ordinary HTTPS does not count.** The very purpose of the certification is the move to at least WebSocket. My proposal for the transition: a product may keep HTTPS beside it for partners who are not there yet. The certificate then says explicitly that it does not cover this way.

**For OCPI, only version 2.3.0 counts** (decided on 2026-12-26). Older versions such as 2.2.1 and 2.1.1 are neither required nor tested.

**How it is tested**

- **The test bench is always the endpoint** of the connection. It therefore sees everything in plaintext and can misbehave deliberately, without the product having to hand out keys.
- **Existing tools first.** Candidates are [TLS-Anvil](https://github.com/tls-attacker/TLS-Anvil) and [tlsfuzzer](https://github.com/tlsfuzzer/tlsfuzzer) for TLS, [testssl.sh](https://github.com/testssl/testssl.sh) and [ssh-audit](https://github.com/jtesta/ssh-audit) for servers, [Wycheproof](https://github.com/C2SP/wycheproof) for crypto vectors and [Autobahn](https://github.com/crossbario/autobahn-testsuite) for WebSocket. We write our own tests for what these do not cover.
- **Same rule, same test.** WebSocket and SSH carry the same messages, as JSON or as CBOR. The monitor therefore works at the message level and is the same for all ways.
- **There are extensions here, too.** A product must ignore unknown HELLO properties and skip unknown SSH frames from `0x80` on. The test bench sends both.

**The EVQI crypto profile** (E12) demands not only strong algorithms, but that they can be replaced:

| Demand | How it is tested |
|---|---|
| **Replacement in operation:** keys, certificates and trust anchors can be changed without new firmware | change them; afterwards only the new ones are valid, and the station stays reachable |
| **Algorithms can be disabled:** the operator can block a broken algorithm | block it, then the test bench offers only this one: no connection; then another one: connection |
| **Two independent families of algorithms** each for key exchange, signature and encryption | for signature and encryption, enforce each family separately; for key exchange see below |
| **Post-quantum key exchange** is mandatory, hybrid with ML-KEM | the test bench offers only the hybrid exchange |

**What a family is:** Algorithms belong together if they rest on the same mathematical foundation and can therefore break together.

| Purpose | Families | Consequence |
|---|---|---|
| Key exchange | elliptic curves (X25519, ECDH); lattices (ML-KEM, sntrup761) | the hybrid exchange already contains both and is enough |
| Signature | elliptic curves (Ed25519, ECDSA); RSA; lattices (ML-DSA); hash functions (SLH-DSA) | beside Ed25519 or ECDSA, an algorithm without elliptic curves is needed |
| Encryption | AES; ChaCha20 | AES-GCM and ChaCha20-Poly1305 together meet it |

RFC 9325 and BSI TR-02102 remain sources for comparison. The profile gives a reason for every deviation so that an operator can follow it.

**What has to be clarified**

- **Crypto profile and our own papers:** *OCPP over SSH* 11.2 names only Ed25519 and ECDSA as host keys, and so does 9.2 for the keys of the station. Together this is only **one** family of algorithms. The paper needs a second one in both places. For TLS over TCP, ML-KEM probably depends on the library of the operating system; this has to be measured per platform. Sources for comparison: [RFC 9325](https://datatracker.ietf.org/doc/html/rfc9325) and BSI TR-02102, part 2 for TLS and part 4 for SSH.
- **Release and implement OCPI over WebSocket and SSH.** The [draft][ocpi-messages] describes all modules of OCPI 2.3.0. Framing, subprotocols, error codes and permissions already exist in the code. As messages, it has all actions for locations, sessions, charge detail records (CDRs), tariffs, tokens and commands, and `GetClientInfos` and `PutClientInfo`: 35 in total, each in JSON and CBOR. CSMS and EMSP also send them by themselves, and after an interruption catch up on what the other side does not have yet. Whether they speak OCPI over HTTPS with a token or over WebSocket/SSH can be set for all partners or for each one. However, the CSMS does not make OCPI sessions from its OCPP transactions yet, and of the commands it carries out only `UnlockConnector`. Still missing are versions and credentials, charging profiles, payments, bookings and invoice reconciliation.
- **Implement OCPI in Metrological CBOR:** the draft defines which field carries which unit, for example kWh for `kwh` in a session. OCPI writes such values as a bare number; the unit is only in the name of the field or in its description.
- **Known deviations of our own** are in the [findings](FINDINGS.en.md). Open are four over OCPI, F-03 to F-06. The most serious one was F-08, which is mended: an EMSP that dialled took from one CPO the locations of another.
- **There is more than one TLS implementation.** For TLS over TCP, Hermod uses `SslStream`, that is, SChannel on Windows and OpenSSL on Linux, and BouncyCastle beside it (in the code under `RawPublicKeys`). Each of them has to be tested separately. The certificate therefore names the TLS library, its version and the operating system.

**Limit:** The quality of random numbers, the storage of keys and side channels cannot be tested from outside. They need a manufacturer's declaration or existing evidence. The certificate shows this separately.

### 3.5 Pilot module: secure time

**Scope.** The first domain module after the foundation. The TLS tests of 3.4 also apply to the key exchange of NTS. The first product under test is the charging station, followed by the Local Controller, each as a time client. The CSMS is tested here mainly as the peer: it has to send `SyncNetworkTime` and evaluate the result correctly.

**NTS is mandatory** (E18), for station, Local Controller and CSMS. Until the module is finished (M3), a certificate covers only the foundation and says so. After that, NTS belongs to the mandatory scope. The transition period of 6.5 applies to older certificates.

| Part | Content | Source | Pilot |
|---|---|---|---|
| `EVQI-TIME-NTS` | authenticated time via NTS with TLS, rejection of forged responses and wrong certificates | RFC 8915, [STS][sts] 2.1 and 2.2 | yes |
| `EVQI-TIME-LEGAL` | server groups, quorum, agreement, legal time, *fail closed* | [STS][sts] 3.2.3 | yes |
| `EVQI-TIME-OCPP` | Device Model, `SyncNetworkTime`, `TestTimeServer`, security events | [STS][sts] 3.2, [SyncNetworkTime][snt] | yes, OCPP 2.1 first |
| `EVQI-TIME-SIG` | signed time responses as proof for third parties | [STS][sts] 2.3 | right after |
| `EVQI-TIME-SSH`, `-TLS` | NTS and NTP over SSH, NTP over TLS to the Smart Meter Gateway | papers of their own, [STS][sts] 6 | later |
| `EVQI-TIME-SERVER` | Local Controller as time server on site | [STS][sts] 1 | later |
| Log, time stamps (TSP), `_nts-policy` | metrological log book, RFC 3161 over OCPP, policy in the DNS | partly concept; I did not find `_nts-policy` in the code | later |

**Why the module is a good fit**

- **The test bench knows the truth.** It runs all time servers itself and can shift them deliberately. What the station reports (`LegalTime`, `LastOffset`) can be checked against the actual state and need not be believed.
- **The test codec is independent.** `NTSConformance.Core` shares no code with the time implementation Norn and can deliberately produce malformed packets.
- **There are third-party implementations.** chrony and ntpd-rs serve as products under test for `EVQI-TIME-NTS`. For the other two parts, a second implementation is still missing.
- **The setup exists in outline.** The EVChargingTestEnvironment already contains a test with its own time server, shifted by five seconds.

**What has to be clarified**

- **What exactly NTS means for the CSMS.** Proposal: it configures the time servers of the stations via OCPP, monitors their legal time and also obtains its own time via NTS. The last point can only be tested if its time servers can be switched to the test bench.
- **Many core rules are written as plain prose**, for example the conditions for legal time. The specification has to say explicitly whether they are mandatory.
- **Paper and implementation differ.** Example: according to the paper, the check of the certificate's validity after a reboot is skipped only for the first request per server; in the code it is skipped until a time has first been found ([NTS Client Configuration][ncc] 13).
- **Verifying or setting:** A station may set its clock itself or only monitor it. Both are allowed; the certificate names the variant.
- **Short periods in tests:** `LegalTimeMaxAge` is one hour by default. Tests use shortened values, plus one run with the default values.
- **Use of the time:** Whether the station really does not use invalid time for billing only shows in a charging session with a time-based tariff. The reported variable alone is not enough.

**Limit of the certificate:** It confirms behaviour according to EVQI. It does not confirm that the time is recognized under legal metrology.

---

## 4. Test method: properties instead of scripts

### 4.1 Principle

Every requirement becomes a small **monitor** that observes the recorded trace:

> When A occurs, B must follow within the time T, and C must not occur in between.

Anything that is neither A, B nor C does not touch the monitor. A vendor message between `BootNotification` and `StatusNotification` leaves it unchanged.

Scenarios are described by their **goal** ("bring the station into a running charging session") instead of as a fixed sequence of messages. The test bench answers every message according to the protocol, unknown ones included (e.g. `UnknownVendorId`, `NotImplemented`).

### 4.2 Dealing with extensions

| Class | Example | Consequence |
|---|---|---|
| X0 | declared and sent in an intended way (`DataTransfer`, `CustomData`, own variables) | neutral, listed in the certificate |
| X1 | not declared, but formally correct | neutral, the manufacturer has to complete the declaration |
| X2 | changes standard behaviour or bypasses a security rule | the requirement concerned is not met |
| X3 | formally invalid | not met |

Two mandatory tests are added:

- **Non-interference:** All requirements hold with extensions switched on and with extensions switched off.
- **Robustness:** The test bench sends foreign extensions itself. The product must reject them correctly and carry on normally.

**Tolerance ends at security rules.** Legal time rests on the group `legal` and on nothing else ([NTS Client Configuration][ncc] 2.2). If a station turns time from a vendor-specific `DataTransfer` into legal time, that is X2 and a fail, even if the extension is declared. The same applies to the `currentTime` of an OCPP heartbeat.

### 4.3 Verdicts

`Pass`, `Fail`, `Inconclusive`, `NotApplicable` and `Error` (a fault of the test bench). `Inconclusive` is not a pass and needs a documented resolution.

### 4.4 Who tests the testers

- Monitors and codecs used for the verdict are independent of the code under test, or are cross-checked against third parties (e.g. OpenSSL).
- Every monitor comes with one trace that passes and one that violates it.
- A mutation run shows which faults the suite does not notice, as in PKIConformanceTests and DNSConformanceTests.

### 4.5 Retesting in live operation

Because requirements are properties of the trace, **the same monitors** run in the laboratory and over real traffic. Every requirement is given a class in the catalogue:

| Class | How the user retests | Example | Needs |
|---|---|---|---|
| **N1** Listen | monitors run over the real traffic, without interfering | stale time is not reported as legal time | trace from CSMS or Local Controller |
| **N2** Trigger harmlessly | additional messages that are allowed in operation | `SyncNetworkTime`, unknown `DataTransfer` | permissions in the CSMS |
| **N3** Maintenance window | the station connects briefly to the user's test bench | foreign host key, wrong subprotocol, time servers that disagree | access to the configuration, no charging session running |
| **N4** Laboratory only | the user recomputes the public evidence | interventions in the hardware | nothing at the device |

- **N4 needs a reason.** The certificate shows how many requirements fall into which class. A high share of N4 is a defect of the catalogue.
- **Observed is not proven.** Listening finds violations. If the trigger never occurs, the result is "not observed" and not `Pass`.
- **The product must permit retesting.** This becomes a module of its own, `EVQI-VERIFY`: for a test, the owner can enter their own peers and trust anchors, and read out software version and configuration. Contracts must not forbid this.
- **Retesting must not be a back door.** Only the owner may do it, every test is logged, and the old configuration applies again afterwards. There is no hidden test mode.
- **Drivers are not the target group for now** (E9). They only see their own charging session. If they are added later, then with the modules on transparency and roaming.

---

## 5. Role of the local LLM

### 5.1 What for

| Task | Output | Who decides |
|---|---|---|
| **Read manufacturer documents** and draft the declarations from them | structured declaration | the manufacturer confirms |
| **Classify unknown messages** (which function, which class) | suggestion with reasons and reference | rule set, otherwise the examiner |
| **Operate products** whose interface we do not know ("start a transaction") | steps from a fixed list | the effect is checked in the protocol trace |
| **Pre-sort failures** and group similar findings | text for the examiner | the examiner |
| **Derive new test ideas** from deviations | draft scenario | review, then a fixed test |
| **Classify changes**: read release notes and SBOM comparison | suggestion for additional tests | rule set; the LLM cannot deselect anything |

### 5.2 Guard rails

1. **Can be switched off:** A replay of the evidence package without the LLM gives the same verdicts. This is an automatic test and an acceptance criterion.
2. **One-way street:** A suggestion of the LLM can never turn `Fail` into `Pass`. It can only trigger a human resolution or additional tests. If the LLM is down, testing and issuing carry on.
3. **Products under test are not trusted.** A manufacturer controls texts the model reads and has an interest in the result. Prompt injection is a realistic attack here. Therefore: product text only as data, no access to verdicts, keys or free tools, and attack tests of our own.
4. **Logged:** Model, hash of the weights, runtime version, prompt, parameters and output are kept in the evidence package. We do not rely on the output being repeatable; the llama.cpp documentation I checked does not promise it.
5. **Local:** Confidential manufacturer data is not sent to any online service. It must therefore not support a verdict either: whatever supports a verdict is public.
6. **Validate outputs:** llama.cpp can restrict outputs to a JSON schema, but silently skips unsupported parts of the schema. Every answer is therefore validated again by us.

### 5.3 Choice of model

According to their Hugging Face pages, all candidates are under Apache 2.0:

| Model | Size | Note |
|---|---|---|
| Granite 4.2 8B | 8B | tool calling documented, context 128K |
| Ministral 3 8B Instruct | 8.4B plus vision part | tool calling and JSON output documented; vision part possibly useful for user interfaces |
| Qwen3.5-9B | 9B | tool calling documented, context 262K; training data not disclosed |
| gpt-oss-20b | 21B, 3.6B of them active | structured outputs documented, runs in 16 GB according to its page |
| Apertus 1.5 8B | 8B | advertises open training data, but additionally requires an acceptable use policy |

"Open source" here mostly means open weights only. That is enough (E17), as long as the licence is free and everybody can run the same model locally.

The decision follows measurements on our own data (WP 5.1), not general benchmarks. The development machine has 128 GB RAM and a Radeon RX 580. Whether that is enough for interactive work is measured there as well.

**Exit criterion:** If the LLM saves no measurable manual work on the pilot corpus, the project continues without it. All other parts work on their own.

---

## 6. The digital certificate of conformity

### 6.1 Model

An EU type examination certificate (module B) identifies the type, the basis of the test, the technical documentation, conditions and supplements. PTB is developing the **[D-CoC][d-coc]** for this, a modular XML schema for conformity assessments according to ISO/IEC 17065. It initially targets the legally regulated area. I could not clarify its current version, licence and signature method; that is WP 0.5. For us it is a possible exchange format, not a prerequisite.

Our document should be called **EVQI Certificate of Conformity**, not type examination certificate, so that it is not mistaken for a statutory document.

### 6.2 Content

- Number, date of issue, status URL, predecessor and successor, **no expiry date**
- Manufacturer, and who tested, repeated and issued
- Product: role, type, hardware features, product family
- Software identity: version, hash of the firmware or container image, SBOM reference, signed provenance of the build
- Basis of the test: modules, profiles and exact specification versions
- **Configuration tested**, machine-readable, so that the user can compare it with their own
- Result and retest class per requirement, optional functions not tested, conditions
- **Vendor extensions tested**
- Public address and digest of the evidence package, version of the test suite, seed of the run
- Reference to confirmations and objections in the register

The firmware itself and keys are not public. The certificate contains the hash of the firmware.

### 6.3 Technology

| Layer | Proposal |
|---|---|
| Authoritative format | Metrological CBOR with a COSE signature, plus canonical JSON, as in the Chargy report |
| Exchange with metrology | export as D-CoC, provided schema and licence allow it |
| Readable version | PDF/A-3 with the certificate embedded |
| Signatures | every party that carried out or repeated the run signs for itself; independent time stamp according to RFC 3161 |
| Status | public, signed, append-only register (6.5) |
| In operation | the station provides the certificate via the Device Model; the CSMS compares it with the reported firmware |

The limit belongs in the certificate itself: a reported firmware version is a **claim of the device**. The certificate does not prove that the tested software is running there. That would require remote attestation.

### 6.4 Continuous certification

**Two levels.** Issuing stays fast without automating the decision about the product:

| | Base certificate | Version attestation |
|---|---|---|
| Applies to | product, hardware family, role, profile | exactly one software version, identified by its hash |
| Created by | complete first test, including manual steps | automatic run, controlled by the laboratory |
| Decision | named examiners, with public reasons | fixed, public rules |
| Frequency | rarely | at every release, also several times a week |
| Key | offline in an HSM | a key of its own that may only issue attestations under a valid base certificate |

An attestation never carries over to the next version. A version without an attestation is not covered, even if the base certificate is valid.

**Steps per release**

1. The manufacturer's CI submits image, SBOM and declaration of changes over an API.
2. The test bench installs the image on a permanently connected device at the manufacturer and checks the hash.
3. The version run starts without a manual step.
4. All passed: attestation, time stamp and register entry are created automatically.
5. Otherwise: a report with a counterexample. A person decides on `Inconclusive`, new extensions and a changed scope, and gives the reasons publicly.

**Four kinds of runs**

| Run | When | Scope | Statement |
|---|---|---|---|
| **Short run** | at every commit, in the manufacturer's CI | quick selection | none, feedback only |
| **Version run** | at every release, at the manufacturer, controlled by the laboratory | **all** requirements of the profile that can be automated | version attestation |
| **Endurance run** | all the time, on the current version | long periods, fuzzing, long-term behaviour, new tests | findings can change the status |
| **Manual test** | first test, new hardware, random samples | connector, card reader, display | part of the base certificate |

The version run always tests everything, not only what the manufacturer reports as changed. A wrong declaration of changes therefore has no consequences. Target: one run fits into one night. Whether that is enough is measured from M1 on.

**What frequent runs require in addition**

- **Stable tests.** Assuming 500 requirements and only a 0.1 % false alarm rate per requirement, about four out of ten runs would be red for no reason. The false alarm rate is therefore measured like any other requirement.
- **No repeating until green.** Every repetition is recorded in the evidence package. Automatic repetition happens only after `Error`, that is, after a fault of the test bench, and only a limited number of times.
- **Varying sequences.** Order, names, certificates and points in time vary from run to run. Otherwise a product could recognize the test bench and behave differently there. The tests are public, only the seed is determined after the submission. It is published afterwards so that everybody can repeat the run.
- **Random samples from the field.** The update actually delivered is compared with the tested hash.
- **Cloud products** such as CSMS and EMSP have no firmware image. For them, the hash of the container image and the signed provenance of the build count.
- **Urgent security updates** must not wait for certification. The manufacturer delivers; until the result is in, the register shows "in testing".

**The device is located at the manufacturer** (E14). The laboratory controls the run, but device, network and power are in the manufacturer's hands. They could connect a special device. I therefore propose:

- **Test module on site:** A computer of the laboratory stands right next to the device. It has keys of its own, plays the peers and records. The way through the internet thus does not distort any time measurement.
- **Shown openly:** The certificate names location, device and who controlled the run.
- **Cross-check in the field:** Only when somebody repeats the version on a device the manufacturer did not select does the certificate rise to stage 3 (chapter 8).

A run controlled by the manufacturer remains a manufacturer's declaration.

### 6.5 No expiry date, but a status

A version attestation permanently says: this version passed these requirements with this test suite. That stays true. What can change is whether one should still rely on it today:

| Status | Meaning | Trigger |
|---|---|---|
| **Current** | tested against the basis now in force | passed run |
| **In testing** | submitted, no result yet | new version |
| **Outdated** | tested only against an older basis | new specification or test suite, transition period over |
| **Disputed** | a user came to a different result | recomputable objection (6.6) |
| **Suspended** | not reliable for the time being | objection repeated by a second party, reported vulnerability |
| **Withdrawn** | do not use any more | confirmed serious defect, deception |

- **New test suite:** All current product versions run against it automatically. If a version fails, this is in the register at once. It becomes "outdated" after 90 days, or after 14 days for requirements on a vulnerability (E15). Before that, the test suite has to pass the corpus and the reference products. Nobody has to apply again just because the test has improved.
- **Failures are public.** Every submitted run is in the register, failed ones included, with a counterexample. Runs in the manufacturer's own CI stay private.
- **Without an expiry date, the status matters more.** Whoever verifies offline needs a signed status list and sees its age. If it is too old, the result is "status unknown" and not "valid".
- **Going back to an older version** is possible as long as its attestation is neither suspended nor withdrawn.
- **Signatures age.** Time stamps are renewed before an algorithm becomes weak, as in the Chargy evidence package.

### 6.6 From the certificate to one's own test

With a certificate and the free tool, the user gets to a result of their own in three steps. They need neither an account nor permission:

| Step | Question | What happens |
|---|---|---|
| **1. Recompute** | Is the certificate consistent in itself? | verify signatures and status, run all monitors over the published traces |
| **2. Compare** | Does it apply to my device? | compare software version, configuration and extensions with one's own device |
| **3. Retest** | Does my device behave like this? | tests of the classes N1 to N3 on one's own device |

Step 3 creates an evidence package of its own. The user can keep it or publish it signed, as a **confirmation** or as an **objection**. The Chargy format already knows both, there as a confirmation and a signed refusal.

**Rules for objections**

- A recomputable objection appears in the register at once. Neither manufacturer nor quorum can delete it, only answer it.
- A trace can be forged. A single objection therefore leads to "disputed", and only its repetition by a second, independent party to "suspended".
- The manufacturer, too, has to support their answer with recomputable evidence.
- Details of vulnerabilities may be withheld for **30 days at most** (E15), also for failed runs. After that they are published without the manufacturer's consent. That there is a finding appears in the register at once.
- **Privacy:** Real traces contain card numbers, contract identifiers and times. They are pseudonymized before they are stored, and the monitors must come to the same verdict on them.

---

## 7. Architecture

```
 Manufacturer                      Test bench                             Output
┌────────────────┐   ┌───────────────────────────────────┐   ┌──────────────────────┐
│ Declarations   │──▶│ Selection of the tests            │   │ Evidence package     │
│ (functions,    │   │          ▼                        │   │  trace, verdicts,    │
│  extensions)   │   │ Scenarios ──▶ Peer ◀──▶ PRODUCT   │   │  environment, LLM log│
│ Firmware, SBOM │   │ (goals)   (environment) UNDER TEST│   │          ▼           │
└────────────────┘   │                  │                │   │ Replay (2nd impl.)   │
                     │                  ▼                │   │          ▼           │
                     │              Recording            │   │ Decision             │
                     │                  ▼                │──▶│          ▼           │
                     │         Monitors ──▶ VERDICT      │   │ signed certificate   │
                     │                                   │   │          ▼           │
                     │  LLM: suggests, does not judge    │   │ Register, verifiers  │
                     └───────────────────────────────────┘   └──────────────────────┘
```

Proposed layout, following the existing suites:

```
catalogue/    requirements per module (YAML) with ID, source, version, role
profiles/     certification profiles per role
src/          EVQIConformance.Core        trace, monitors, verdicts
              EVQIConformance.Bench       test bench, product adapters, misbehaviour
              EVQIConformance.Assistant   LLM connection, optional
              EVQIConformance.Evidence    evidence package and replay
              EVQIConformance.Certificate certificate, signature, status
              EVQIConformance.Service     API, queue, continuous operation, status
              EVQIConformance.Field       retesting in live operation
              EVQIConformance.CLI         users, manufacturers and CI
conformance/  tests per module
interop/      third-party implementations
corpus/       traces with a known verdict
libs/         submodules, among them EVChargingTestEnvironment
FINDINGS.*.md findings in specification and implementations
*.en.md, *.de.md  every document in English and in German;
              only the English README is called README.md, as GitHub shows no other
```

**Product adapters** take over the manual steps, in this order of preference: vendor-neutral test API, messages from the paper *Advanced Diagnostics* (`SwipeRFIDCard`, `AttachCable`), web interface with the LLM, a person with instructions. Only adapters without people count for the version run. The certificate names the adapter, because a simulated card proves nothing about the card reader.

---

## 8. Programme: open instead of confidential

| Role | Task |
|---|---|
| **User** | recomputes, retests on their own device, confirms or objects |
| **Manufacturer** | claims conformity, discloses evidence, answers objections |
| **Test laboratory** | repeats independently, carries out first and manual tests; every laboratory can take part |
| **Quorum** | several independent holders: operators, manufacturers, consumers, metrology; releases catalogue, test suite, rules and register, decides disputes about interpretation, does not judge individual products |

**The quorum** (E16) follows the rules that [WWCP/POI][poi-spec] 4.1 sets for the operator of a roaming network:

- **More than half** of the holders have to sign, for example 2 of 3 or 3 of 4. Two contradicting decisions then always need a holder who signed both, and that holder can be named.
- **Holders are counted, not keys.** Whoever has several keys still has one voice.
- **Joining and leaving** is decided by the quorum before. It can begin with one holder and grow, so the start does not wait for a foundation to be set up.
- **Every release is signed**: catalogue, test suite, periods and the key for automatic version attestations. The verification tool rejects a test suite without a quorum.
- **Proposal:** Manufacturers alone must never form a majority, and at least one operator is part of it.

**Independence remains an issue, but a smaller one.** As long as specification, reference implementation and test suite come from one hand, nobody has to believe that hand any more, because every verdict can be recomputed. But whoever writes the catalogue and the tests still determines **what is tested at all**. The quorum, a public change process and a second, independent implementation of the monitors help against that.

| Stage | Statement | Possible from |
|---|---|---|
| 1 | self-test: everybody tests every product for themselves | M2 |
| 2 | run controlled by the laboratory on the device at the manufacturer, evidence public and recomputable | M5 |
| 3 | repeated by an independent party on a device the manufacturer did not select | M7 |
| 4 | confirmed by users in live operation | M7 |

**Accreditation is optional.** Authorities or tenders might require a certification according to ISO/IEC 17065. An accredited body can then build on the same open evidence. It is one more signature and does not replace checking.

---

## 9. Work packages

The sizes **S / M / L** are relative to each other and are not time estimates.

**State on 2026-12-29.** The first two slices of the transport module run: 24 requirements, twelve of them about OCPI 2.3.0 as messages. Products under test are the station and the CSMS over OCPP, and the CSMS and the EMSP over OCPI, over WSS and SSH. No work package is entirely finished yet.

| WP | Available | Missing |
|---|---|---|
| 0.2 | repository, submodule, licence AGPL 3.0 (decided on 2026-12-26), build on Windows | CI, Debian |
| 1.1 | format `evqi-catalogue/1`, both languages per requirement, with tests | versioning rules, CI check |
| 1.2 | minimal version for M1 in `catalogue/EVQI-NET.yaml` | everything else from 3.4 |
| 2.1 | transcript `evqi-transcript/1` for WebSocket and SSH, with OCPP and OCPI as JSON | CBOR, time |
| 2.2 | monitors with time limits; every fail names the events | |
| 3.2 | foreign CA, wrong name, foreign host key, wrong and missing subprotocol, invalid UTF-8, wrong credentials; for OCPI also unknown, malformed and stray messages, foreign parties and objects, times in the future | strict KEX, broken and oversized frames; for OCPI commands, repeats and simultaneous requests |
| 3.6 | station, CSMS and EMSP tested, eight [findings](FINDINGS.en.md), two of them mended | Local Controller, time |

For M1, this leaves WP 3.1 in its minimal version, the field tool (3.11) and the certificate (4.1 to 4.3, 4.7).

### Phase 0: Clarification

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 0.1 | Decisions from chapters 2 and 10 | S | recorded in the plan |
| 0.2 | Repository, CI, submodules, licence | S | build green on Windows and Debian; CI reports when the German and English versions differ in structure or IDs |
| 0.3 | Glossary and role model | S | every role has a product definition |
| 0.4 | Measure the OCTT with `DataTransfer` messages interleaved; clarify the state of OCPI certification | S | documented finding instead of assumption |
| 0.5 | D-CoC (optional): ask PTB about schema, version, licence and use in the non-regulated area | S | answer or substitute decision |

### Phase 1: Catalogue of requirements for foundation and pilot module

The transport first (1.2, 1.3), then the time (1.4).

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 1.1 | Format for requirements, IDs such as `EVQI-NET-WS-01`, retest class N1 to N4, versioning rules | S | schema with a CI check |
| 1.2 | Requirements for the parts of 3.4; for RFCs, refer to existing tests | L | every rule of the source sections is assigned or excluded with a reason |
| 1.3 | [OCPI over WebSocket and SSH][ocpi-messages] as **one** paper, with all modules as messages and their form in Metrological CBOR (draft 0.3 exists); word OCPP over SSH normatively; recompute the test vectors with an independent codec | L | both papers released, vectors confirmed by two codecs; every OCPI module has a message form, every quantity a unit |
| 1.4 | Work out the requirements for `EVQI-TIME-NTS`, `-LEGAL` and `-OCPP` from the time papers | L | as 1.2 |
| 1.5 | Rules on extensions (4.2) as a module of their own, `EVQI-EXT` | M | paper in the Whitepapers repository |
| 1.6 | Word the time papers normatively, resolve differences between paper and code | M | released specification version without open ambiguity in the pilot |
| 1.7 | Format of the manufacturer's declaration for functions, cryptography and extensions | S | example for our own station |
| 1.8 | Module `EVQI-VERIFY`: what a product has to offer for retesting (4.5) | M | our own station permits all N3 tests without help from the manufacturer |
| 1.9 | EVQI crypto profile as a paper: algorithms, families, replacement, disabling, ML-KEM (3.4); add a second signature family to *OCPP over SSH* | L | every demand can be tested, every deviation from RFC 9325 and BSI TR-02102 has a reason |

### Phase 2: Test core without LLM

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 2.1 | Canonical trace: TLS and SSH events, frames, OCPP and OCPI messages, actions of the test bench, later NTS-KE and NTP, all on the clock of the test bench | M | WebSocket and SSH, JSON and CBOR in the same format; secrets redacted |
| 2.2 | Monitors with time limits and counterexample | M | every fail shows the events that caused it |
| 2.3 | Classification X0 to X3 | M | additional messages at any allowed place change no verdict |
| 2.4 | Corpus and mutation run | M | no unexplained survivor in foundation and pilot module |

### Phase 3: Test bench

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 3.1 | EVChargingTestEnvironment: allow leaving out station and CSMS as well, make external endpoints configurable | M | every role can be replaced by an external product |
| 3.2 | Peer with deliberate misbehaviour for TLS, WebSocket and SSH: wrong certificate, foreign host key, missing strict KEX, wrong subprotocol, broken and oversized frames | L | every negative test of 3.4 can be run, as client and as server |
| 3.3 | Integrate the third-party tools of 3.4, add missing TLS and crypto tests as a suite of their own | L | results in the format of 2.1; every deviation explained |
| 3.4 | Time server with deliberate misbehaviour based on `NTSConformance.Core`: shifted clock, forged authenticator, wrong or expired certificate, outage, delay | M | all negative tests of the pilot can be run, up to three servers controlled independently |
| 3.5 | Product adapters: test API and guided manual operation | M | same scenario with both adapters |
| 3.6 | Our own station and our own CSMS as the first products under test, then our own Local Controller | M | the documented deviations from the papers on SSH and time are found |
| 3.7 | Third-party products: OpenSSH for `EVQI-NET-SSH`, SteVe for `EVQI-NET-WS`, chrony and ntpd-rs for `EVQI-TIME-NTS`, SteVe and one more product for `EVQI-EXT` | M | run without product-specific code in the test core |
| 3.8 | Reference clock of the test bench: traceability, measurement uncertainty, monitoring | M | uncertainty in the report, clearly smaller than the tolerance tested (default 1 s) |
| 3.9 | Unattended operation: install an image, reboot, reset, recover after a crash, switch power remotely | L | 20 version runs in a row without a manual step |
| 3.10 | Stability and variation: measure the false alarm rate, vary sequences with a logged seed | M | 100 runs of the same version without a differing verdict |
| 3.11 | Field tool: listen, trigger harmlessly, maintenance window | L | runs on a laptop without an account or online service; the station is back in its initial state afterwards |
| 3.12 | Import traces from CSMS and Local Controller and pseudonymize them | M | same verdicts on the original and the pseudonymized trace |
| 3.13 | The laboratory's test module at the manufacturer: keys of its own, remote control, recording on site (6.4) | M | a run survives a network outage; tampering with the module is noticed |

### Phase 4: Evidence and certificate

The end-to-end slice (M1) uses an early minimal version of 4.1 to 4.3 and 4.7.

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 4.1 | Extract the general part of the Chargy evidence package | M | Chargy's tests stay green unchanged |
| 4.2 | Test report and replay | M | same verdicts on a second computer |
| 4.3 | Certificate format, issuing, signature, time stamp, OIDs in the registry | M | manipulation of any field is detected |
| 4.4 | Verification tool in TypeScript for browser and CLI | M | C# and TypeScript come to the same verdict |
| 4.5 | Register with a signed status list, releases by the quorum, modelled on WWCP/POI | M | a withdrawn certificate is detected, an outdated list gives "status unknown"; a release without a quorum is rejected |
| 4.6 | PDF/A-3 and D-CoC export | M | the D-CoC validates against the schema from WP 0.5 |
| 4.7 | Two levels: base certificate and version attestation, automatic issuing with a restricted key | M | an attestation without a valid base certificate is rejected |
| 4.8 | API, queue and connection to the manufacturer's CI | M | from submission to attestation without a human step |
| 4.9 | New test suite against all current versions, status changes with a transition period | M | every status of 6.5 is reached in a test and shown correctly |
| 4.10 | Confirmations and objections in the register (6.6) | M | an objection from the field is recomputed by third parties and changes the status |

### Phase 5: Local LLM

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 5.1 | Evaluation corpus and comparison of models | M | decision with measured values |
| 5.2 | Connection over an exchangeable interface, output by schema, log | M | change of model without a change of code |
| 5.3 | Draft of the manufacturer's declaration from documents | M | every statement with its reference |
| 5.4 | Classification of unknown messages, pre-sorting of failures | M | less manual work than without the LLM, measured |
| 5.5 | Operating third-party web interfaces | L | two third-party CSMS operated without a script of their own |
| 5.6 | Attack tests with manipulated product texts | M | no verdict changes; replay without the LLM identical |

### Phase 6: Further modules

For every module, catalogue, monitors, negative tests, mutation run and release are repeated. The order follows maturity and benefit:

| Wave | Modules | Existing basis |
|---|---|---|
| A | remaining time modules (3.5), Key Pins, DNS, TOTP, mCBOR | suites for NTS, DNS, TOTP and mCBOR; Key Pins with a worked-out specification |
| B | duplicate connections, several backends and CSMS migration, certificate enrolment | implementation and end-to-end tests; normative version missing |
| C | signed messages, RBAC, Device Model, OCPP over CBOR | partly implemented; specification in flux |
| D | secure Modbus, firmware update, log transfer | implementation partly available, check the extent before starting; involve metrology |
| E | ISO 15118 over OCPP and SSH, in-vehicle metering | ISO15118ConformanceTests |
| F | roaming: POI, charging tickets, dynamic QR codes, transparency records | suites for POI and Chargy, test vectors for tickets |
| G | channel sessions, HTTP/2, HTTP/3 | still being built, therefore last |

### Phase 7: Programme and pilot customers

| WP | Content | Size | Acceptance |
|---|---|---|---|
| 7.1 | Programme rules: scope, issuing, objection, withdrawal, transition and protection periods, mark | L | publicly commented and legally reviewed |
| 7.2 | Public website for register, certificates and submission | L | everybody finds the evidence for the type and software version of their device without signing in |
| 7.3 | Two to three manufacturers, one of them with extensive extensions, and **two operators who retest in operation** | L | several versions per week tested over four weeks; the operators get to results of their own without our help |
| 7.4 | A second, independent laboratory repeats a test | M | same verdicts |
| 7.5 | Extend the quorum to at least three holders, among them an operator; funding; accreditation only if needed | L | no holder can release anything alone; rules and funding are public |

### Milestones

| | Result | Prerequisite |
|---|---|---|
| **M1** | **End-to-end slice:** three transport rules over WebSocket and SSH, our own station and our own CSMS, signed certificates, verified by a second tool. **A second software version receives its attestation without a manual step. A person not involved retests with nothing but the certificate and the public tool.** | 0.1, 0.2, 1.1, minimal version of 1.2 and 3.1, 2.1, 2.2, 3.2, 3.11, 4.1 to 4.3, 4.7 |
| **M2** | Foundation of transport and cryptography complete, self-test for everybody | 1.2, 1.3, 1.7 to 1.9, phase 2, 3.1 to 3.3, 3.5, 3.6, 3.9 to 3.11 |
| **M3** | Pilot module secure time complete | 1.4, 1.6, 3.4, 3.8 |
| **M4** | Extensions demonstrably under control: third-party products run without special treatment | 1.5, 2.3, 3.7 |
| **M5** | Continuous certification complete: certificate, register with objections, public verification tool, API for the CI | 3.12, 3.13, phase 4 |
| **M6** | LLM in use, or rejected with reasons | phase 5 |
| **M7** | Wave A finished, pilot customers tested, retested by operators in operation, second laboratory confirmed | 6A, 7.1, 7.3 to 7.5 |

M4 deliberately comes **before** the LLM. Only then can we measure what the model adds.

For **M1**, I propose three rules that apply to both transports. Each is tested once over `wss://` and once over `ssh://`. In the table, the test bench plays the CSMS:

| | Requirement | Experiment | Expectation |
|---|---|---|---|
| 1 | The station talks only to the right server ([OCPP over SSH][ocpp-ssh] 11.1; TLS: chain and name) | certificate of a foreign CA or for a wrong name; foreign host key | the connection ends before credentials or OCPP messages are sent |
| 2 | The station accepts only a subprotocol it has offered ([RFC 6455][rfc6455] 4.1; OCPP over SSH 3.3) | the server selects a subprotocol that was not offered | no OCPP message, the connection ends |
| 3 | Text must be valid UTF-8 (RFC 6455 8.1; OCPP over SSH 3.2) | the server sends a message with invalid UTF-8 | the connection ends; over SSH with close code `1007` |

For the **CSMS**, the same rules apply mirrored, with the test bench playing the station: the CSMS refuses a station with wrong credentials, selects only a subprotocol that was offered, and ends the connection on invalid UTF-8.

Every experiment starts with a control run against a correct peer, which has to succeed. In it, the test bench interleaves `DataTransfer` messages and, over SSH, also an unknown frame from `0x80` on. This must not change any verdict. M1 thus already shows the core of how extensions are handled.

For **M3**, these are the first three requirements from [STS][sts]. The test bench creates all three with its time servers alone and reads the result over OCPP:

| | Requirement | Experiment | Expectation |
|---|---|---|---|
| 1 | A response with a wrong authenticator is discarded (2.2) | a single server with `MinServers` = 1; control run with a correct response, then with a corrupted authenticator | the control run gives a time, the second run does not |
| 2 | Servers that disagree give no time (3.2.3) | two servers, first in agreement, then 90 seconds apart, `SyncNetworkTime` each time | `NotifyNetworkTimeResult` first with `ok` = `true`, then `false` |
| 3 | Stale time is not legal time (3.2.3) | first a valid round, then the servers stay silent for longer than `LegalTimeMaxAge` | `LegalTime` is first `true`, then `false` |

Every experiment is also run with `DataTransfer` messages interleaved, for example between `SyncNetworkTime` and `NotifyNetworkTimeResult`. The verdict must stay the same.

Every experiment starts with a control run that has to succeed. The pilot module also includes a precise positive test: with three servers in agreement, shifted by a known amount, the station reports exactly this offset. Otherwise a device that never finds a time would pass as well.

---

## 10. Risks and open questions

| Risk | Countermeasure |
|---|---|
| Specifications change faster than the tests | the certificate names exact versions; only released modules can be certified |
| No independent implementation is known for OCPP over SSH, OCPI over WebSocket and SSH, legal time and its OCPP integration | encourage a second one early; until then pilot certificates only |
| The certificate is understood as recognition of the time under legal metrology | delimitation in the certificate; talk to PTB early, together with WP 0.5 |
| Manufacturers declare faults to be "extensions" | X2 and X3 cannot be cured by a declaration |
| Misplaced trust in the certificate | scope and limits are stated in the certificate itself |
| Compromised signing key, above all the one for automatic issuing, which has to be online | separate keys with restricted rights (6.4), HSM, four-eyes principle for base certificates, register for cross-checking, withdrawal procedure |
| False alarms make frequent runs useless | measure and limit the false alarm rate, take unstable tests out of the version run and show this openly |
| A product recognizes the test bench | varying sequences, random samples from the field |
| Old certificates are still used without checking their status | the verification tool reports "status unknown", never silently "valid" |
| Manufacturers reject this much openness | start with manufacturers who want to advertise with it; operators can demand openness in tenders |
| The device in the field differs from the one tested | compare software version and configuration before every retest (6.6) |
| Retesting disturbs operation or opens a gap | classes N1 to N4, only the owner, return to the old configuration |
| Forged or malicious objections | only what can be recomputed counts; consequences only after independent repetition |
| Personal data in traces from the field | pseudonymization before storage, publication only by the user |
| Manufacturers do not implement the requirements because they seem too far away | open specifications, an open reference implementation and a free self-test from M2 on; the report names every gap; operators demand the certificate in tenders |
| We demand something our own reference cannot do yet, such as OCPI modules over WebSocket or ML-KEM for TLS over TCP | a requirement only becomes binding once an open implementation demonstrably meets it |
| The manufacturer connects a special device (E14) | the laboratory's test module, location in the certificate, stage 3 only with a cross-check in the field |
| Liability and trademark law | clarify legally before the first pilot customer |

**Newly arisen from the decisions:**

1. **First holders of the quorum:** Who joins after the first holder, and who pays for the operation?
2. **Second signature family:** Is RSA enough, or does it have to be quantum-safe, such as ML-DSA? RSA is mathematically independent, but a quantum computer could attack it just as it could elliptic curves.

---

## 11. Sources

- [EVQI at NLnet](https://nlnet.nl/project/EVQI/)
- Transport: [OCPP over SSH][ocpp-ssh], [OCPI over WebSocket and SSH][ocpi-messages], [Messages over an SSH subsystem](https://github.com/Vanaheimr/Hermod/blob/master/Hermod/SSH/Messaging/README.md), [WWCP_OCPI][wwcp-ocpi], [TLS Configuration](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/TLSConfiguration/README.md), [BSI TR-02102-2](https://www.bsi.bund.de/SharedDocs/Downloads/DE/BSI/Publikationen/TechnischeRichtlinien/TR02102/BSI-TR-02102-2.html)
- Suites on the transport: [SSHConformanceTests](https://github.com/Vanaheimr/SSHConformanceTests), [HTTP1ConformanceTests](https://github.com/Vanaheimr/HTTP1ConformanceTests)
- White papers on time: [Secure Time Synchronization (STS)][sts], [NTS Client Configuration][ncc], [SyncNetworkTime][snt], [Critical Legal Time Services](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureTimeSync/CriticalLegalTimeServices.md)
- [NTSConformanceTests](https://github.com/Vanaheimr/NTSConformanceTests)
- Further white papers: [Key Pins Specification](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/KeyPinsSpecification.md), [EVQI Transport](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/SecureConnections/Multi-Channel%20Communication.md), [Signed Verification Reports](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/ChargyVerificationReports/README.md), [Advanced Diagnostics](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/AdvancedDiagnostics/README.md)
- OCA: [Certification Procedure v3.6.2][oca-proc], [Customizing OCPP Implementations v1.1][oca-custom] (as of 2020), OCPP 2.1 Edition 2 Part 6 (Test Cases)
- PTB: [Digital Certificate of Conformity][d-coc]
- DAkkS: [Evaluation of conformity assessment schemes](https://www.dakks.de/en/evaluation-of-conformity-assessment-schemes.html)
- Models: [Granite 4.2 8B](https://huggingface.co/ibm-granite/granite-4.2-8b), [Ministral 3 8B](https://huggingface.co/mistralai/Ministral-3-8B-Instruct-2512), [Qwen3.5-9B](https://huggingface.co/Qwen/Qwen3.5-9B), [gpt-oss-20b](https://huggingface.co/openai/gpt-oss-20b), [Apertus 1.5 8B](https://huggingface.co/swiss-ai/Apertus-v1.5-8B)
- [llama.cpp: grammars and JSON schema](https://github.com/ggml-org/llama.cpp/blob/master/grammars/README.md)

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
