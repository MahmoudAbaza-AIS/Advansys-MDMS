# Sequence diagrams (MDMS-30)

Status: describes the working tree of this build on 2026-12-21. Behaviour follows the source files named in each
section. Proposals that depend on open decisions are marked with their Q-number.

Contents:

1. [Ingestion and VEE](#1-ingestion-and-vee)
2. [Exception resolution](#2-exception-resolution)
3. [Usage calculation and billing delivery with retry and idempotency](#3-usage-calculation-and-billing-delivery-with-retry-and-idempotency)
4. [Master-data import](#4-master-data-import)
5. [Authentication: local JWT](#5-authentication-local-jwt)
6. [Authentication: OIDC with PKCE](#6-authentication-oidc-with-pkce)
7. [Simulated command with four-eyes approval](#7-simulated-command-with-four-eyes-approval)
8. [Archive before drop](#8-archive-before-drop)

## 1. Ingestion and VEE

Sources: `hes-simulator/src/Advansys.HesSim.Service/Data/HesStore.cs`,
`backend/src/Advansys.Mdms.Worker/Loops.cs` (`IngestionLoop`),
`backend/src/Advansys.Mdms.Application/Features/Ingestion/IngestionProcessor.cs`,
`backend/src/Advansys.Mdms.Domain/Vee/VeeEngine.cs`.

```mermaid
sequenceDiagram
    autonumber
    participant HES as HES simulator (login mdms_hes)
    participant L as hes.read_batch, hes.interval_read, hes.register_read
    participant W as Worker IngestionLoop
    participant P as IngestionProcessor
    participant V as VeeEngine
    participant M as Schema mdm

    HES->>L: Insert message, interval rows and register rows (status NEW)
    loop every poll
        W->>L: Claim up to ingest.claim_batch_size NEW rows (SKIP LOCKED / READPAST), set PICKED
        W->>M: Load ACTIVE VEE rule set (cached 30 s)
        W->>L: Ensure partitions around read_date
        loop each claimed message, own transaction
            W->>P: ProcessAsync(batch id, read_date)
            P->>L: Read message, intervals, registers
            P->>P: Compute payload hash
            P->>M: Look up batch_ref in mdm.inbound_message
            alt batch_ref not seen
                P->>M: Record inbound message as NEW, or LATE when is_late
            else same landing row sent back by a user
                P->>P: Outcome REPROCESS
            else same batch_ref and same payload hash
                P->>M: IMD rows DUPLICATE, interface log DUPLICATE
                P->>L: Status DUPLICATE
            else same batch_ref, different payload hash
                P->>P: Outcome CORRECTION (new version)
            end
            P->>M: Find device, measuring components and installation active on read_date
            loop interval channels
                P->>V: ValidateInterval(active rules, received intervals, history)
                V-->>P: Outcome, qualities, estimates, findings
                P->>M: Write IMD, measurement_day, interval_value (bulk), exceptions, change history
            end
            loop register channels
                P->>V: ValidateRegister(active rules, value, previous value, dial maximum, interval total)
                P->>M: Write IMD, register_value, exceptions
            end
            Note over P,M: Manual edits are kept when a message is resent (KEPT_EDIT)
            P->>M: Interface log IF-01 or IF-02: ACCEPTED, HELD, REJECTED or DUPLICATE
            P->>L: Status PROCESSED
            alt processing throws
                W->>L: Roll back; status NEW for retry, or ERROR when attempt_count reaches ingest.max_attempts
            end
        end
    end
```

VEE rule order, severities and parameters are proposals (Q-07). Details:
[vee-and-ingestion-rules.md](../technical/vee-and-ingestion-rules.md).

## 2. Exception resolution

Sources: `backend/src/Advansys.Mdms.Application/Features/Vee/VeeAndExceptions.cs`,
`backend/src/Advansys.Mdms.Application/Features/Measurements/Measurements.cs`,
`frontend/src/features/exceptions/`.

```mermaid
sequenceDiagram
    autonumber
    actor DQA as Data quality analyst
    participant UI as Exceptions screen
    participant API as MDMS API
    participant Med as Mediator
    participant H as Exception handler
    participant DB as Schema mdm

    DQA->>UI: Open exception
    UI->>API: GET /api/v1/exceptions/{id}
    API-->>UI: Exception, status, row version
    opt assign
        DQA->>UI: Assign to a user
        UI->>API: POST /api/v1/exceptions/assign (permission exc.assign)
        API->>DB: Set assignee, status ASSIGNED
    end
    DQA->>UI: Choose action START, COMMENT, RESOLVE, WAIVE, CLOSE or REOPEN
    UI->>API: POST /api/v1/exceptions/{id}/actions (permission exc.work), with row version
    API->>Med: ExceptionAction
    Med->>Med: Check permission and validate action and resolution
    Med->>H: Handle in a transaction
    H->>DB: Read exception
    alt row version differs
        H-->>API: Concurrency conflict
    else transition not allowed for current status
        H-->>API: 409 invalid_transition
    else RESOLVE with ACCEPTED or REJECTED
        H->>Med: AcceptDay or RejectDay for the whole measurement day
        Med->>DB: Update day and its open exceptions
    else RESOLVE with REPROCESSED
        H->>Med: Reprocess the landing message of the IMD
        Med->>DB: Landing row set back to NEW for the worker
    else RESOLVE with ESTIMATED and missing intervals
        H->>Med: EstimateIntervals
        Med->>DB: Estimated values, quality E, change history
    else other actions
        H->>DB: Update status: START to IN_PROGRESS, RESOLVE to RESOLVED, WAIVE to WAIVED, CLOSE to CLOSED, REOPEN to OPEN
    end
    H->>DB: Append exception_history
    Med->>DB: Write audit record and commit
    API-->>UI: New status
```

Allowed resolutions for `RESOLVE`: `ESTIMATED`, `EDITED`, `ACCEPTED`, `NO_ACTION`, `REJECTED`, `REPROCESSED`,
`REJECTED_AT_SOURCE`. `REJECTED` and `REJECTED_AT_SOURCE` need a reason. `COMMENT` and `WAIVE` need a note.
`NO_ACTION` is refused while the measurement day is `PENDING`. Statuses: `OPEN`, `ASSIGNED`, `IN_PROGRESS`,
`RESOLVED`, `WAIVED`, `CLOSED`.

## 3. Usage calculation and billing delivery with retry and idempotency

Sources: `backend/src/Advansys.Mdms.Application/Features/Usage/UsageApi.cs`, `UsageProcessor.cs`, `UsageBulk.cs`,
`backend/src/Advansys.Mdms.Domain/Usage/UsageCalculator.cs`, `backend/src/Advansys.Mdms.Worker/Loops.cs`,
`backend/src/Advansys.Mdms.MockBilling/Program.cs`. The billing contract is a proposal (Q-06).

```mermaid
sequenceDiagram
    autonumber
    actor BIL as Billing user
    participant API as MDMS API
    participant DB as Schema mdm
    participant U as Worker UsageLoop
    participant B as Worker BillingLoop
    participant R as Billing receiver (mock billing in test)

    BIL->>API: POST /api/v1/usage/requests (permission usage.run)
    API->>DB: Insert usage_request, status NEW
    U->>DB: Claim up to 5 NEW requests, status PICKED
    loop each selected service point
        U->>DB: Read installations, interval values, measurement days, TOU periods
        U->>U: UsageCalculator.Calculate (billing.allow_estimated)
        alt result identical to latest version
            U->>U: No new transaction
        else changed
            U->>DB: Insert usage_txn version n+1, key {sp}|{start}|{end}|v{n+1}, status CALCULATED or HELD
            U->>DB: Previous version SUPERSEDED; its PENDING outbox rows CANCELLED
            opt auto queue and CALCULATED
                U->>DB: Queue to billing_outbox, or BLOCKED if period already DELIVERED and billing.redeliver_corrections = false
            end
        end
    end
    U->>DB: usage_request status DONE
    opt manual queue
        BIL->>API: POST /api/v1/usage/{id}/queue or /api/v1/usage/queue-all (permission out.send)
        API->>DB: Insert billing_outbox PENDING with payload and idempotency key
    end
    loop while BillingBaseUrl is set
        B->>DB: Claim up to 20 due PENDING outbox rows, status SENDING
        B->>R: POST /api/billing/determinants with Idempotency-Key, X-Correlation-ID, optional X-Api-Key
        alt first time for this key
            R->>R: Store receipt in receipts.jsonl
            R-->>B: 201 with receiptId
        else key already applied
            R-->>B: 200 with original receiptId, replay = true
        else simulated outage or server error
            R-->>B: 503 or 5xx
        else client error
            R-->>B: 4xx
        end
        alt success
            B->>DB: Outbox ACKED with ack_ref; usage_txn DELIVERED
        else permanent 4xx (except 408 and 429) or attempts reach billing.max_attempts
            B->>DB: Outbox DEAD; usage_txn FAILED
        else transient failure
            B->>DB: Outbox PENDING; next attempt after min(300, 5 × 2^(attempt_count − 1)) seconds
        end
        B->>DB: Interface log IF-04
    end
    opt retry failed deliveries
        BIL->>API: POST /api/v1/outbox/{id}/retry or /api/v1/outbox/retry-all
        API->>DB: Outbox row back to PENDING
    end
```

## 4. Master-data import

Sources: `backend/src/Advansys.Mdms.Application/Features/MasterData/Intake.cs`, `MasterDataStore.cs`,
`backend/src/Advansys.Mdms.Application/Features/Ingestion/HesProcessors.cs` (commissioning).

```mermaid
sequenceDiagram
    autonumber
    actor OPS as Operations user
    participant UI as Imports screen
    participant API as MDMS API
    participant I as Import handler
    participant S as MasterDataStore
    participant DB as Schema mdm
    participant CIS as CIS / asset register
    participant HES as HES commissioning (hes.commissioning)

    opt download template
        UI->>API: GET /api/v1/imports/templates/{type}?format=csv|xlsx
        API-->>UI: Template file
    end
    OPS->>UI: Choose type ACCOUNT, SERVICE_POINT, DEVICE or INSTALL and upload .csv or .xlsx (max 10 MB)
    UI->>API: POST /api/v1/imports (multipart, permission import.run)
    API->>I: RunImport in a transaction
    I->>DB: Insert import_job, status RUNNING
    alt file cannot be read
        I->>DB: import_error row 0; job FAILED
    else header misses required columns
        I->>DB: import_error row 1 with missing columns; all rows failed
    else rows readable
        loop each row
            I->>I: Validate fields
            alt valid
                I->>S: Upsert account, service point, device or installation
                S->>DB: Insert or update; result CREATED, UPDATED or UNCHANGED
            else invalid
                I->>DB: import_error with row number, field and message
            end
        end
        I->>DB: Job status DONE, PARTIAL or FAILED with counts
    end
    I->>DB: Audit IMPORT_RUN
    API-->>UI: Job with per-row errors

    CIS->>API: POST /api/v1/sync/master-data (permission sync.write, max 5000 items)
    API->>S: Accounts, service points, devices, installations in dependency order
    API-->>CIS: Per-item outcome CREATED, UPDATED, UNCHANGED or REJECTED

    HES->>DB: hes.commissioning row
    Note over HES,DB: Worker HesLoop creates the device from the commissioning notice
```

## 5. Authentication: local JWT

Sources: `backend/src/Advansys.Mdms.Application/Features/Auth/Auth.cs`,
`backend/src/Advansys.Mdms.Api/Hosting/Security.cs`, `frontend/src/features/auth/`.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Web application
    participant API as MDMS API
    participant DB as Schema mdm

    UI->>API: GET /api/v1/auth/config
    API-->>UI: mode = Jwt
    U->>UI: Enter user name and password
    UI->>API: POST /api/v1/auth/login
    API->>DB: Read mdm.app_user
    alt unknown, inactive or not LOCAL
        API->>DB: Audit LOGIN_FAILED
        API-->>UI: 401 invalid_credentials
    else locked
        API-->>UI: 423 locked
    else wrong password
        API->>DB: failed_login_count + 1; lock 15 minutes at 5 failures; audit LOGIN_FAILED
        API-->>UI: 401 invalid_credentials
    else correct
        API->>DB: Reset failures, set last_login_utc
        API->>API: Issue HMAC-SHA256 access token (AccessTokenMinutes)
        API->>DB: Store hash of refresh token with family id (RefreshTokenHours); audit LOGIN
        API-->>UI: Access token, refresh token, user, roles, permissions
    end
    UI->>API: Requests with Authorization: Bearer access token
    API->>API: Validate signature, issuer, audience
    API->>DB: Resolve LOCAL user, roles and permissions (cached 15 s)
    API-->>UI: Response or 403 with missing permission
    UI->>API: POST /api/v1/auth/refresh
    alt refresh token already revoked
        API->>DB: Revoke whole token family; audit TOKEN_REUSE
        API-->>UI: 401 invalid_token
    else valid
        API->>DB: Revoke old token, store new token in same family
        API-->>UI: New access and refresh tokens
    end
    UI->>API: POST /api/v1/auth/logout
    API->>DB: Revoke token family; audit LOGOUT
```

## 6. Authentication: OIDC with PKCE

Sources: `frontend/src/features/auth/oidc.ts`, `backend/src/Advansys.Mdms.Api/Program.cs`,
`backend/src/Advansys.Mdms.Api/Hosting/Security.cs` (`UserResolver`).

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Web application
    participant IDP as Identity provider
    participant API as MDMS API
    participant DB as Schema mdm

    UI->>API: GET /api/v1/auth/config
    API-->>UI: mode = Oidc, authority, clientId, scopes
    U->>UI: Sign in with identity provider
    UI->>IDP: GET {authority}/.well-known/openid-configuration
    IDP-->>UI: authorization_endpoint, token_endpoint, end_session_endpoint
    UI->>UI: Create code verifier and state; store them in sessionStorage
    UI->>IDP: Redirect to authorization endpoint: response_type=code, code_challenge (S256), state, redirect_uri /auth/callback
    U->>IDP: Authenticate
    IDP-->>UI: Redirect to /auth/callback with code and state
    UI->>UI: Check state matches
    UI->>IDP: POST token_endpoint: grant_type=authorization_code, code, code_verifier, client_id
    IDP-->>UI: Access token, refresh token, id token (kept in memory)
    UI->>API: Requests with Authorization: Bearer access token
    API->>IDP: Read OIDC metadata and signing keys from Authority
    API->>API: Validate token; audience in {Audience, ClientId, account}
    API->>DB: Find user by UsernameClaim
    alt user unknown
        API->>DB: Create SSO user without roles (assumption, Q-16)
    end
    alt user active and auth_source SSO
        API->>DB: Load roles and permissions
        API-->>UI: Response
    else otherwise
        API-->>UI: Not authorised
    end
    UI->>IDP: Refresh with grant_type=refresh_token when needed
    UI->>IDP: Logout through end_session_endpoint when supported
```

Local Keycloak for testing is available through the Compose profile `oidc`.

## 7. Simulated command with four-eyes approval

Sources: `backend/src/Advansys.Mdms.Application/Features/Operations/EventsAndCommands.cs`,
`backend/src/Advansys.Mdms.Application/Features/Ingestion/HesProcessors.cs`,
`hes-simulator/src/Advansys.HesSim.Service/Services/CommandExecutor.cs`. Commands are simulated; no real device is
contacted.

```mermaid
sequenceDiagram
    autonumber
    actor R as Requester
    actor A as Approver (different user)
    participant API as MDMS API
    participant DB as mdm.remote_command
    participant W as Worker HesLoop
    participant L as hes.command_request
    participant S as HES simulator CommandExecutor

    R->>API: POST /api/v1/commands (permission cmd.request): meter, type, reason
    alt type DISCONNECT or RECONNECT
        API->>DB: Insert, status PENDING_APPROVAL, requires_approval = true, expires after command.expiry_minutes
        A->>API: POST /api/v1/commands/{id}/approve (permission cmd.approve), row version
        alt approver is the requester
            API-->>A: 409 four_eyes
        else expired
            API-->>A: 409 expired
        else
            API->>DB: Status APPROVED, approved_by; audit COMMAND_APPROVED
        end
        opt reject instead
            A->>API: POST /api/v1/commands/{id}/reject with reason
            API->>DB: Status REJECTED
        end
    else type ON_DEMAND_READ or TIME_SYNC
        API->>DB: Insert, status APPROVED
    end
    W->>DB: Expire PENDING_APPROVAL or APPROVED commands past expires_at_utc: EXPIRED
    W->>DB: Read APPROVED commands
    W->>L: Insert command request, status NEW
    W->>DB: Status DISPATCHED
    S->>L: Claim NEW commands
    S->>S: Execute against simulated fleet; FailurePercent fail with COMM_FAILURE
    S->>L: Status EXECUTED, FAILED or EXPIRED with result
    W->>L: Read finished results not yet taken
    W->>DB: Status EXECUTED, FAILED or EXPIRED with result code and text
    opt cancel before dispatch
        R->>API: POST /api/v1/commands/{id}/cancel
        API->>DB: Status CANCELLED
    end
```

## 8. Archive before drop

Sources: `backend/src/Advansys.Mdms.Application/Features/Operations/ArchiveJob.cs`,
`backend/src/Advansys.Mdms.Infrastructure/Data/PartitionArchiveStore.cs`,
`backend/src/Advansys.Mdms.Worker/Loops.cs` (`ArchiveLoop`), `backend/src/Advansys.Mdms.Application/Features/Admin/Admin.cs`.

Retention periods are undecided (Q-05). All ten retention policies are seeded disabled with no period.

```mermaid
sequenceDiagram
    autonumber
    actor ADM as Administrator
    participant API as MDMS API
    participant DB as Database
    participant W as Worker ArchiveLoop
    participant J as ArchiveJob
    participant FS as Archive directory

    ADM->>API: PUT /api/v1/admin/retention/{table} (permission admin.settings): keepDays, isEnabled
    API->>DB: Update mdm.retention_policy (enabling requires a period)
    loop every ArchiveIntervalSeconds
        W->>J: RunAsync(directory, ArchiveAllowDrop)
        J->>DB: Read enabled policies with keep_days
        alt no enabled policy
            J-->>W: Skipped; nothing changes
        else
            J->>DB: Take archive lock
            J->>DB: List partitions of each table
            loop partitions whose whole range is older than today − keep_days
                J->>DB: Read mdm.partition_archive history
                alt no VERIFIED archive
                    J->>DB: Insert archive row RUNNING
                    J->>FS: Write partition rows to temporary JSON-lines file (repeatable read)
                    J->>DB: Compare exported rows with partition row count
                    J->>FS: Rename to final file; compute SHA-256
                    J->>DB: Status WRITTEN with file, row count, checksum
                    J->>FS: Read file back; compare checksum and line count
                    alt verification matches
                        J->>DB: Status VERIFIED
                    else any error
                        J->>DB: Status FAILED; nothing deleted
                    end
                end
                alt archive VERIFIED and ArchiveAllowDrop = true
                    J->>FS: Check file exists and still matches checksum and row count
                    J->>DB: Check partition row count unchanged
                    alt checks pass and provider is PostgreSQL
                        J->>DB: mdm.drop_archived_partition (refuses without VERIFIED archive); status DROPPED
                    else provider cannot drop
                        J->>DB: Note: archived and verified, data left in place
                    else check fails
                        J->>DB: Note: drop refused, data left in place
                    end
                else ArchiveAllowDrop = false
                    J->>J: Keep partition
                end
            end
            J->>DB: Release archive lock
        end
    end
```

Failed archives are retried after one hour. Interrupted `RUNNING` or `WRITTEN` rows older than one hour are marked
`FAILED`. Oracle partition discovery is not implemented.
