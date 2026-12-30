# Phase plan

This plan is the durable record of what the binding ships next and the items still open. It holds current state only; history is in git.

How the plan is kept:

- A phase runs its own brainstorm and design gate before code. Design specs and implementation plans are working files under `.superpowers/` (not tracked); once a design is approved, the decisions that outlive the phase move into the README, the pages under `docs/` and `AGENTS.md`.
- A phase closes only when the docs check in `docs/development.md` exits 0.
- A row moves from Remaining to Shipped when its done-when criteria hold, citing the commit range or tag.
- A register row leaves the register when it closes. Ids are never reused: `OI-n` for open items, `F-n` for followups.
- A citation of this plan names an id or a heading, never a line.

## Roadmap

### Remaining phases

Phase numbers are ids, not positions: the Order column gives the sequence, and Blocked by names phase ids or register ids.

| Order | Phase | Status | Done when | Blocked by |
| --- | --- | --- | --- | --- |
| 1 | 7. Core trafilatura-rust 0.3.0: pin, MSRV 1.101.0, new rejection and tree-limit mappings, system allocator by default, F-1 | Not started | Tests and `cargo deny` pass on 0.3.0; no new core error maps to `Unknown`; time and peak memory are recorded before and after the bump, for system allocator against `mimalloc` on Linux and Windows, and for the per-call `Options::build` cost; README and CHANGELOG state what callers see change (`Metadata.Language`, output cap, throughput) | None |
| 2 | 8. Release 0.4.0: F-21 | Not started | The five-RID rehearsal passes under fat LTO, library sizes per RID are recorded, and the release is published | 7 |

### Shipped phases

| Phase | Shipped in |
| --- | --- |
| 1. Removals on the old core: worker cap and time budget, `ExtractMany`, the dropped options and result fields, `InvalidUrl`; ABI and schema version 2 | `3d8960b..e004856` and the phase-closing commit |
| 2. Engine swap and error mapping on trafilatura-rust 0.2.0 from crates.io | `b0eb0e4..c0b8b41` and the phase-closing commit |
| 3. Cancellation: `rt_cancel_new`, `rt_cancel`, `rt_cancel_free`, the `rt_extract` cancel parameter, `CancellationToken` on every extract method, `OperationCanceledException` | `74c968d..7abf8fb` and the phase-closing commit |
| 4. Release: CI, `deny.toml`, notices, Dependabot, README, `docs/` (release evidence, research pages), version 0.3.0, five RIDs packed and published | `698cfbf..9e346e5`, tag `v0.3.0` and the phase-closing commit |
| 5. Hardening: F-14, F-17, F-18; unit-test layout; fat-LTO release profile. F-18 is verified by the manual decoy scenario recorded in its commit, as the repo has no script test harness | `80f1120..9244db5` and the phase-closing commit |

## Open items register

None open.

## Followups

Work worth doing after the phases it depends on, not scheduled yet.

| Id | Followup | After |
| --- | --- | --- |
| F-1 | Cache one `Extractor` per distinct options value if the measured per-call `Options::build` cost matters. The core's README advises reusing one. | Phase 7 |
| F-3 | `WrongLanguage`: reachable once the crate closes its OI-4 (language detection). | trafilatura-rust OI-4 |
| F-21 | The fat-LTO profile is measured on win-x64 only. Run a `workflow_dispatch` rehearsal of `.github/workflows/release.yml` to prove the four non-host RID builds and the five-RID pack under it, and record the library size per RID. | Phase 8 |
| F-22 | `rusty_alloc` as the native allocator: the core's benchmarks show it near `mimalloc` speed at far lower memory than `mimalloc`, about 25% above the system allocator. | The binding's bench shows the system allocator is a bottleneck and the crate has matured |
