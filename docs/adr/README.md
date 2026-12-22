# Architecture decision records

Records for **this** build. The prior build's ADR-001…ADR-014 (in `reference/prior-build/`, not committed)
are inputs, not records of this implementation; ADR-014 is adopted by ADR-0002.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-source-precedence-and-evidence.md) | Source precedence and evidence rules | Accepted |
| [0002](0002-plain-adonet-data-layer.md) | Plain ADO.NET through Advansys.Data with provider dialects | Accepted |
| [0003](0003-generated-schema-from-one-model.md) | Schema generated from one C# logical model | Accepted |
| [0004](0004-database-identities.md) | Least-privilege database identities and masked reporting views | Accepted |
| [0005](0005-partitioning-and-retention.md) | Date partitioning; retention disabled until decided | Accepted |
| [0006](0006-utc-storage-local-business-day.md) | UTC storage, local business day, Africa/Cairo default | Accepted |
| [0007](0007-api-documentation-scalar.md) | API documentation: built-in OpenAPI rendered by Scalar (Mars theme) | Accepted |
| [0008](0008-in-house-mediator.md) | In-house mediator for CQRS (no MediatR) | Accepted (written after the code, 2026-12-16) |
| [0009](0009-layer-boundaries.md) | Layer boundaries for data access | Proposed (item a awaits the owner; b and c implemented, 2026-12-21) |
