# Core 0.3.0 and allocator measurements

Throughput, peak memory and library size for the move from trafilatura-rust 0.2.0 to 0.3.0 and from
mimalloc to the system allocator. A dated record (2026-12-30), not a description of current state.

## Builds

| Build | Commit | Core | Allocator | rustc |
| --- | --- | --- | --- | --- |
| A | `5d182ab` | 0.2.0 | mimalloc | 1.98.1 |
| B | `9e86ba7` | 0.3.0 | mimalloc | 1.101.0 |
| C | `9e86ba7` with `default = []` in `rust/Cargo.toml` (not committed) | 0.3.0 | system | 1.101.0 |

## Host

- Intel Core i7-12700H (20 logical processors, performance and efficiency cores), 64 GiB, on AC
  power, "High performance" plan. No core pinning.
- Windows x64: Windows 11 Pro 10.0.26200, .NET runtime 10.0.16, SDK 10.0.405.
- Linux x64: Docker 29.10.2 on the WSL 2 engine (kernel 6.18.58.1), no CPU or memory limit set.
  Libraries built in `rust:<version>-bookworm`, run in `mcr.microsoft.com/dotnet/sdk:10.0`
  (.NET runtime 10.0.15, glibc allocator for build C).

## Method

- Pages: the 1057 pages `scripts/corpus.ps1` fetches, read into memory before timing.
- A console program calls `Extractor.ExtractFromBytes` with default options (metadata included) on
  every page; a `TrafilaturaException` counts the page as failed. A uses the managed package at its
  own commit, B and C the one at `9e86ba7`; `net10.0`, Release.
- Each process makes 5 passes and reports the median pass. Peak memory is
  `Process.PeakWorkingSet64` on Windows and `VmHWM` on Linux, so it includes the .NET runtime and the
  151 MB of pages.
- 1 thread is a plain loop; 20 threads is `Parallel.ForEach` over an unbuffered partitioner.
- Two rounds, a fresh process per cell: A, B, C, then C, B, A. Cells read "round 1 / round 2".

Commands, run from each build's tree (the harness was throwaway and is not in the repository):

```sh
sed -i 's/^default = \["mimalloc"\]$/default = []/' rust/Cargo.toml   # build C only, before building
scripts/build.sh                                   # Windows
docker run --rm -v <tree>:/src -e CARGO_TARGET_DIR=/tmp/target rust:<version>-bookworm bash /src/scripts/build.sh
dotnet publish <harness> -c Release                # once per managed package; the staged library is copied beside it
dotnet Harness.dll 1                               # or 0 for one thread per logical processor
```

## Windows x64

| Build | Threads | Median pass, s | Peak memory, MiB | Pages failed | Library, bytes |
| --- | --- | --- | --- | --- | --- |
| A | 1 | 3.417 / 3.553 | 245 / 244 | 6 | 5,014,528 |
| B | 1 | 2.560 / 2.625 | 246 / 246 | 7 | 7,021,568 |
| C | 1 | 3.007 / 3.080 | 243 / 245 | 7 | 6,818,816 |
| A | 20 | 0.427 / 0.445 | 554 / 554 | 6 | 5,014,528 |
| B | 20 | 0.325 / 0.348 | 530 / 535 | 7 | 7,021,568 |
| C | 20 | 0.386 / 0.403 | 390 / 385 | 7 | 6,818,816 |

## Linux x64

| Build | Threads | Median pass, s | Peak memory, MiB | Pages failed | Library, bytes |
| --- | --- | --- | --- | --- | --- |
| A | 1 | 3.377 / 3.533 | 252 / 255 | 6 | 5,457,376 |
| B | 1 | 2.638 / 2.806 | 257 / 257 | 7 | 7,729,280 |
| C | 1 | 2.899 / 3.030 | 245 / 245 | 7 | 7,512,984 |
| A | 20 | 0.459 / 0.446 | 574 / 576 | 6 | 5,457,376 |
| B | 20 | 0.367 / 0.411 | 551 / 573 | 7 | 7,729,280 |
| C | 20 | 0.371 / 0.411 | 437 / 435 | 7 | 7,512,984 |

## Time differences

Change in median pass time, round 1 / round 2. Positive is slower.

| OS | Threads | C against B | B against A | C against A |
| --- | --- | --- | --- | --- |
| Windows | 1 | +17.5% / +17.3% | -25.1% / -26.1% | -12.0% / -13.3% |
| Windows | 20 | +18.8% / +15.8% | -23.9% / -21.8% | -9.6% / -9.4% |
| Linux | 1 | +9.9% / +8.0% | -21.9% / -20.6% | -14.2% / -14.2% |
| Linux | 20 | +1.1% / 0.0% | -20.0% / -7.8% | -19.2% / -7.8% |

The gate for making the system allocator the default was C no more than 20% slower than B in any
run. It holds, by 1.2 points in the closest run (Windows, 20 threads).

The pass holds for same-round pairs only. B alone differs between rounds by 7.1% (Windows, 20 threads)
and 12.0% (Linux, 20 threads), and pairing C with B from the other round reaches +24.0% (Windows,
20 threads) and +20.3% (Windows, 1 thread), both over the gate. The Linux 20-thread differences between
C and B are within that noise.

## Failed pages

A fails six pages: five with `OutputTooShort` and one empty page with `MissingDocument`. B and C fail
the same six and one more with `OutputTooShort`: `business-punk.com.fitness.html` (56,473 bytes).
The pages were listed on Windows with 1 thread; on Linux only the counts were recorded.

## `Options::build` cost

`Options::new().with_metadata(true).build()` against one `bare_extraction` of a small page
(`xinhuanet.com.c_1125597921.html`, 22,201 bytes, the 5th percentile by size of the non-empty pages),
core 0.3.0, rustc 1.101.0, release with fat LTO and one codegen unit, direct Rust calls without the
ABI. Median of 7 samples of 2000 iterations each. The timing came from a throwaway Rust program that is
not in the repository.

| OS | Allocator | Build, ns | Extraction, us | Build / extraction |
| --- | --- | --- | --- | --- |
| Windows | mimalloc | 55 | 856.5 | 0.0064% |
| Windows | system | 63 | 965.8 | 0.0066% |
| Linux | mimalloc | 49 | 809.7 | 0.0061% |
| Linux | system | 54 | 886.1 | 0.0061% |
