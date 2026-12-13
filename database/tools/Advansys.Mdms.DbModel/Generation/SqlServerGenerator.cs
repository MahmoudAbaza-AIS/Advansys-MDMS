using System.Globalization;
using System.Text;

namespace Advansys.Mdms.DbModel.Generation;

/// <summary>
/// SQL Server 2019+ scripts. Partitioning uses one partition function and scheme per grain and column
/// type, created without boundaries; <c>mdm.usp_ensure_partitions</c> splits ranges ahead of time.
/// Execution status is tracked separately (docs/project/status.md); generation is not proof of parity.
/// </summary>
public sealed class SqlServerGenerator : DdlGenerator
{
    /// <inheritdoc/>
    public override string Folder => "sqlserver";

    /// <inheritdoc/>
    public override string ProviderName => "SQL Server";

    /// <inheritdoc/>
    protected override string Separator => "GO";

    /// <inheritdoc/>
    protected override string NowUtc => "SYSUTCDATETIME()";

    /// <inheritdoc/>
    public override string ColumnType(Column column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return column.Type switch
        {
            ColType.Id => "bigint IDENTITY(1,1)",
            ColType.BigInt => "bigint",
            ColType.Int => "int",
            ColType.SmallInt => "smallint",
            ColType.Text or ColType.Code => $"nvarchar({column.Length})",
            ColType.Decimal => $"decimal({column.Precision},{column.Scale})",
            ColType.Date => "date",
            ColType.TimestampUtc => "datetime2(3)",
            ColType.Bool => "bit",
            ColType.Json => "nvarchar(max)",
            _ => throw new NotSupportedException(column.Type.ToString()),
        };
    }

    /// <inheritdoc/>
    protected override string Bool(bool value) => value ? "1" : "0";

    /// <inheritdoc/>
    protected override string Str(string value) => "N" + base.Str(value);

    /// <inheritdoc/>
    protected override string? JsonColumnCheck(Column column) => $"{column.Name} IS NULL OR ISJSON({column.Name}) = 1";

    /// <inheritdoc/>
    protected override IEnumerable<string> SchemasAndRoles(Model model)
    {
        yield return "IF SCHEMA_ID(N'hes') IS NULL EXEC (N'CREATE SCHEMA hes');";
        yield return "IF SCHEMA_ID(N'mdm') IS NULL EXEC (N'CREATE SCHEMA mdm');";
        foreach (var (role, _) in DbRoles)
        {
            yield return $"IF DATABASE_PRINCIPAL_ID(N'{role}') IS NULL CREATE ROLE {role};";
        }

        foreach (var (fn, type, _) in PartitionFunctions(model))
        {
            yield return $"CREATE PARTITION FUNCTION {fn} ({type}) AS RANGE RIGHT FOR VALUES ();";
            yield return $"CREATE PARTITION SCHEME {Scheme(fn)} AS PARTITION {fn} ALL TO ([PRIMARY]);";
        }
    }

    /// <inheritdoc/>
    protected override string PartitionClause(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return $" ON {Scheme(FunctionFor(table))}({table.Partition!.Column})";
    }

    /// <inheritdoc/>
    protected override IEnumerable<string> Comments(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        yield return $"EXEC sys.sp_addextendedproperty N'MS_Description', {this.Str(table.Description)}, N'SCHEMA', N'{table.Schema}', N'TABLE', N'{table.Name}';";
        foreach (var c in table.Columns.Where(c => !string.IsNullOrEmpty(c.Description)))
        {
            yield return $"EXEC sys.sp_addextendedproperty N'MS_Description', {this.Str(c.Description!)}, N'SCHEMA', N'{table.Schema}', N'TABLE', N'{table.Name}', N'COLUMN', N'{c.Name}';";
        }
    }

