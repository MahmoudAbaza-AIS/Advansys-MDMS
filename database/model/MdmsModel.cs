// Advansys MDMS logical data model: the single source for generated DDL, seed data, grants,
// partition setup, data dictionary and ERD. Change this file, then run:
//   dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate
// Never edit files under database/generated or docs/database by hand.
//
// STATUS: COMPLETE for M1 (increment B): HES landing, reference data, master data, measurements, VEE,
// exceptions, events and commands, usage and billing outbox, interfaces and operations, security, audit. Source for table and column definitions: ADV-MDMS-M1-Architecture-and-Database-Design.docx,
// Appendix B (secondary, generated document; see docs/project/source-inventory.md).
// Items marked ASSUMPTION are reversible choices recorded in docs/project/open-decisions.md.
namespace Advansys.Mdms.DbModel;

/// <summary>Defines the MDMS logical model.</summary>
public static class MdmsModel
{
    /// <summary>Model version written to mdm.schema_version.</summary>
    public const string Version = "0.2.0-m1b";

    private static readonly string[] ServiceTypes = ["E", "W"];
    private static readonly string[] Qualities = ["V", "E", "D", "R", "P"];
    private static readonly string[] ChannelKinds = ["I", "S"];
    private static readonly string[] CustomerClasses = ["R", "C", "I", "G"];
    private static readonly string[] Sources = ["MANUAL", "IMPORT", "API"];

    /// <summary>Builds the model.</summary>
    public static Model Build()
    {
        var m = new Model(Version);
        Operations(m);
        HesLanding(m);
        Reference(m);
        MasterData(m);
        Measurements(m);
        Security(m);
        Vee(m);
        EventsAndCommands(m);
        UsageAndBilling(m);
        InterfacesAndOperations(m);
        Audit(m);
        RetentionRegistry(m);
        ModelValidator.Validate(m);
        return m;
    }

    private static void Operations(Model m)
    {
        m.Table("mdm", "schema_version", "Operations", "Installed model versions. Written by the setup identity only; the application reads it at start-up.")
            .Int("version_no", desc: "Sequential installation number.")
            .Text("model_version", 40, desc: "Logical model version (MdmsModel.Version).")
            .Text("provider", 12, desc: "Database provider the scripts were generated for.")
            .Text("script_hash", 64, desc: "SHA-256 of the applied script set, to detect hand-edited scripts.")
            .Utc("applied_at_utc", defaultNow: true)
            .Text("applied_by", 64, desc: "Database login that ran the installation.")
            .Pk("version_no")
            .AppReadOnly();
    }

