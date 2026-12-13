# Evidence — local run for publish pack (2026-12-13)

Companion to [ADV-MDMS-Local-Run-and-Publish-Pack.md](../../ADV-MDMS-Local-Run-and-Publish-Pack.md).
Only results from this session. Host: Windows 11 Enterprise 10.0.26200, .NET SDK 10.0.300, Docker 29.10.1.

| # | Check | Exit / HTTP | Result |
|---|---|---|---|
| 1 | `dotnet build Advansys.Mdms.slnx` | 0 | PASS (0 warnings) |
| 2 | `dotnet test` Advansys.Data.Tests | 0 | PASS 40/40 |
| 3 | `dotnet test` Domain.Tests | 0 | PASS 12/12 |
| 4 | `dotnet test` Database.Tests | 0 | PASS 37/37 |
| 5 | `dotnet test` HesSim.Tests | 0 | PASS 40/40 |
| 6 | frontend `typecheck` / `test` / `locale:parity` | 0 | PASS 15 Vitest + parity |
| 7 | `dbtool check` | 0 | PASS |
| 8 | `dbtool verify` on `mdms_sim` | 0 | PASS 40/40 |
| 9 | HES `5080` live/ready/status + start/stop | 200 | PASS |
| 10 | API `5237` live/ready/openapi/docs | 200 | PASS |
| 11 | Worker `5090` live/ready (loops beating) | 200 | PASS |
| 12 | MockBilling `5183` live | 200 | PASS (started this session) |
| 13 | Frontend `5175` sign-in → dashboard | 200 | PASS (mock UI; brand still Nour) |

`mdms_sim` catalog sample: schema `0.2.0-m1b`, ~2011 `hes.meter`, ~5070 `hes.read_batch` (status NEW at probe time).
