# VEE, ingestion and usage rules — alignment with the functional reference

Date: 2026-12-16 (Phase B). Reference: `/index.html` (prototype `RULES0`, `RF`, `runVEE`, `estimate`,
`sumCheck`, `ingest`, `processImd`, `calcUsage`, `deliver`).

All thresholds are **PROPOSED (Q-07, Q-06)**. They are configurable per rule set (VEE) or in `mdm.app_setting`
(usage and billing).

Code:
- `backend/src/Advansys.Mdms.Domain/Vee/VeeEngine.cs`
- `backend/src/Advansys.Mdms.Domain/Vee/Estimator.cs`
- `backend/src/Advansys.Mdms.Application/Features/Ingestion/IngestionProcessor.cs`
- `backend/src/Advansys.Mdms.Domain/Usage/UsageCalculator.cs`
- `backend/src/Advansys.Mdms.Application/Features/Usage/UsageProcessor.cs`

Tests:
- `backend/tests/Advansys.Mdms.Domain.Tests/VeeEngineTests.cs`
- `backend/tests/Advansys.Mdms.Integration.Tests/ScenarioTests.cs`

## 1. Rule set (seed `database/model/MdmsModel.cs` → generated `05_seed_reference.sql`)

| Seq | Code | Applies | Severity | Locked | Stops chain | Parameters (seed) | Prototype |
|---|---|---|---|---|---|---|---|
| 10 | DEV | all | ERROR | yes | yes | — | same |
| 20 | INST | all | ERROR | yes | yes | — | same |
| 30 | UOM | all | ERROR | no | yes | — | same |
| 40 | CNT | interval | ERROR | no | yes | — (expected count = local day length: 92/96/100) | same |
| 50 | NEG | interval | WARNING | no | no | — | same |
| 60 | SPK | interval | WARNING | no | no | `factor` 8 | same |
| 70 | MISS | interval | ERROR | no | no | `maxEst` 8, `method` INTERP, `maxInterp` 4, `warnOnEst` 0 | same |
| 80 | ZERO | interval | WARNING | no | no | — | same |
| 90 | HILO | interval | WARNING | no | no | `hi` 4, `lo` 0.15 | same |
| 100 | REG | register | ERROR | no | no | `rollPct` 90 | same |
| 110 | SUM | register (message level) | WARNING | no | no | `tol` 10 | same |

Locked rules cannot be disabled (`Features/Vee/VeeAndExceptions.cs`, update-rules handler). Rule sets are
versioned: a draft is edited with a mandatory reason and then activated. Stored data keeps the version it was
validated with.

## 2. Engine behaviour

| Behaviour | Implementation | Unit test |
|---|---|---|
| Rules run in sequence order. Every rule is traced: passed / flagged / failed - stop / disabled / n/a for service / n/a for channel type / message level | `VeeEngine.ValidateInterval`, `ValidateRegister`, `Trace` | `Clean_day_is_final_and_every_rule_is_traced_in_order`, `Disabled_rule_is_traced_and_skipped`, `Service_specific_rule_is_not_applied_to_another_service` |
| DEV / INST / UOM / CNT failure: day not storable (IMD FAILED), chain stops | `IsGate` | `DEV_*`, `INST_*`, `UOM_*`, `CNT_*` |
| DST days: 92 / 100 quarter-hours accepted, 96 rejected on those days | `LocalCalendar.IntervalCount` → `ExpectedCount` | `CNT_accepts_DST_days_with_their_own_interval_count`, `CNT_wrong_interval_count_rejects` |
| NEG / SPK invalidate intervals (R); MISS then estimates them | — | `NEG_invalidates_…`, `SPK_flags_…` |
| SPK reference = per-position 7-day value, floored at average × 0.5 | `IngestionProcessor.HistoryAsync` builds `TypicalProfile` from `mdm.interval_value` | `SPK_reference_is_per_interval_position_with_half_average_floor` |
| MISS: ≤ `maxEst` bad intervals → estimate all (INTERP within `maxInterp`, else HIST); a finding only if `warnOnEst` = 1; otherwise held with MISS ERROR | — | `MISS_*` (6 tests) |
| Estimation methods INTERP / HIST / PROFILE; values clamped ≥ 0 and rounded to 3 decimals; original value kept | `Estimator.Fill(…, method, maxInterp)` | `MISS_estimation_method_is_configurable`, `EstimatorTests` |
| Quality flags V / E / D / R / P | `Quality` | throughout |
| An ERROR finding holds the day (PENDING); a WARNING passes | `Finding` uses `rule.IsError` | `A_warning_passes_but_the_same_rule_as_ERROR_holds_the_day`, `SUM_as_ERROR_holds_the_register` |
| ZERO and HILO (HILO skipped on a zero day) | — | `ZERO_*`, `HILO_*` |
| REG rollover: previous ≥ max × 90 % and current < max × 10 %; advance wraps | — | `REG_*` (4 tests) |
| SUM: \|advance − interval sum\| / interval sum × 100 > 10 % (100 % when the sum is 0; skipped when both ≤ 0) | — | `SUM_*` (3 tests) |
| Rule sets seeded before 2026-12-16 still work (legacy parameter names) | `ParamAny` fallbacks | `Legacy_parameter_names_are_still_read`, `SUM_legacy_tolerancePct_is_read` |
| "Test the rule set" returns the per-rule trace and the estimation method | `TrialChannel.Trace`, `EstimationMethod` | — (API surfaced; UI in Phase C) |