    private static void HesLanding(Model m)
    {
        const string A = "HES landing area";
        m.Table("hes", "meter", A, "Meter fleet as known by the head-end system (simulated): communication address, relay state, last contact.")
            .Id()
            .Text("meter_no", 32, desc: "Meter number; matches mdm.device.meter_no.")
            .Text("serial_no", 40, desc: "Manufacturer serial number.")
            .Code("service_type", 1, ServiceTypes, desc: "E = electricity, W = water.")
            .Text("manufacturer", 60)
            .Text("model", 60)
            .Text("firmware", 30, nullable: true)
            .Text("comm_address", 64, nullable: true, desc: "Network address of the meter or its communication module.")
            .Code("comm_status", 10, ["ONLINE", "OFFLINE"], def: "ONLINE")
            .Code("relay_state", 12, ["CONNECTED", "DISCONNECTED", "NONE"], def: "CONNECTED", desc: "Supply relay state, changed by simulated remote commands.")
            .Utc("last_contact_utc", nullable: true)
            .Utc("created_at_utc", defaultNow: true)
            .Unique("meter_no")
            .Unique("serial_no")
            .NoAppDelete();

        m.Table("hes", "read_batch", A, "One inbound message: one meter, one measurement day, one or more channels. The worker claims rows with status NEW.")
            .Id("Surrogate key.", "read_date")
            .Text("batch_ref", 64, desc: "Message ID from the source. Repeats are accepted here; MDMS detects duplicates.")
            .Code("source_system", 16, ["HES_SIM", "HES", "UPLOAD", "MANUAL", "API", "MIGRATION"], def: "HES_SIM")
            .Text("meter_no", 32)
            .Date("read_date", desc: "Local business date the readings belong to (partition key).")
            .Utc("sent_at_utc", nullable: true, desc: "Time the source sent the message.")
            .Utc("received_at_utc", defaultNow: true)
            .SmallInt("channel_count", def: 0)
            .Text("payload_hash", 64, nullable: true, desc: "SHA-256 of the normalised payload, for duplicate-content detection.")
            .Bool("is_late", false, "True when received after the normal collection window.")
            .Bool("is_resend", false, "True when the source flags the message as a resend or correction.")
            .Code("status", 10, ["NEW", "PICKED", "PROCESSED", "REJECTED", "DUPLICATE", "ERROR"], def: "NEW", desc: "Processing status.")
            .SmallInt("attempt_count", def: 0, desc: "Claims so far; rows over the limit go to ERROR.")
            .Text("picked_by", 64, nullable: true, desc: "Worker instance that claimed the row.")
            .Utc("picked_at_utc", nullable: true, desc: "Claim time; claims older than the stale limit are released.")
            .Utc("processed_at_utc", nullable: true)
            .Text("error_text", 1000, nullable: true)
            .Text("corr_id", 40, desc: "Unique per delivered message; carried through IMD, measurements and logs.")
            .Index("claim", "status", "received_at_utc")
            .Index("ref", "batch_ref")
            .Index("meter", "meter_no", "read_date")
            .PartitionBy("read_date", PartitionGrain.Month)
            .NoAppDelete();

        m.Table("hes", "interval_read", A, "Raw interval values of a read batch, exactly as received.")
            .BigInt("batch_id", logicalRef: "hes.read_batch")
            .Date("read_date", desc: "Partition key, equal to the batch read_date.")
            .Text("channel_code", 16)
            .Text("uom_code", 10)
            .SmallInt("seq_no", desc: "Interval number within the local day, from 1.")
            .Utc("interval_start_utc")
            .SmallInt("interval_minutes")
            .Decimal("value", 14, 4, nullable: true, desc: "Null when the source sent no value.")
            .Int("status_flags", def: 0, desc: "Head-end quality bits (power fail, clock adjusted, meter estimated).")
            .Pk("batch_id", "read_date", "channel_code", "seq_no")
            .PartitionBy("read_date", PartitionGrain.Day)
            .NoAppDelete();

        m.Table("hes", "register_read", A, "Raw register (cumulative) readings of a read batch.")
            .BigInt("batch_id", logicalRef: "hes.read_batch")
            .Date("read_date")
            .Text("channel_code", 16)
            .Text("uom_code", 10)
            .Utc("read_at_utc")
            .Decimal("value", 18, 6, nullable: true)
            .Int("status_flags", def: 0)
            .Pk("batch_id", "read_date", "channel_code")
            .PartitionBy("read_date", PartitionGrain.Month)
            .NoAppDelete();

        m.Table("hes", "device_event", A, "Events reported by meters (outage, restore, tamper, leak, ...). The worker claims rows with status NEW.")
            .Id()
            .Text("event_ref", 64, desc: "Event ID from the source; unique.")
            .Text("meter_no", 32)
            .Code("event_code", 24, EventCodes)
            .Code("severity", 8, Severities, def: "INFO")
            .Utc("occurred_at_utc")
            .Utc("received_at_utc", defaultNow: true)
            .Text("details", 1000, nullable: true)
            .Code("status", 10, LandingStatuses, def: "NEW")
            .SmallInt("attempt_count", def: 0)
            .Text("picked_by", 64, nullable: true)
            .Utc("picked_at_utc", nullable: true)
            .Utc("processed_at_utc", nullable: true)
            .Text("error_text", 1000, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Unique("event_ref")
            .Index("claim", "status", "received_at_utc")
            .NoAppDelete();

        m.Table("hes", "commissioning", A, "New meters announced by the head-end before MDMS knows them. The worker creates them as devices in stock (source HES).")
            .Id()
            .Text("meter_no", 32)
            .Text("serial_no", 40)
            .Code("service_type", 1, ServiceTypes)
            .Text("device_config_code", 20, nullable: true, desc: "Configuration code; defaulted from the service type when absent.")
            .Text("manufacturer", 60)
            .Text("model", 60)
            .Text("firmware", 30, nullable: true)
            .Text("comm_address", 64, nullable: true)
            .Utc("commissioned_at_utc")
            .Utc("received_at_utc", defaultNow: true)
            .Code("status", 10, LandingStatuses, def: "NEW")
            .SmallInt("attempt_count", def: 0)
            .Text("picked_by", 64, nullable: true)
            .Utc("picked_at_utc", nullable: true)
            .Utc("processed_at_utc", nullable: true)
            .Text("error_text", 1000, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Index("claim", "status", "received_at_utc")
            .NoAppDelete();

        m.Table("hes", "command_request", A, "Approved simulated remote commands written by MDMS for the head-end (simulator) to execute. Never sent to real devices.")
            .Id()
            .Text("command_ref", 40, desc: "Equals mdm.remote_command.command_no.")
            .BigInt("mdm_command_id", logicalRef: "mdm.remote_command")
            .Text("meter_no", 32)
            .Code("command_type", 20, CommandTypes)
            .Utc("requested_at_utc", defaultNow: true)
            .Utc("expires_at_utc", nullable: true)
            .Code("status", 10, ["NEW", "PICKED", "EXECUTED", "FAILED", "EXPIRED"], def: "NEW")
            .Text("picked_by", 64, nullable: true)
            .Utc("picked_at_utc", nullable: true)
            .Utc("executed_at_utc", nullable: true)
            .Text("result_code", 20, nullable: true)
            .Text("result_text", 1000, nullable: true)
            .Text("result_batch_ref", 64, nullable: true, desc: "Read batch produced by an on-demand read.")
            .Bool("result_taken", false, "True once MDMS has copied the result to mdm.remote_command.")
            .Text("corr_id", 40, nullable: true)
            .Unique("command_ref")
            .Index("claim", "status", "requested_at_utc")
            .NoAppDelete();

        m.Table("hes", "sim_run", A, "Runs of the HES simulator (feed, back-fill, scenarios), for traceability of generated test data.")
            .Id()
            .Code("run_type", 10, ["FEED", "BACKFILL", "SCENARIO", "COMMISSION", "MIGRATION"])
            .Text("scenario", 40, nullable: true)
            .Utc("started_at_utc", defaultNow: true)
            .Utc("stopped_at_utc", nullable: true)
            .Int("meter_count")
            .Int("seed")
            .Decimal("defect_pct", 5, 2)
            .Text("defect_types", 300, nullable: true)
            .BigInt("messages_sent", def: 0)
            .Text("started_by", 64, nullable: true)
            .NoAppDelete();
    }

    private static void Reference(Model m)
    {
        const string A = "Reference and configuration";
        m.Table("mdm", "uom", A, "Units of measure.")
            .Text("code", 10)
            .Text("name", 60)
            .Code("dimension", 12, ["ENERGY", "REACTIVE", "POWER", "VOLUME", "FLOW", "OTHER"])
            .SmallInt("decimals", def: 3)
            .Pk("code")
            .Row(["code"], ("code", "kWh"), ("name", "Kilowatt-hour"), ("dimension", "ENERGY"), ("decimals", 3))
            .Row(["code"], ("code", "Wh"), ("name", "Watt-hour"), ("dimension", "ENERGY"), ("decimals", 0))
            .Row(["code"], ("code", "kvarh"), ("name", "Kilovar-hour"), ("dimension", "REACTIVE"), ("decimals", 3))
            .Row(["code"], ("code", "varh"), ("name", "Var-hour"), ("dimension", "REACTIVE"), ("decimals", 0))
            .Row(["code"], ("code", "m3"), ("name", "Cubic metre"), ("dimension", "VOLUME"), ("decimals", 3))
            .Row(["code"], ("code", "L"), ("name", "Litre"), ("dimension", "VOLUME"), ("decimals", 0));

        m.Table("mdm", "district", A, "Districts used to group service points. Utility-specific; not seeded.")
            .Id()
            .Text("code", 20)
            .Text("name", 80)
            .Text("governorate", 80)
            .Bool("is_active", true)
            .Unique("code");

        m.Table("mdm", "tariff", A, "Tariff codes passed to billing. Rates are owned by billing, not MDMS. Utility-specific; not seeded.")
            .Text("code", 20)
            .Text("name", 100)
            .Code("service_type", 1, ServiceTypes)
            .Bool("is_active", true)
            .Pk("code");

        // ASSUMPTION A-03: configuration and channel codes below are placeholders consistent with the
        // simulator guide (15-minute active/reactive energy + register for electricity; hourly volume +
        // register for water). The original HTML simulator, which would define them, is not available.
        m.Table("mdm", "device_config", A, "Meter configurations: which measuring channels a meter type carries.")
            .Id()
            .Text("code", 20)
            .Text("name", 100)
            .Code("service_type", 1, ServiceTypes)
            .Bool("is_active", true)
            .Utc("created_at_utc", defaultNow: true)
            .Unique("code")
            .Row(["code"], ("code", "ELEC-1P"), ("name", "Electricity single-phase, 15-minute"), ("service_type", "E"))
            .Row(["code"], ("code", "ELEC-3P"), ("name", "Electricity three-phase, 15-minute"), ("service_type", "E"))
            .Row(["code"], ("code", "WATER"), ("name", "Water, hourly"), ("service_type", "W"));

        var cc = m.Table("mdm", "config_channel", A, "Channel definitions of a configuration.")
            .Id()
            .BigInt("device_config_id")
            .Text("channel_code", 16)
            .Text("measurement_type", 60)
            .Text("uom_code", 10)
            .Code("channel_kind", 1, ChannelKinds, desc: "I = interval, S = scalar register.")
            .SmallInt("interval_minutes", nullable: true, desc: "5, 15, 30 or 60 for interval channels.")
            .Decimal("dial_max", 18, 6, nullable: true, desc: "Register maximum before rollover.")
            .SmallInt("sort_no", def: 0)
            .Fk("device_config_id", "mdm.device_config")
            .Fk("uom_code", "mdm.uom", "code")
            .Unique("device_config_id", "channel_code")
            .Rule("interval", "(channel_kind = 'I' AND interval_minutes IN (5, 15, 30, 60)) OR (channel_kind = 'S' AND interval_minutes IS NULL)");
        foreach (var cfg in new[] { "ELEC-1P", "ELEC-3P" })
        {
            cc.Row(["device_config_id", "channel_code"], ("device_config_id", Cfg(cfg)), ("channel_code", "E_AI"), ("measurement_type", "Active energy import"), ("uom_code", "kWh"), ("channel_kind", "I"), ("interval_minutes", 15), ("sort_no", 1));
            cc.Row(["device_config_id", "channel_code"], ("device_config_id", Cfg(cfg)), ("channel_code", "E_RI"), ("measurement_type", "Reactive energy import"), ("uom_code", "kvarh"), ("channel_kind", "I"), ("interval_minutes", 15), ("sort_no", 2));
            cc.Row(["device_config_id", "channel_code"], ("device_config_id", Cfg(cfg)), ("channel_code", "E_AI_REG"), ("measurement_type", "Active energy import register"), ("uom_code", "kWh"), ("channel_kind", "S"), ("dial_max", 999999.999m), ("sort_no", 3));
        }

        cc.Row(["device_config_id", "channel_code"], ("device_config_id", Cfg("WATER")), ("channel_code", "W_VOL"), ("measurement_type", "Volume"), ("uom_code", "m3"), ("channel_kind", "I"), ("interval_minutes", 60), ("sort_no", 1));
        cc.Row(["device_config_id", "channel_code"], ("device_config_id", Cfg("WATER")), ("channel_code", "W_VOL_REG"), ("measurement_type", "Volume register"), ("uom_code", "m3"), ("channel_kind", "S"), ("dial_max", 99999.999m), ("sort_no", 2));

        m.Table("mdm", "tou_schedule", A, "Time-of-use schedules that split consumption into billing periods. Utility-specific; one PROPOSED example is seeded.")
            .Id()
            .Text("code", 20)
            .Text("name", 100)
            .Code("service_type", 1, ServiceTypes)
            .Bool("is_active", true)
            .Unique("code")
            .Row(["code"], ("code", "TOU-E-EXAMPLE"), ("name", "Example peak/off-peak (PROPOSED, not a utility tariff)"), ("service_type", "E"));

        m.Table("mdm", "tou_period", A, "Periods of a time-of-use schedule, in local minutes from midnight.")
            .Id()
            .BigInt("tou_schedule_id")
            .Text("period_code", 20)
            .Text("name", 60)
            .SmallInt("start_minute")
            .SmallInt("end_minute")
            .SmallInt("day_mask", def: 127, desc: "Weekday bitmask, Sunday = 1 ... Saturday = 64.")
            .Fk("tou_schedule_id", "mdm.tou_schedule")
            .Unique("tou_schedule_id", "period_code", "start_minute")
            .Rule("minutes", "start_minute >= 0 AND end_minute <= 1440 AND start_minute < end_minute")
            .Row(["tou_schedule_id", "period_code", "start_minute"], ("tou_schedule_id", Tou("TOU-E-EXAMPLE")), ("period_code", "OFFPEAK"), ("name", "Off-peak"), ("start_minute", 0), ("end_minute", 1020))
            .Row(["tou_schedule_id", "period_code", "start_minute"], ("tou_schedule_id", Tou("TOU-E-EXAMPLE")), ("period_code", "PEAK"), ("name", "Peak"), ("start_minute", 1020), ("end_minute", 1320))
            .Row(["tou_schedule_id", "period_code", "start_minute"], ("tou_schedule_id", Tou("TOU-E-EXAMPLE")), ("period_code", "OFFPEAK"), ("name", "Off-peak"), ("start_minute", 1320), ("end_minute", 1440));

        m.Table("mdm", "interface_def", A, "Interface inventory IF-01 to IF-05 (names from Arch §3.1; protocols per this build).")
            .Text("code", 10)
            .Text("name", 100)
            .Code("direction", 8, ["INBOUND", "OUTBOUND", "TWO_WAY"])
            .Text("source_name", 100)
            .Text("target_name", 100)
            .Text("protocol", 60)
            .Bool("is_active", true)
            .Pk("code")
            .Row(["code"], ("code", "IF-01"), ("name", "Electricity HES readings, events, commissioning, commands"), ("direction", "TWO_WAY"), ("source_name", "Electricity HES (simulator in test)"), ("target_name", "MDMS"), ("protocol", "SQL landing schema hes"))
            .Row(["code"], ("code", "IF-02"), ("name", "Water HES readings, events, commissioning, commands"), ("direction", "TWO_WAY"), ("source_name", "Water HES (simulator in test)"), ("target_name", "MDMS"), ("protocol", "SQL landing schema hes"))
            .Row(["code"], ("code", "IF-03"), ("name", "Master-data synchronisation"), ("direction", "INBOUND"), ("source_name", "CIS / asset register"), ("target_name", "MDMS"), ("protocol", "REST /api/v1/sync, CSV/XLSX import"))
            .Row(["code"], ("code", "IF-04"), ("name", "Usage and billing determinants"), ("direction", "OUTBOUND"), ("source_name", "MDMS"), ("target_name", "Billing (mock in test)"), ("protocol", "REST via outbox (contract Q-06)"))
            .Row(["code"], ("code", "IF-05"), ("name", "Single sign-on"), ("direction", "INBOUND"), ("source_name", "Identity provider"), ("target_name", "MDMS"), ("protocol", "OIDC"));

        m.Table("mdm", "app_setting", A,"Settings that administrators change at run time (deployment settings stay in configuration files).")
            .Text("setting_key", 100)
            .Text("setting_value", 2000)
            .Code("value_type", 10, ["STRING", "INT", "DECIMAL", "BOOL", "JSON"], def: "STRING")
            .Text("description", 500, nullable: true)
            .Text("updated_by", 64, nullable: true)
            .Utc("updated_at_utc", nullable: true)
            .Pk("setting_key")
            .Row(["setting_key"], ("setting_key", "display.time_zone"), ("setting_value", "Africa/Cairo"), ("value_type", "STRING"), ("description", "IANA business and display time zone; local days and reports follow it."))
            .Row(["setting_key"], ("setting_key", "ingest.claim_batch_size"), ("setting_value", "100"), ("value_type", "INT"), ("description", "Landing messages a worker claims per poll (implementation default, adjustable)."))
            .Row(["setting_key"], ("setting_key", "ingest.stale_claim_minutes"), ("setting_value", "10"), ("value_type", "INT"), ("description", "Claims older than this are released for another worker (implementation default, adjustable)."))
            .Row(["setting_key"], ("setting_key", "ingest.max_attempts"), ("setting_value", "5"), ("value_type", "INT"), ("description", "Claims after which a landing message goes to ERROR (implementation default, adjustable)."))
            .Row(["setting_key"], ("setting_key", "vee.max_estimate_gap"), ("setting_value", "4"), ("value_type", "INT"), ("description", "Informational only, not read by the engine: estimation limits are the MISS rule parameters maxEst and maxInterp of the active rule set (Q-07)."))
            .Row(["setting_key"], ("setting_key", "billing.max_attempts"), ("setting_value", "8"), ("value_type", "INT"), ("description", "Delivery attempts before an outbox row becomes DEAD (implementation default)."))
            .Row(["setting_key"], ("setting_key", "billing.allow_estimated"), ("setting_value", "true"), ("value_type", "BOOL"), ("description", "PROPOSED (Q-06): whether estimated intervals may be billed."))
            .Row(["setting_key"], ("setting_key", "billing.redeliver_corrections"), ("setting_value", "false"), ("value_type", "BOOL"), ("description", "PROPOSED (Q-06): false = once a period is delivered, a recalculated version of the same service point and period is BLOCKED (prototype idempotency rule); true = deliver it as a correction with its own versioned key."))
            .Row(["setting_key"], ("setting_key", "command.expiry_minutes"), ("setting_value", "60"), ("value_type", "INT"), ("description", "Minutes after which an unapproved or undispatched simulated command expires (implementation default)."));

        m.Table("mdm", "retention_policy", A, "Retention and archiving per partitioned table. Destructive retention is disabled by default; periods are undecided (SRS OD-09, Q-05) and left NULL.")
            .Text("table_name", 60)
            .Int("keep_days", nullable: true, desc: "Days kept online. NULL until the utility decides the period (SRS OD-09, Q-05).")
            .Code("partition_grain", 5, ["DAY", "MONTH", "NONE"])
            .Bool("archive_before_drop", true, "Partitions are archived, and the archive recorded, before any drop.")
            .Bool("is_enabled", false, "Retention runs only when enabled and keep_days is set.")
            .Text("updated_by", 64, nullable: true)
            .Utc("updated_at_utc", nullable: true)
            .Pk("table_name")
            .Rule("enabled", "is_enabled = {false} OR keep_days IS NOT NULL");

        m.Table("mdm", "partition_archive", A, "Archive records. A partition may be dropped only after a row here reaches VERIFIED for it; a failed archive never leads to deletion.")
            .Id()
            .Text("table_name", 60)
            .Text("partition_name", 60)
            .Date("range_from")
            .Date("range_to")
            .Code("status", 10, ["RUNNING", "WRITTEN", "VERIFIED", "FAILED", "DROPPED", "RESTORED"], def: "RUNNING")
            .Text("archive_uri", 500, nullable: true, desc: "Where the archive file was written.")
            .BigInt("row_count", nullable: true)
            .Text("checksum_sha256", 64, nullable: true)
            .Text("error_text", 1000, nullable: true)
            .Utc("started_at_utc", defaultNow: true)
            .Utc("finished_at_utc", nullable: true)
            .Text("started_by", 64)
            .Index("tbl", "table_name", "range_from")
            .NoAppDelete();
    }

    private static void MasterData(Model m)
    {
        const string A = "Master data";
        m.Table("mdm", "account", A, "Customer account reference used for billing outputs. Holds personal data.")
            .Id()
            .Text("account_no", 20)
            .Text("customer_name", 200, desc: "Customer or business name.", sensitivity: Sensitivity.Pii)
            .Text("phone", 30, nullable: true, sensitivity: Sensitivity.Pii)
            .Text("email", 200, nullable: true, sensitivity: Sensitivity.Pii)
            .Code("customer_class", 1, CustomerClasses, def: "R", desc: "R residential, C commercial, I industrial, G government.")
            .Code("status", 10, ["ACTIVE", "INACTIVE", "CLOSED"], def: "ACTIVE")
            .Code("source", 10, Sources, def: "MANUAL")
            .Audited()
            .Unique("account_no")
            .ReaderAccess(ReaderAccess.Masked);

        m.Table("mdm", "service_point", A, "Location where electricity or water is supplied.")
            .Id()
            .Text("sp_no", 32)
            .Code("service_type", 1, ServiceTypes)
            .Code("premise_class", 1, CustomerClasses, def: "R")
            .BigInt("district_id")
            .Text("address_line", 300, sensitivity: Sensitivity.Pii)
            .Decimal("latitude", 9, 6, nullable: true, sensitivity: Sensitivity.Pii)
            .Decimal("longitude", 9, 6, nullable: true, sensitivity: Sensitivity.Pii)
            .Text("tariff_code", 20)
            .BigInt("account_id", nullable: true)
            .Code("status", 16, ["PENDING_INSTALL", "ACTIVE", "INACTIVE"], def: "PENDING_INSTALL")
            .Code("source", 10, Sources, def: "MANUAL")
            .Audited()
            .Fk("district_id", "mdm.district")
            .Fk("tariff_code", "mdm.tariff", "code")
            .Fk("account_id", "mdm.account")
            .Unique("sp_no")
            .ReaderAccess(ReaderAccess.Masked);

        m.Table("mdm", "device", A, "Electricity or water meter.")
            .Id()
            .Text("meter_no", 32)
            .Code("service_type", 1, ServiceTypes)
            .BigInt("device_config_id")
            .Text("manufacturer", 60)
            .Text("model", 60)
            .Text("serial_no", 40)
            .Text("firmware", 30, nullable: true)
            .Code("status", 10, ["IN_STOCK", "INSTALLED", "REMOVED", "FAULTY", "RETIRED"], def: "IN_STOCK")
            .Code("source", 10, ["MANUAL", "IMPORT", "API", "HES"], def: "MANUAL")
            .Utc("commissioned_at_utc", nullable: true)
            .Audited()
            .Fk("device_config_id", "mdm.device_config")
            .Unique("meter_no")
            .Unique("serial_no");

        m.Table("mdm", "measuring_component", A, "One measurement channel of one meter, created from its configuration.")
            .Id()
            .BigInt("device_id")
            .BigInt("config_channel_id")
            .Text("mc_code", 50, desc: "Meter number + '.' + channel code.")
            .Text("channel_code", 16)
            .Text("uom_code", 10)
            .Code("channel_kind", 1, ChannelKinds)
            .SmallInt("interval_minutes", nullable: true)
            .Decimal("dial_max", 18, 6, nullable: true)
            .Bool("is_active", true)
            .Fk("device_id", "mdm.device")
            .Fk("config_channel_id", "mdm.config_channel")
            .Fk("uom_code", "mdm.uom", "code")
            .Unique("mc_code")
            .Unique("device_id", "channel_code");

        m.Table("mdm", "install_event", A, "Installation of a meter at a service point for an effective period; decides which meter serves a service point on any day.")
            .Id()
            .BigInt("device_id")
            .BigInt("service_point_id")
            .Code("event_type", 10, ["INSTALL", "EXCHANGE"], def: "INSTALL")
            .Utc("effective_from_utc")
            .Utc("effective_to_utc", nullable: true, desc: "Null while installed. Exclusive end.")
            .Text("install_reason", 200, nullable: true)
            .Text("removal_reason", 200, nullable: true)
            .BigInt("replaced_device_id", nullable: true, desc: "Meter replaced by this one in an exchange.")
            .Decimal("start_read", 18, 6, nullable: true)
            .Decimal("end_read", 18, 6, nullable: true)
            .Audited()
            .Fk("device_id", "mdm.device")
            .Fk("service_point_id", "mdm.service_point")
            .Fk("replaced_device_id", "mdm.device")
            .Index("device", "device_id", "effective_from_utc")
            .Index("sp", "service_point_id", "effective_from_utc")
            .Rule("period", "effective_to_utc IS NULL OR effective_to_utc > effective_from_utc");
    }

    private static void Measurements(Model m)
    {
        const string A = "Measurement data";
        m.Table("mdm", "inbound_message", A, "Registry of message IDs already received; makes ingestion idempotent across partitions.")
            .Text("batch_ref", 64)
            .Utc("first_seen_utc", defaultNow: true)
            .BigInt("hes_batch_id", logicalRef: "hes.read_batch")
            .Date("read_date")
            .Text("payload_hash", 64, nullable: true)
            .Code("outcome", 12, ["NEW", "LATE", "DUPLICATE", "CORRECTION", "REPROCESS"])
            .Pk("batch_ref")
            .NoAppDelete();

        m.Table("mdm", "imd", A, "Initial measurement data: one channel-day taken from a read batch, with its processing status. Preserves lineage to the landing message.")
            .Id("Surrogate key.", "read_date")
            .BigInt("hes_batch_id", logicalRef: "hes.read_batch")
            .Date("read_date")
            .Text("batch_ref", 64)
            .Text("corr_id", 40, nullable: true)
            .Text("source_system", 16)
            .Text("meter_no", 32)
            .Text("channel_code", 16)
            .BigInt("device_id", nullable: true, desc: "Null when the meter is unknown.", logicalRef: "mdm.device")
            .BigInt("mc_id", nullable: true, logicalRef: "mdm.measuring_component")
            .Text("uom_code", 10)
            .Code("channel_kind", 1, ChannelKinds)
            .Code("status", 10, ["RECEIVED", "VALID", "HELD", "FAILED", "DUPLICATE"], def: "RECEIVED")
            .Text("error_text", 1000, nullable: true)
            .Text("payload_hash", 64, nullable: true)
            .Utc("received_at_utc", defaultNow: true)
            .Utc("processed_at_utc", nullable: true)
            .Int("rule_set_version", nullable: true)
            .SmallInt("measurement_version", nullable: true)
            .SmallInt("reprocess_count", def: 0)
            .Index("batch", "hes_batch_id")
            .Index("mc", "mc_id", "read_date")
            .PartitionBy("read_date", PartitionGrain.Month)
            .NoAppDelete();

        m.Table("mdm", "measurement_day", A, "Header of one measuring component for one local day: status, version, totals and quality counts. Doubles as the daily-totals table.")
            .Id("Surrogate key.", "read_date")
            .BigInt("mc_id")
            .Date("read_date")
            .Code("channel_kind", 1, ChannelKinds)
            .Code("status", 10, ["FINAL", "PENDING", "REJECTED"], def: "FINAL")
            .SmallInt("version_no", def: 1)
            .BigInt("imd_id", nullable: true, logicalRef: "mdm.imd")
            .Decimal("total_value", 18, 6, nullable: true, desc: "Sum of intervals, or register advance for scalar channels.")
            .SmallInt("interval_count", def: 0)
            .SmallInt("missing_count", def: 0)
            .SmallInt("estimated_count", def: 0)
            .SmallInt("edited_count", def: 0)
            .SmallInt("rejected_count", def: 0)
            .Code("est_method", 10, ["INTERP", "HIST", "PROFILE"], nullable: true)
            .Int("rule_set_version", nullable: true)
            .Bool("is_rollover", false)
            .Utc("finalized_at_utc", nullable: true)
            .Utc("updated_at_utc", nullable: true)
            .Text("updated_by", 64, nullable: true)
            .Fk("mc_id", "mdm.measuring_component")
            .Unique("mc_id", "read_date")
            .PartitionBy("read_date", PartitionGrain.Month)
            .NoAppDelete();

        m.Table("mdm", "interval_value", A, "Final interval values: one row per measuring component per interval. Kept lean: the largest table.")
            .BigInt("mc_id", logicalRef: "mdm.measuring_component")
            .Utc("interval_start_utc")
            .Decimal("value", 14, 4, nullable: true)
            .Code("quality", 1, Qualities, def: "V", desc: "V validated, E estimated, D edited, R rejected/invalid, P pending.")
            .Pk("mc_id", "interval_start_utc")
            .PartitionBy("interval_start_utc", PartitionGrain.Day)
            .NoAppDelete();

        m.Table("mdm", "interval_change", A, "History of every change to an interval value (estimate, edit, correction, accept, reject). Keeps the original value; append-only.")
            .Id("Surrogate key.", "interval_start_utc")
            .BigInt("mc_id", logicalRef: "mdm.measuring_component")
            .Utc("interval_start_utc")
            .Date("read_date")
            .SmallInt("version_no", desc: "measurement_day.version_no created by this change.")
            .Code("change_type", 10, ["ESTIMATE", "EDIT", "CORRECTION", "KEPT_EDIT", "ACCEPT", "REJECT"])
            .Decimal("old_value", 14, 4, nullable: true)
            .Decimal("new_value", 14, 4, nullable: true)
            .Code("old_quality", 1, Qualities, nullable: true)
            .Code("new_quality", 1, Qualities, nullable: true)
            .Code("est_method", 10, ["INTERP", "HIST", "PROFILE"], nullable: true)
            .Text("reason", 500, nullable: true)
            .Text("changed_by", 64)
            .Utc("changed_at_utc", defaultNow: true)
            .Text("corr_id", 40, nullable: true)
            .Index("mc", "mc_id", "read_date")
            .PartitionBy("interval_start_utc", PartitionGrain.Month)
            .AppendOnly();

        m.Table("mdm", "register_value", A, "Final register readings, one per measuring component per local day.")
            .BigInt("mc_id", logicalRef: "mdm.measuring_component")
            .Date("read_date")
            .Utc("read_at_utc")
            .Decimal("value", 18, 6, nullable: true)
            .Code("quality", 1, Qualities, def: "V")
            .SmallInt("version_no", def: 1)
            .BigInt("imd_id", nullable: true, logicalRef: "mdm.imd")
            .Bool("is_rollover", false)
            .Decimal("original_value", 18, 6, nullable: true, desc: "Value as first received, kept when the value is edited.")
            .Pk("mc_id", "read_date")
            .PartitionBy("read_date", PartitionGrain.Month)
            .NoAppDelete();
    }

    private static void Vee(Model m)
    {
        const string A = "VEE and exceptions";
        var rs = m.Table("mdm", "vee_rule_set", A, "Versioned VEE rule sets. Exactly one is ACTIVE; stored data keeps the version it was validated with.")
            .Id()
            .Int("version_no")
            .Code("status", 10, ["DRAFT", "ACTIVE", "RETIRED"], def: "DRAFT")
            .Text("change_reason", 500, nullable: true)
            .Text("created_by", 64)
            .Utc("created_at_utc", defaultNow: true)
            .Utc("activated_at_utc", nullable: true)
            .Text("activated_by", 64, nullable: true)
            .Int("row_version", def: 0)
            .Unique("version_no")
            .NoAppDelete()
            .Row(["version_no"], ("version_no", 1), ("status", "ACTIVE"), ("change_reason", "Initial rule set. PROPOSED order and parameters (Q-07): from the User Guide rule list (secondary); not agreed."), ("created_by", "system"));

        var rule = m.Table("mdm", "vee_rule", A, "A rule within a rule set: order, scope, severity and JSON parameters.")
            .Id()
            .BigInt("rule_set_id")
            .Text("rule_code", 10)
            .Text("name", 100)
            .Text("description", 500, nullable: true)
            .SmallInt("sequence_no")
            .Code("service_type", 1, ["A", "E", "W"], def: "A", desc: "A both, E electricity, W water.")
            .Code("channel_kind", 1, ["A", "I", "S"], def: "A", desc: "A all, I interval, S register.")
            .Code("severity", 8, ["ERROR", "WARNING"])
            .Bool("is_enabled", true)
            .Bool("is_locked", false, "Locked rules guard data integrity and cannot be disabled.")
            .Bool("stops_chain", false, "When the rule fails, later rules are not run for the channel-day.")
            .Json("params", desc: "Rule parameters.")
            .Fk("rule_set_id", "mdm.vee_rule_set")
            .Unique("rule_set_id", "rule_code");
        foreach (var r in VeeRules)
        {
            rule.Row(
                ["rule_set_id", "rule_code"],
                ("rule_set_id", new SeedLookup("mdm.vee_rule_set", "id", "version_no", "1")),
                ("rule_code", r.Code), ("name", r.Name), ("description", r.Description), ("sequence_no", r.Seq),
                ("service_type", "A"), ("channel_kind", r.Kind), ("severity", r.Severity), ("is_enabled", true),
                ("is_locked", r.Locked), ("stops_chain", r.Stops), ("params", r.Params));
        }

        m.Table("mdm", "vee_exception", A, "Work item raised by a VEE or processing rule. Blocking exceptions hold the measurement day as PENDING.")
            .Id()
            .Text("exception_no", 20)
            .Text("rule_code", 10)
            .Code("severity", 8, ["ERROR", "WARNING"])
            .Code("status", 12, ["OPEN", "ASSIGNED", "IN_PROGRESS", "RESOLVED", "WAIVED", "CLOSED"], def: "OPEN")
            .Bool("is_blocking", false)
            .BigInt("device_id", nullable: true)
            .Text("meter_no", 32)
            .BigInt("mc_id", nullable: true, logicalRef: "mdm.measuring_component")
            .BigInt("service_point_id", nullable: true)
            .Date("read_date")
            .BigInt("imd_id", nullable: true, logicalRef: "mdm.imd")
            .BigInt("measurement_day_id", nullable: true, logicalRef: "mdm.measurement_day")
            .Text("message", 500)
            .Text("detail", 1000, nullable: true)
            .BigInt("assigned_to_user_id", nullable: true)
            .Int("rule_set_version", nullable: true)
            .Utc("resolved_at_utc", nullable: true)
            .Code("resolution_code", 20, ["ESTIMATED", "EDITED", "ACCEPTED", "REPROCESSED", "WAIVED", "NO_ACTION", "REJECTED", "REJECTED_AT_SOURCE"], nullable: true)
            .Text("resolution_note", 1000, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Audited()
            .Fk("device_id", "mdm.device")
            .Fk("service_point_id", "mdm.service_point")
            .Fk("assigned_to_user_id", "mdm.app_user")
            .Unique("exception_no")
            .Index("status", "status", "severity", "created_at_utc")
            .Index("mc", "mc_id", "read_date")
            .NoAppDelete();

        m.Table("mdm", "exception_history", A, "Every action on an exception: create, assign, start, comment, resolve, waive, close. Append-only.")
            .Id()
            .BigInt("exception_id")
            .Text("action", 30)
            .Text("from_status", 12, nullable: true)
            .Text("to_status", 12, nullable: true)
            .Text("note", 1000, nullable: true)
            .BigInt("user_id", nullable: true)
            .Text("username", 64)
            .Utc("at_utc", defaultNow: true)
            .Fk("exception_id", "mdm.vee_exception")
            .Index("exc", "exception_id", "at_utc")
            .AppendOnly();
    }

    private static void EventsAndCommands(Model m)
    {
        const string A = "Device events and remote commands";
        m.Table("mdm", "device_event", A, "Meter events taken over from the head-end, for review and acknowledgement.")
            .Id()
            .BigInt("device_id", nullable: true)
            .Text("meter_no", 32)
            .BigInt("hes_event_id", logicalRef: "hes.device_event")
            .Text("event_ref", 64)
            .Code("event_code", 24, EventCodes)
            .Code("severity", 8, Severities)
            .Utc("occurred_at_utc")
            .Utc("received_at_utc", defaultNow: true)
            .Text("details", 1000, nullable: true)
            .Code("status", 12, ["NEW", "ACKNOWLEDGED", "CLOSED"], def: "NEW")
            .Text("acknowledged_by", 64, nullable: true)
            .Utc("acknowledged_at_utc", nullable: true)
            .Text("ack_note", 500, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Int("row_version", def: 0)
            .Fk("device_id", "mdm.device")
            .Unique("event_ref")
            .Index("meter", "meter_no", "occurred_at_utc")
            .Index("status", "status", "severity", "occurred_at_utc")
            .NoAppDelete();

        m.Table("mdm", "remote_command", A, "Simulated remote command requested in MDMS. Disconnect and reconnect need a second person to approve (four-eyes rule enforced by CHECK).")
            .Id()
            .Text("command_no", 40)
            .BigInt("device_id")
            .Text("meter_no", 32)
            .Code("command_type", 20, CommandTypes)
            .Text("reason", 500)
            .Code("status", 16, ["PENDING_APPROVAL", "APPROVED", "REJECTED", "DISPATCHED", "EXECUTED", "FAILED", "EXPIRED", "CANCELLED"], def: "PENDING_APPROVAL")
            .Bool("requires_approval", true)
            .BigInt("requested_by_user_id")
            .Text("requested_by", 64)
            .Utc("requested_at_utc", defaultNow: true)
            .BigInt("approved_by_user_id", nullable: true)
            .Text("approved_by", 64, nullable: true)
            .Utc("approved_at_utc", nullable: true)
            .Text("rejected_reason", 500, nullable: true)
            .Utc("dispatched_at_utc", nullable: true)
            .Utc("completed_at_utc", nullable: true)
            .Text("result_code", 20, nullable: true)
            .Text("result_text", 1000, nullable: true)
            .Utc("expires_at_utc")
            .Text("corr_id", 40, nullable: true)
            .Int("row_version", def: 0)
            .Fk("device_id", "mdm.device")
            .Fk("requested_by_user_id", "mdm.app_user")
            .Fk("approved_by_user_id", "mdm.app_user")
            .Unique("command_no")
            .Index("status", "status", "requested_at_utc")
            .Rule("four_eyes", "approved_by_user_id IS NULL OR approved_by_user_id <> requested_by_user_id")
            .NoAppDelete();
    }

    private static void UsageAndBilling(Model m)
    {
        const string A = "Usage and billing";
        m.Table("mdm", "usage_request", A, "Usage calculation requested through the API and executed by the worker (usage never runs inside the API).")
            .Id()
            .Text("request_no", 20)
            .BigInt("service_point_id", nullable: true, desc: "One service point, or null for every active service point of the service type.")
            .Code("service_type", 1, ServiceTypes, nullable: true)
            .Date("period_start")
            .Date("period_end")
            .Bool("auto_queue", true, "Queue CALCULATED results to the billing outbox automatically.")
            .Code("status", 10, ["NEW", "PICKED", "DONE", "FAILED"], def: "NEW")
            .SmallInt("attempt_count", def: 0)
            .Text("picked_by", 64, nullable: true)
            .Utc("picked_at_utc", nullable: true)
            .Text("requested_by", 64)
            .Utc("requested_at_utc", defaultNow: true)
            .Utc("finished_at_utc", nullable: true)
            .Int("txn_count", def: 0)
            .Int("held_count", def: 0)
            .Text("error_text", 1000, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Unique("request_no")
            .Index("claim", "status", "requested_at_utc")
            .Rule("period", "period_end >= period_start")
            .NoAppDelete();

        m.Table("mdm", "usage_txn", A,"Usage calculation for one service point and period. A recalculation creates a new version and supersedes the previous one.")
            .Id()
            .Text("txn_no", 20)
            .BigInt("service_point_id")
            .BigInt("account_id", nullable: true)
            .Code("service_type", 1, ServiceTypes)
            .Date("period_start")
            .Date("period_end", desc: "Inclusive last local day.")
            .Code("status", 16, ["CALCULATED", "HELD", "QUEUED", "DELIVERED", "FAILED", "SUPERSEDED", "BLOCKED"], def: "CALCULATED", desc: "HELD = not eligible for billing; reasons in usage_issue. BLOCKED = the same period was already delivered (billing.redeliver_corrections = false).")
            .Text("idempotency_key", 120, desc: "service point | period start | period end | version; sent to billing.")
            .SmallInt("version_no", def: 1)
            .BigInt("tou_schedule_id", nullable: true)
            .Bool("allow_estimated", true)
            .Int("estimated_count", def: 0)
            .Int("edited_count", def: 0)
            .Int("missing_count", def: 0)
            .Int("issue_count", def: 0)
            .Utc("calculated_at_utc", defaultNow: true)
            .Text("calculated_by", 64)
            .BigInt("superseded_by_id", nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Fk("service_point_id", "mdm.service_point")
            .Fk("account_id", "mdm.account")
            .Fk("tou_schedule_id", "mdm.tou_schedule")
            .Unique("txn_no")
            .Unique("idempotency_key")
            .Index("sp", "service_point_id", "period_start")
            .Rule("period", "period_end >= period_start")
            .NoAppDelete();

        m.Table("mdm", "usage_determinant", A, "Calculated quantities of a usage transaction (total, per TOU period, max demand, reactive, power factor, volume).")
            .Id()
            .BigInt("usage_txn_id")
            .Text("determinant_code", 20)
            .Text("uom_code", 10, nullable: true)
            .Decimal("quantity", 18, 6, nullable: true)
            .Text("tou_period_code", 20, nullable: true)
            .SmallInt("sort_no", def: 0)
            .Fk("usage_txn_id", "mdm.usage_txn")
            .NoAppDelete();

        m.Table("mdm", "usage_issue", A, "Reasons a usage transaction is held, one per day or condition.")
            .Id()
            .BigInt("usage_txn_id")
            .Date("issue_date", nullable: true)
            .Code("issue_code", 20, ["MISSING", "PENDING", "ESTIMATED", "NO_METER", "NO_DATA", "DELIVERED"])
            .Text("message", 300)
            .Fk("usage_txn_id", "mdm.usage_txn")
            .NoAppDelete();

        m.Table("mdm", "usage_txn_device", A, "Meters used in a usage period, including meters exchanged during it.")
            .Id()
            .BigInt("usage_txn_id")
            .BigInt("device_id")
            .Date("from_date")
            .Date("to_date")
            .Fk("usage_txn_id", "mdm.usage_txn")
            .Fk("device_id", "mdm.device")
            .NoAppDelete();

        m.Table("mdm", "billing_outbox", A, "Determinants waiting for delivery to billing. The worker claims PENDING rows whose next attempt is due and posts them with the idempotency key.")
            .Id()
            .BigInt("usage_txn_id")
            .Text("idempotency_key", 120)
            .Json("payload", nullable: false)
            .Code("status", 10, ["PENDING", "SENDING", "ACKED", "FAILED", "DEAD", "CANCELLED"], def: "PENDING")
            .SmallInt("attempt_count", def: 0)
            .Utc("next_attempt_utc", nullable: true)
            .Text("picked_by", 64, nullable: true)
            .Utc("picked_at_utc", nullable: true)
            .Text("last_error", 1000, nullable: true)
            .Text("ack_ref", 60, nullable: true, desc: "Receipt from billing.")
            .Text("corr_id", 40, nullable: true)
            .Utc("created_at_utc", defaultNow: true)
            .Utc("sent_at_utc", nullable: true)
            .Utc("acked_at_utc", nullable: true)
            .Fk("usage_txn_id", "mdm.usage_txn")
            .Unique("idempotency_key")
            .Index("claim", "status", "next_attempt_utc")
            .NoAppDelete();
    }

    private static void InterfacesAndOperations(Model m)
    {
        const string A = "Interfaces and operations";
        m.Table("mdm", "interface_message", A, "Log of every interface message with correlation ID and outcome.")
            .Id("Surrogate key.", "created_at_utc")
            .Text("interface_code", 10)
            .Text("message_ref", 64, nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Code("direction", 1, ["I", "O"], desc: "I inbound, O outbound.")
            .Code("outcome", 12, ["ACCEPTED", "HELD", "REJECTED", "DUPLICATE", "SENT", "DELIVERED", "FAILED", "DEAD", "INFO"])
            .Text("entity_type", 30, nullable: true)
            .Text("entity_ref", 64, nullable: true)
            .Text("error_text", 1000, nullable: true)
            .Text("actor", 64, nullable: true)
            .Utc("created_at_utc", defaultNow: true)
            .Index("corr", "corr_id")
            .Index("ref", "interface_code", "message_ref")
            .PartitionBy("created_at_utc", PartitionGrain.Month)
            .AppendOnly();

        m.Table("mdm", "import_job", A, "Master-data import from CSV or XLSX.")
            .Id()
            .Text("job_no", 20)
            .Code("import_type", 16, ["ACCOUNT", "SERVICE_POINT", "DEVICE", "INSTALL"])
            .Code("file_format", 4, ["CSV", "XLSX"])
            .Text("file_name", 260)
            .Code("status", 10, ["QUEUED", "RUNNING", "DONE", "PARTIAL", "FAILED"], def: "QUEUED")
            .Int("total_rows", def: 0)
            .Int("ok_rows", def: 0)
            .Int("created_rows", def: 0)
            .Int("updated_rows", def: 0)
            .Int("unchanged_rows", def: 0)
            .Int("failed_rows", def: 0)
            .Text("created_by", 64)
            .Utc("created_at_utc", defaultNow: true)
            .Utc("finished_at_utc", nullable: true)
            .Text("corr_id", 40, nullable: true)
            .Unique("job_no")
            .NoAppDelete();

        m.Table("mdm", "import_error", A, "Row-level errors of an import job.")
            .Id()
            .BigInt("import_job_id")
            .Int("row_no")
            .Text("field_name", 60, nullable: true)
            .Text("message", 500)
            .Fk("import_job_id", "mdm.import_job")
            .NoAppDelete();

        m.Table("mdm", "migration_batch", A, "Historical data loads from a legacy system, with reconciliation results (SRS OD-11, scope Q-12).")
            .Id()
            .Text("batch_no", 20)
            .Text("source_name", 100)
            .Date("period_from")
            .Date("period_to")
            .Code("status", 10, ["QUEUED", "RUNNING", "DONE", "FAILED"], def: "QUEUED")
            .BigInt("rows_loaded", def: 0)
            .BigInt("rows_rejected", def: 0)
            .Code("recon_status", 12, ["PENDING", "MATCHED", "MISMATCH"], def: "PENDING")
            .Text("recon_note", 2000, nullable: true)
            .Text("created_by", 64)
            .Utc("created_at_utc", defaultNow: true)
            .Utc("finished_at_utc", nullable: true)
            .Unique("batch_no")
            .NoAppDelete();

        m.Table("mdm", "job_run", A, "Runs of background jobs (ingestion loops, partition maintenance, archive, billing delivery).")
            .Id()
            .Text("job_name", 60)
            .Text("worker_id", 64, nullable: true)
            .Utc("started_at_utc", defaultNow: true)
            .Utc("finished_at_utc", nullable: true)
            .Code("status", 10, ["RUNNING", "OK", "FAILED"], def: "RUNNING")
            .BigInt("items_processed", def: 0)
            .Text("error_text", 2000, nullable: true)
            .Index("job", "job_name", "started_at_utc");
    }

    private static void Audit(Model m)
    {
        const string A = "Security";
        m.Table("mdm", "audit_log", A, "Append-only audit trail of data-changing and security actions. Each row carries a SHA-256 hash chained to the previous row of its chain; the application may only insert.")
            .Id("Surrogate key.", "occurred_at_utc")
            .Utc("occurred_at_utc", defaultNow: true)
            .BigInt("user_id", nullable: true)
            .Text("username", 64)
            .Text("role_codes", 200, nullable: true)
            .Text("action", 60)
            .Text("entity_type", 40)
            .Text("entity_id", 64, nullable: true)
            .Json("before_data")
            .Json("after_data")
            .Text("note", 1000, nullable: true)
            .Text("client_ip", 45, nullable: true, sensitivity: Sensitivity.Pii)
            .Text("corr_id", 40, nullable: true)
            .Text("chain_id", 40, desc: "Hash chain of the writing process; parallel writers never fork a chain.")
            .BigInt("chain_seq", desc: "Position in the chain, from 1.")
            .Text("prev_hash", 64, nullable: true, desc: "row_hash of the previous row in the chain; null for the first.")
            .Text("row_hash", 64, desc: "SHA-256 over the row content and prev_hash.")
            .Unique("chain_id", "chain_seq", "occurred_at_utc")
            .Index("entity", "entity_type", "entity_id")
            .Index("user", "username", "occurred_at_utc")
            .PartitionBy("occurred_at_utc", PartitionGrain.Month)
            .ReaderAccess(ReaderAccess.Masked)
            .AppendOnly();
    }

    private static void Security(Model m)
    {
        const string A = "Security";
        m.Table("mdm", "app_user", A, "Application user. Password hash only for local (JWT) sign-in; SSO users carry the identity provider subject.")
            .Id()
            .Text("username", 64)
            .Text("display_name", 120)
            .Text("email", 200, nullable: true, sensitivity: Sensitivity.Pii)
            .Code("auth_source", 5, ["LOCAL", "SSO"], def: "LOCAL")
            .Text("external_subject", 200, nullable: true, desc: "Subject claim from the identity provider.", sensitivity: Sensitivity.Secret)
            .Text("password_hash", 200, nullable: true, desc: "Password hash; never the password.", sensitivity: Sensitivity.Secret)
            .Bool("is_active", true)
            .Text("locale", 10, def: "en")
            .SmallInt("failed_login_count", def: 0)
            .Utc("locked_until_utc", nullable: true)
            .Utc("last_login_utc", nullable: true)
            .Audited()
            .Unique("username")
            .ReaderAccess(ReaderAccess.Masked)
            .NoAppDelete();

        var roles = m.Table("mdm", "app_role", A, "Role. The six SRS user classes are system roles; administrators can add more and change grants.")
            .Id()
            .Text("code", 20)
            .Text("name", 100)
            .Text("description", 500, nullable: true)
            .Bool("is_system", false, "System roles cannot be deleted.")
            .Unique("code");

        // Role codes and names: ADV-MDMS-User-Guide.docx section 1.5 (secondary; SRS 2.3 not available).
        foreach (var (code, name, desc) in Roles)
        {
            roles.Row(["code"], ("code", code), ("name", name), ("description", desc), ("is_system", true));
        }

        var perms = m.Table("mdm", "app_permission", A, "Permission that can be granted to roles. Checked by the backend for every use case.")
            .Text("code", 40)
            .Text("description", 200)
            .Text("category", 40)
            .Pk("code");
        foreach (var (code, cat, desc) in Permissions)
        {
            perms.Row(["code"], ("code", code), ("description", desc), ("category", cat));
        }

        var rp = m.Table("mdm", "role_permission", A, "Permissions granted to a role. origin records whether a grant is a seeded proposal or confirmed.")
            .BigInt("role_id")
            .Text("permission_code", 40)
            .Code("origin", 10, ["PROPOSED", "CONFIRMED", "ADMIN"], def: "ADMIN", desc: "PROPOSED = seeded, awaiting business confirmation (Q-04); CONFIRMED = agreed; ADMIN = changed by an administrator.")
            .Pk("role_id", "permission_code")
            .Fk("role_id", "mdm.app_role")
            .Fk("permission_code", "mdm.app_permission", "code");

        // PROPOSED matrix (Q-04): derived from the role descriptions in the User Guide section 1.5.
        // Not agreed. Every seeded grant carries origin = PROPOSED until the business confirms it.
        foreach (var (role, codes) in ProposedMatrix)
        {
            foreach (var p in codes)
            {
                rp.Row(["role_id", "permission_code"], ("role_id", new SeedLookup("mdm.app_role", "id", "code", role)), ("permission_code", p), ("origin", "PROPOSED"));
            }
        }

        m.Table("mdm", "user_role", A, "Roles held by a user.")
            .BigInt("user_id")
            .BigInt("role_id")
            .Pk("user_id", "role_id")
            .Fk("user_id", "mdm.app_user")
            .Fk("role_id", "mdm.app_role");

        m.Table("mdm", "refresh_token", A, "Refresh tokens for local JWT sign-in, stored as SHA-256 hashes and rotated on use.")
            .Id()
            .BigInt("user_id")
            .Text("token_hash", 64, sensitivity: Sensitivity.Secret)
            .Text("family_id", 40, desc: "Rotation family; reuse of a rotated token revokes the family.")
            .Utc("issued_at_utc", defaultNow: true)
            .Utc("expires_at_utc")
            .Utc("revoked_at_utc", nullable: true)
            .Text("replaced_by_hash", 64, nullable: true, sensitivity: Sensitivity.Secret)
            .Text("created_ip", 45, nullable: true, sensitivity: Sensitivity.Pii)
            .Fk("user_id", "mdm.app_user")
            .Unique("token_hash")
            .ReaderAccess(ReaderAccess.None);
    }

    private static void RetentionRegistry(Model m)
    {
        var rp = m.Get("mdm.retention_policy");
        foreach (var t in m.Tables.Where(t => t.Partition is not null))
        {
            rp.Seed.Add(new SeedRow(
                [
                    new("table_name", new SeedLiteral(t.QualifiedName)),
                    new("partition_grain", new SeedLiteral(t.Partition!.Grain == PartitionGrain.Day ? "DAY" : "MONTH")),
                    new("archive_before_drop", new SeedLiteral(true)),
                    new("is_enabled", new SeedLiteral(false)),
                ],
                ["table_name"]));
        }
    }

    private static SeedLookup Cfg(string code) => new("mdm.device_config", "id", "code", code);

    private static SeedLookup Tou(string code) => new("mdm.tou_schedule", "id", "code", code);

    private static readonly string[] Severities = ["INFO", "WARNING", "CRITICAL"];
    private static readonly string[] LandingStatuses = ["NEW", "PICKED", "PROCESSED", "REJECTED", "DUPLICATE", "ERROR"];
    private static readonly string[] CommandTypes = ["ON_DEMAND_READ", "DISCONNECT", "RECONNECT", "TIME_SYNC"];

    /// <summary>Gets the device event codes (HES Simulator Guide; secondary).</summary>
    public static IReadOnlyList<string> EventCodeList => EventCodes;

    private static readonly string[] EventCodes = ["POWER_OUT", "POWER_RESTORE", "TAMPER", "COVER_OPEN", "LOW_BATTERY", "REVERSE_FLOW", "LEAK", "MAGNETIC", "CLOCK_SYNC", "RELAY_CHANGE"];

    /// <summary>
    /// Gets the PROPOSED initial VEE rules (Q-07). Codes, order, severities, locks and parameters follow the functional
    /// reference prototype <c>/index.html</c> (RULES0); thresholds remain proposals until the owner confirms them.
    /// </summary>
    public static IReadOnlyList<(string Code, string Name, string Description, int Seq, string Kind, string Severity, bool Locked, bool Stops, string Params)> VeeRules { get; } =
    [
        ("DEV", "Device and channel lookup", "Incoming data must match a known meter and a measuring component of its configuration.", 10, "A", "ERROR", true, true, "{}"),
        ("INST", "Active installation on measurement date", "The meter must be installed at a service point on the measurement date (effective dating).", 20, "A", "ERROR", true, true, "{}"),
        ("UOM", "Unit of measure match", "The received unit must equal the channel unit.", 30, "A", "ERROR", false, true, "{}"),
        ("CNT", "Interval count", "An interval day must hold the expected number of intervals for the local day (92/96/100 quarter-hours).", 40, "I", "ERROR", false, true, "{}"),
        ("NEG", "Negative values", "Negative interval consumption is invalid and is passed to estimation.", 50, "I", "WARNING", false, false, "{}"),
        ("SPK", "Spike check", "An interval above factor x the 7-day reference for the same interval is invalid.", 60, "I", "WARNING", false, false, "{\"factor\": 8, \"historyDays\": 7}"),
        ("MISS", "Missing / invalid interval estimation", "Estimate missing or invalidated intervals up to a limit; above the limit the day is held for review.", 70, "I", "ERROR", false, false, "{\"maxEst\": 8, \"method\": \"INTERP\", \"maxInterp\": 4, \"warnOnEst\": 0}"),
        ("ZERO", "Zero consumption day", "A whole day of zero consumption on an installed meter.", 80, "I", "WARNING", false, false, "{}"),
        ("HILO", "High / low daily consumption", "Daily total compared with the 7-day average.", 90, "I", "WARNING", false, false, "{\"hi\": 4, \"lo\": 0.15, \"historyDays\": 7}"),
        ("REG", "Register decrease / rollover", "A register reading below the previous one is an error unless it is a dial rollover.", 100, "S", "ERROR", false, false, "{\"rollPct\": 90}"),
        ("SUM", "Interval vs register consistency", "The register advance must match the sum of the day's intervals within tolerance.", 110, "S", "WARNING", false, false, "{\"tol\": 10}"),
    ];

    /// <summary>Gets the six SRS roles (codes and names from the User Guide section 1.5).</summary>
    public static IReadOnlyList<(string Code, string Name, string Description)> Roles { get; } =
    [
        ("OPS", "Metering Operations", "Master data, installations, events, commands and their approval, imports."),
        ("DQA", "Data Quality Analyst", "Exceptions, editing and estimating values."),
        ("BIL", "Billing / Downstream Consumer", "Usage calculation and delivery to billing."),
        ("INT", "Integration / Support Operator", "Ingestion monitor, reprocessing, interface health."),
        ("AUD", "Auditor / Read-only", "Reports and the audit log."),
        ("ADM", "MDMS Administrator", "Everything, plus users, roles and settings."),
    ];

    /// <summary>Gets the permission catalogue (secondary source: prior-build API reference; to be confirmed, Q-04).</summary>
    public static IReadOnlyList<(string Code, string Category, string Description)> Permissions { get; } =
    [
        ("md.view", "Master data", "View accounts, service points, devices, installations and configurations."),
        ("md.edit", "Master data", "Create and change accounts, service points, devices and configurations."),
        ("inst.edit", "Master data", "Install, remove and exchange meters."),
        ("import.run", "Master data", "Run master-data imports and download templates."),
        ("sync.write", "Master data", "Push master data through the REST synchronisation interface (IF-03)."),
        ("ing.view", "Measurements", "View the ingestion monitor, landing messages and interface log."),
        ("ing.reprocess", "Measurements", "Reprocess landing messages and IMD."),
        ("meas.view", "Measurements", "View measurement days, intervals, registers and their history."),
        ("meas.edit", "Measurements", "Edit and estimate interval and register values."),
        ("exc.view", "Exceptions", "View VEE exceptions."),
        ("exc.work", "Exceptions", "Work on VEE exceptions."),
        ("exc.assign", "Exceptions", "Assign VEE exceptions."),
        ("vee.view", "VEE", "View VEE rule sets."),
        ("vee.config", "VEE", "Create, try and activate VEE rule set drafts."),
        ("event.view", "Events and commands", "View device events."),
        ("event.ack", "Events and commands", "Acknowledge device events."),
        ("cmd.view", "Events and commands", "View simulated remote commands."),
        ("cmd.request", "Events and commands", "Request simulated remote commands."),
        ("cmd.approve", "Events and commands", "Approve or reject simulated remote commands requested by another user."),
        ("usage.view", "Usage and billing", "View usage transactions, determinants and the billing outbox."),
        ("usage.run", "Usage and billing", "Calculate usage and billing determinants."),
        ("out.send", "Usage and billing", "Queue, resend or cancel deliveries to billing."),
        ("report.view", "Reports", "View dashboards and reports and export them."),
        ("audit.view", "Audit", "View and verify the audit log."),
        ("pii.view", "Privacy", "See unmasked personal data."),
        ("admin.users", "Administration", "Manage users."),
        ("admin.roles", "Administration", "Manage roles and permission grants."),
        ("admin.settings", "Administration", "Change run-time settings, retention policies and archives."),
    ];

    /// <summary>Gets the PROPOSED role-permission matrix (Q-04). Not agreed.</summary>
    public static IReadOnlyList<(string Role, string[] Permissions)> ProposedMatrix { get; } =
    [
        ("OPS", ["md.view", "md.edit", "inst.edit", "import.run", "meas.view", "event.view", "event.ack", "cmd.view", "cmd.request", "cmd.approve", "report.view"]),
        ("DQA", ["md.view", "ing.view", "meas.view", "meas.edit", "exc.view", "exc.work", "exc.assign", "vee.view", "vee.config", "report.view"]),
        ("BIL", ["md.view", "meas.view", "usage.view", "usage.run", "out.send", "report.view"]),
        ("INT", ["md.view", "ing.view", "ing.reprocess", "import.run", "sync.write", "event.view", "cmd.view", "usage.view", "report.view"]),
        ("AUD", ["md.view", "ing.view", "meas.view", "exc.view", "vee.view", "event.view", "cmd.view", "usage.view", "report.view", "audit.view"]),
        ("ADM", Permissions.Select(p => p.Code).ToArray()),
    ];
}
