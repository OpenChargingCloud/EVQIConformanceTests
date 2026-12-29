# AGENTS.md

Rules for AI coding agents in this repository. What the project does is in the [README](README.md), why and what comes next in the [work plan](PLAN.en.md), and what the tests have found in the [findings](FINDINGS.en.md). Read the README first. Chapter 2 of the plan lists the decisions already made (E1 to E18); do not reopen them on your own.

## What must not change

1. **No scripted tests.** A requirement is a property of the transcript, checked by a monitor. It never expects "message A, then message B". Messages a requirement is not about, such as those of a vendor, must not change its verdict.
2. **Deterministic code gives the verdict, never an LLM.** An LLM may suggest, classify and operate. It can never turn a `Fail` into a `Pass`, and everything has to work without it.
3. **A monitor sees only the transcript.** Whatever a verdict needs, the bench has to record. Passwords and private keys never go into a transcript.
4. **No `Pass` without proof.** Without a successful control run, the verdict is `Inconclusive`. A fault of the bench is an `Error`, not a `Fail` of the product.
5. **The requirement leads, not the product.** Never weaken a requirement, a time limit or a monitor because a product fails, and that includes the products of Open Charging Cloud. A product that fails is a finding.
6. **Everything can be retraced.** The user of a product has to be able to repeat every test. Nothing about a test, a requirement or a finding is secret.
7. **Tests are repeated all the time.** A new software version may be tested several times a week, so a run must not need a manual step.

Three decisions that are easy to get wrong:

- For OCPI only version 2.3.0 counts. Do not list 2.1.1 or 2.2.1 as gaps.
- Ordinary HTTPS with a token does not count as a transport for OCPI; WebSocket over TLS and SSH do.
- NTS is mandatory, for the CSMS as well. Ed25519 and ECDSA count as one family of algorithms.

## Layout

| Path | Content |
|---|---|
| `catalogue/EVQI-NET.yaml` | the requirements, in English and German |
| `src/EVQIConformance.Core` | catalogue, transcript, monitors, verdicts; does not depend on `libs/` |
| `src/EVQIConformance.Bench` | the bench: the other side of the connection, and what it does wrong |
| `conformance/EVQIConformance.Core.Tests` | tests of the catalogue and the monitors, with transcripts written by hand |
| `conformance/EVQIConformance.Transport.Tests` | tests of the bench, and of the first products under test |
| `build/CommonSettings.props` | shared settings; deliberately not a `Directory.Build.props` at the root, which would apply to the submodules, too |
| `libs/EVChargingTestEnvironment` | submodule with the products under test, which has submodules of its own |

## Build and test

You need the .NET 11 SDK. Warnings are errors.

```powershell
dotnet test conformance/EVQIConformance.Core.Tests
```

```powershell
dotnet test conformance/EVQIConformance.Transport.Tests -p:SkipFrontendBuild=true
```

- The core tests normally take a few seconds and need no submodule. Run them after every change.
- The transport tests take one to two minutes, and the first build takes longer. They need the submodules and the ISO 15118 schemas; the [README](README.md#build-and-test) says where these come from. If the schemas are missing, tell the user. Do not download them: accepting ISO's licence is up to the user.
- Run both before you call a change finished. Say which tests ran and which did not.
- Tests stay on `127.0.0.1`. Never query a public time server or name server.
- If a test fails because a port is already in use, repeat it before you look for a fault. Any other failure is real until it is explained.

## Adding a requirement

1. **Catalogue:** add an entry to `catalogue/EVQI-NET.yaml` with a new id, a source, and the text in both languages. `MUST` and `MUSS`/`DARF`, and `SHOULD` and `SOLLTE`, have to occur equally often. A published id is never reused for something else.
2. **Monitor:** add the id to the table in `TransportMonitors.cs`. Use an existing monitor if the property is the same.
3. **Monitor tests:** add transcripts to `Cases()` in `TransportMonitorTests.cs`, at least one that passes and one that fails. Add an `Inconclusive` one where the run may prove nothing. If a requirement is about what a product refuses, the bench first sends the same kind of request with nothing wrong in it, and the rule asks for its answer as `Proof`.
4. **Bench:** if a new misbehaviour is needed, add its case to `TransportRuns.cs`. The bench does exactly one thing wrong per case, and what it does wrong is written down as an event that a monitor can see. A case may belong to several requirements, such as one of the transport and one of OCPI; a product that is wrong in this point then fails all of them. Cases about the messages of OCPI are in `OCPI.cs`.
5. **Bench tests:** in `BenchTests.cs`, a product that is right has to pass, and one that is wrong in just this point has to be found.
6. **Documents:** update the table and the number of requirements in both READMEs.

## Findings

- What a product does not meet goes into `FINDINGS.en.md` and `FINDINGS.de.md` with a number (`F-03`, ...), the requirement and the versions of the product.
- Then add its product, role and requirement to `known` in `OpenChargingCloudTests.cs`. The test now expects the failure, and turns red once it is gone.
- A finding that was fixed stays in the document and is marked as fixed. Remove it from `known`.
- First make sure that the fault is not in the bench. For SSH, the bench and the first products share a library (Hermod), so a fault of both does not show.

## The submodule

- Do not change anything under `libs/` here. A product is fixed in its own repository, pushed there, and only then is the reference raised.
- After raising it, build and run all tests. The commit message names the old and the new version, and what came with it.
- Only refer to commits that are already pushed; otherwise nobody else can clone the repository.

## Style

**C#**

- `String`, `Boolean`, `Int32` instead of `string`, `bool`, `int`; block namespaces; `#region`; parameters begin with a capital letter.
- Every file begins with the AGPL header. New files are UTF-8 without a byte order mark; Git stores LF.
- XML comments say in plain words what something is for, not what the code already shows.
- Test names are statements, e.g. `AClientThatIsWrong_IsFound`.

**Documents**

- Every document exists in English and German: `NAME.en.md` and `NAME.de.md`. The English README is `README.md`, because tools look for that name. The only exception is this file: it is for agents and exists in English only.
- Always change both in the same commit. The English text is authoritative, and a contradiction is a defect in both.
- Short sentences and plain words. Do not claim more than was tested, and name the limits.

Code, comments and commit messages are in English. Talk to the maintainer in German.

## Git

- Commit and push only when asked.
- Commits are signed. If signing fails, say so; never bypass it.
- The subject is one plain English sentence that says what is different now, without a prefix such as `feat:`.
- A push goes to all three remotes: `origin`, `git1` and `git2`. Never force it. If one is rejected, look at what is new there first.

**Never commit:**

- the ISO 15118 schemas, which are ISO's and must not be redistributed
- OCPP documents that are only for members of the Open Charge Alliance, such as those in a folder `specs_localOnly`
- private keys, passwords, or transcripts from somebody's live operation

Commands you hand to the maintainer have to work in Windows PowerShell 5.1: no `&&` or `||`, one command per block, and `git -C <path>` instead of `cd`.