    /// <inheritdoc/>
    protected override IEnumerable<string> Partitions(Model model)
    {
        var sb = new StringBuilder();
        sb.Append("""
            -- Adds missing boundaries for every day/month touching [@from, @to] to each partition function.
            -- EXECUTE AS OWNER so the application role can create partitions for back-dated data.
            CREATE PROCEDURE mdm.usp_ensure_partitions @from date, @to date
            WITH EXECUTE AS OWNER
            AS
            BEGIN
                SET NOCOUNT ON;
                IF @from IS NULL OR @to IS NULL OR @to < @from OR DATEDIFF(day, @from, @to) > 1100
                    THROW 50001, N'usp_ensure_partitions: invalid range', 1;
                DECLARE @lock int;
                EXEC @lock = sp_getapplock @Resource = N'advansys_mdms_partitions', @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = 60000;
                IF @lock < 0 THROW 50002, N'usp_ensure_partitions: lock not acquired', 1;
                BEGIN TRY
                    DECLARE @d date, @sql nvarchar(max);

            """);
        foreach (var (fn, type, grain) in PartitionFunctions(model))
        {
            var step = grain == PartitionGrain.Day ? "DATEADD(day, 1, @d)" : "DATEADD(month, 1, @d)";
            var start = grain == PartitionGrain.Day ? "@from" : "DATEFROMPARTS(YEAR(@from), MONTH(@from), 1)";
            var boundary = type == "date" ? "@d" : "CAST(@d AS datetime2(3))";
            sb.Append(CultureInfo.InvariantCulture, $"""
                        SET @d = {start};
                        WHILE @d <= @to
                        BEGIN
                            IF NOT EXISTS (SELECT 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
                                            WHERE f.name = N'{fn}' AND CAST(v.value AS {type}) = {boundary})
                            BEGIN
                                ALTER PARTITION SCHEME {Scheme(fn)} NEXT USED [PRIMARY];
                                SET @sql = N'ALTER PARTITION FUNCTION {fn}() SPLIT RANGE (' + QUOTENAME(CONVERT(nvarchar(30), {boundary}, 126), '''') + N')';
                                EXEC (@sql);
                            END;
                            SET @d = {step};
                        END;

                """);
        }

        sb.Append("""
                END TRY
                BEGIN CATCH
                    EXEC sp_releaseapplock @Resource = N'advansys_mdms_partitions', @LockOwner = N'Session';
                    THROW;
                END CATCH;
                EXEC sp_releaseapplock @Resource = N'advansys_mdms_partitions', @LockOwner = N'Session';
            END;
            """);
        yield return sb.ToString();
    }

    /// <inheritdoc/>
    protected override IEnumerable<string> Security(Model model)
    {
        yield return "GRANT SELECT, INSERT, UPDATE ON SCHEMA::hes TO hes_writer;";
        foreach (var t in model.Tables.Where(t => t.Reader == ReaderAccess.Masked))
        {
            yield return this.MaskedView(t);
        }

        foreach (var (privileges, obj, role) in TableGrants(model).Where(g => g.Role != "hes_writer"))
        {
            yield return $"GRANT {privileges} ON {obj} TO {role};";
        }

        yield return "GRANT EXECUTE ON mdm.usp_ensure_partitions TO mdm_app, hes_writer;";
    }

    /// <inheritdoc/>
    protected override string Terminate(string statement) => statement + ";";

    private static IEnumerable<(string Function, string Type, PartitionGrain Grain)> PartitionFunctions(Model model)
        => model.Tables
            .Where(t => t.Partition is not null)
            .Select(FunctionFor)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(fn => (fn, fn.EndsWith("_ts", StringComparison.Ordinal) ? "datetime2(3)" : "date", fn.Contains("_day_", StringComparison.Ordinal) ? PartitionGrain.Day : PartitionGrain.Month));

    private static string FunctionFor(Table t)
    {
        var p = t.Partition!;
        var kind = t.Col(p.Column).Type == ColType.TimestampUtc ? "ts" : "date";
        return $"pf_mdms_{(p.Grain == PartitionGrain.Day ? "day" : "month")}_{kind}";
    }

    private static string Scheme(string function) => "ps" + function[2..];
}