## 3. Ingestion (prototype `ingest` / `processImd`)

| Prototype rule | MDMS | Evidence |
|---|---|---|
| Malformed payload rejected with reasons | Landing rows are structurally typed (`hes` schema). Content faults are rejected by DEV / CNT / UOM with a reason in `imd.error_text` and a VEE exception | `ST:U04_…`, simulator `Malformed_*` tests |
| Same message ID again → Duplicate, ignored | Same message ID **and** same content → landing `DUPLICATE`, IMD `DUPLICATE`, interface log `DUPLICATE` | `ST:U04_…` |
| Same message ID, different content | **Deliberate difference:** treated as a CORRECTION (new version). HES resends corrections under the same message ID (simulator `CorrectionPercent`); the prototype would drop them | `IngestionProcessor` message-level decision |
| Same content for an existing meter-day (other message ID) → "Duplicate content", no new version | **Added 2026-12-16:** per-channel content hash in `imd.payload_hash`. Equal to the current measurement → IMD `DUPLICATE` "Same content as the current measurement (IMD n)"; message outcome `DUPLICATE_CONTENT` when every channel is equal | `ST:U04b_same_content_under_a_new_message_id_is_duplicate_content_and_changed_content_supersedes` |
| Changed content → version + 1, superseded exceptions closed | Version + 1; exceptions no longer raised are auto-resolved (`REPROCESSED`); still-raised ones stay open (deduplicated) | `ST:U04b_…`, `ST:U05_U06_…` |
| Reprocess keeps history | `interval_change` append-only; IMD `reprocess_count`; exceptions history | `ST:U04_…` |

## 4. Usage and billing (prototype `calcUsage` / `deliver`)

| Prototype rule | MDMS | Evidence |
|---|---|---|
| Each day uses the meter installed that day (exchange inside a period) | Per installation window (`UsageProcessor`), `usage_txn_device` lists the meters | `ST:U03_…` (exchange history), code review |
| Held / rejected / missing days → "Not eligible" | Status `HELD` with `usage_issue` per day (PENDING, MISSING, NO_DATA, ESTIMATED, NO_METER) | `ST:U09_…` |
| "Allow estimated data" switch (prototype default true) | `billing.allow_estimated` = true (PROPOSED) | `UsageCalculator` |
| Electricity: total / peak / off-peak kWh, max 15-minute kW, kVArh, average PF; water m³ | TOTAL_KWH, KWH_TOU (PEAK 17–22, OFFPEAK; `mdm.tou_period`), MAX_DEMAND_KW, TOTAL_KVARH, AVG_PF; TOTAL_M3 | `ST:U09_…` (72 kWh) |
| Idempotency key blocks a second delivery of the same period | **Added 2026-12-16:** `billing.redeliver_corrections` = false (PROPOSED default, prototype rule). A recalculated version of an already delivered period becomes `BLOCKED` with issue `DELIVERED`; manual send returns 409 `duplicate_blocked`. Set true to deliver corrections with their versioned key | `ST:U09_…` (BLOCKED, no delivery) |
| Failed deliveries retry | Outbox retry with exponential back-off, `billing.max_attempts` 8, then DEAD; manual retry | `ST:U09_…` (two 503s then ACKED) |

## 5. Known differences still open

| Item | Status |
|---|---|
| HIST uses the 7-day per-position profile, not "same weekday, 4 weeks" | PROPOSED approximation (Q-07) |
| PROFILE scales the 7-day profile shape to the average daily total; there are no class load-profile shapes in the model | PROPOSED approximation (Q-07) |
| Manual estimate (`POST /measurements/{mc}/{date}/estimate`) has no method parameter yet | Phase C (UI parity) |
| Peak window is a TOU table, not two editable hours | Phase C (settings UI) |
