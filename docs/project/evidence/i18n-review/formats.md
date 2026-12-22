# Number and date formats as rendered by the frontend

Generated 2026-12-21 by `frontend/scripts/i18n/review-packet.mjs` with the app's own functions in
`src/shared/formatting/format.ts`, display time zone `Africa/Cairo`, on Node v24.13.0 (ICU 77.1).
Browsers use their own ICU data; Chrome and Node share the CLDR source, so differences are rare but possible.

| Sample | en | ar | ur | fr | es | zh-Hans |
|---|---|---|---|---|---|---|
| formatNumber(1234567.891, 2) | `1,234,567.89` | `1,234,567.89` | `1,234,567.89` | `1 234 567,89` | `1.234.567,89` | `1,234,567.89` |
| formatPct(96.4) | `96.4%` | `96.4‎%‎` | `96.4%` | `96,4 %` | `96,4 %` | `96.4%` |
| formatDate("2026-10-29") | `Oct 29, 2026` | `29 أكتوبر 2026` | `29 اکتوبر، 2026` | `29 oct. 2026` | `29 oct 2026` | `2026年10月29日` |
| formatDate("2026-10-29", "short") | `Oct 29` | `29 أكتوبر` | `29 اکتوبر` | `29 oct.` | `29 oct` | `10月29日` |
| formatInstant 2026-04-23T22:30Z (night of the April 2026 clock change) | `Apr 24, 2026, 01:30 AM` | `24 أبريل 2026، 01:30 ص` | `24 اپریل، 2026، 01:30 AM` | `24 avr. 2026, 01:30` | `24 abr 2026, 01:30` | `2026年4月24日 01:30` |
| formatInstant 2026-10-29T21:30Z (25-hour day, 29 October 2026) | `Oct 29, 2026, 11:30 PM` | `29 أكتوبر 2026، 11:30 م` | `29 اکتوبر، 2026، 11:30 PM` | `29 oct. 2026, 23:30` | `29 oct 2026, 23:30` | `2026年10月29日 23:30` |
| formatTime 2026-12-21T08:05:09Z | `10:05:09 AM` | `10:05:09 ص` | `10:05:09 AM` | `10:05:09` | `10:05:09` | `10:05:09` |

Questions for the Arabic and Urdu reviewers (generated from the output above):
- ar: numbers render with Western digits (0–9), for example `1,234,567.89`. Is that wanted? The numbering system can be set per locale (for example `ar-u-nu-arab` or `ar-u-nu-latn`); stored values are unaffected.
- ur: numbers render with Western digits (0–9), for example `1,234,567.89`. Is that wanted? The numbering system can be set per locale (for example `ur-u-nu-arab` or `ur-u-nu-latn`); stored values are unaffected.
- Date order, month names and the AM/PM markers come from CLDR for each locale. Please confirm they read naturally.
- Times are shown in the display time zone (default Africa/Cairo); the two April and October samples show the clock-change days.
