# ADR-0006 UTC storage, local business day, Africa/Cairo default

Status: Accepted · Date: 2026-12-10

## Decision
- Every timestamp column ends in `_utc` and holds UTC (`timestamptz(3)`, `datetime2(3)`, `TIMESTAMP(3)`).
- `read_date` columns hold the local business date of the configured zone (`mdm.app_setting display.time_zone`,
  default `Africa/Cairo`).
- `Domain.Time.LocalCalendar` converts local dates to UTC half-open ranges. A non-existent local midnight
  (Egypt springs forward at 00:00) starts the day at the transition; an ambiguous midnight uses its first occurrence.
  Interval counts follow day length (92 / 96 / 100 quarter-hours).
- Correctness depends on the host's time-zone data (Q-10); tests assert the 2026 Egypt transitions.

## Consequences
Daily totals and reports must use `LocalCalendar`, never `date(utc)`. Containers need current tzdata/ICU.
