namespace Advansys.Mdms.DbModel;

/// <summary>Fluent builder used by the model definition in database/model.</summary>
public sealed class TableBuilder
{
    private readonly Table table;

    internal TableBuilder(Table table) => this.table = table;

    /// <summary>Gets the table being built.</summary>
    public Table Table => this.table;

    /// <summary>Adds the surrogate key column <c>id</c> and makes it the primary key (with <paramref name="extraPk"/> for partitioned tables).</summary>
    public TableBuilder Id(string description = "Surrogate key.", params string[] extraPk)
    {
        this.Add(new Column("id", ColType.Id, Description: description));
        this.table.PrimaryKey.Add("id");
        this.table.PrimaryKey.AddRange(extraPk);
        return this;
    }

    /// <summary>Adds a 64-bit integer column.</summary>
    public TableBuilder BigInt(string name, bool nullable = false, string? desc = null, string? logicalRef = null, object? def = null)
        => this.Add(new Column(name, ColType.BigInt, Nullable: nullable, Description: desc, LogicalRef: logicalRef, Default: Lit(def)));

    /// <summary>Adds a 32-bit integer column.</summary>
    public TableBuilder Int(string name, bool nullable = false, string? desc = null, object? def = null)
        => this.Add(new Column(name, ColType.Int, Nullable: nullable, Description: desc, Default: Lit(def)));

    /// <summary>Adds a 16-bit integer column.</summary>
    public TableBuilder SmallInt(string name, bool nullable = false, string? desc = null, object? def = null)
        => this.Add(new Column(name, ColType.SmallInt, Nullable: nullable, Description: desc, Default: Lit(def)));

    /// <summary>Adds a text column.</summary>
    public TableBuilder Text(string name, int length, bool nullable = false, string? desc = null, object? def = null, Sensitivity sensitivity = Sensitivity.None)
        => this.Add(new Column(name, ColType.Text, Length: length, Nullable: nullable, Description: desc, Default: Lit(def), Sensitivity: sensitivity));

    /// <summary>Adds a code column; when <paramref name="values"/> are given a CHECK constraint enforces them.</summary>
    public TableBuilder Code(string name, int length, string[]? values = null, bool nullable = false, string? desc = null, string? def = null)
        => this.Add(new Column(name, ColType.Code, Length: length, Nullable: nullable, Description: desc, Default: Lit(def), Values: values));

    /// <summary>Adds a decimal column.</summary>
    public TableBuilder Decimal(string name, int precision, int scale, bool nullable = false, string? desc = null, Sensitivity sensitivity = Sensitivity.None)
        => this.Add(new Column(name, ColType.Decimal, Precision: precision, Scale: scale, Nullable: nullable, Description: desc, Sensitivity: sensitivity));

    /// <summary>Adds a local business date column.</summary>
    public TableBuilder Date(string name, bool nullable = false, string? desc = null)
        => this.Add(new Column(name, ColType.Date, Nullable: nullable, Description: desc));

    /// <summary>Adds a UTC timestamp column. Name must end in <c>_utc</c>.</summary>
    public TableBuilder Utc(string name, bool nullable = false, string? desc = null, bool defaultNow = false)
        => this.Add(new Column(name, ColType.TimestampUtc, Nullable: nullable, Description: desc, Default: defaultNow ? DefaultValue.NowUtc : null));

    /// <summary>Adds a boolean column.</summary>
    public TableBuilder Bool(string name, bool def, string? desc = null)
        => this.Add(new Column(name, ColType.Bool, Description: desc, Default: new LiteralDefault(def)));

    /// <summary>Adds a JSON column.</summary>
    public TableBuilder Json(string name, bool nullable = true, string? desc = null)
        => this.Add(new Column(name, ColType.Json, Nullable: nullable, Description: desc));

    /// <summary>Adds the standard audit columns and the optimistic-concurrency counter.</summary>
    public TableBuilder Audited()
    {
        this.Utc("created_at_utc", desc: "When the row was created (UTC).", defaultNow: true);
        this.Text("created_by", 64, nullable: true, desc: "User name that created the row.");
        this.Utc("updated_at_utc", nullable: true, desc: "When the row was last changed (UTC).");
        this.Text("updated_by", 64, nullable: true, desc: "User name that last changed the row.");
        this.Int("row_version", desc: "Optimistic concurrency counter, incremented on every update.", def: 0);
        return this;
    }

    /// <summary>Sets the primary key (replaces any key set by <see cref="Id"/>).</summary>
    public TableBuilder Pk(params string[] columns)
    {
        this.table.PrimaryKey.Clear();
        this.table.PrimaryKey.AddRange(columns);
        return this;
    }

    /// <summary>Adds a unique constraint.</summary>
    public TableBuilder Unique(params string[] columns)
    {
        this.table.Uniques.Add(new Index($"uq_{this.table.Name}_{this.table.Uniques.Count + 1}", columns, Unique: true));
        return this;
    }

    /// <summary>Adds a secondary index.</summary>
    public TableBuilder Index(string suffix, params string[] columns)
    {
        this.table.Indexes.Add(new Index($"ix_{this.table.Name}_{suffix}", columns));
        return this;
    }

    /// <summary>Adds an enforced foreign key from <paramref name="column"/> to <paramref name="refTable"/>(<paramref name="refColumn"/>).</summary>
    public TableBuilder Fk(string column, string refTable, string refColumn = "id")
    {
        this.table.ForeignKeys.Add(new ForeignKey($"fk_{this.table.Name}_{column}", [column], refTable, [refColumn]));
        return this;
    }

    /// <summary>Adds a table-level CHECK rule in portable SQL.</summary>
    public TableBuilder Rule(string suffix, string expression)
    {
        this.table.Checks.Add(new Check($"ck_{this.table.Name}_{suffix}", expression));
        return this;
    }

    /// <summary>Partitions the table by a date or UTC timestamp column.</summary>
    public TableBuilder PartitionBy(string column, PartitionGrain grain)
    {
        this.table.Partition = new Partitioning(column, grain);
        return this;
    }

    /// <summary>Sets reporting access.</summary>
    public TableBuilder ReaderAccess(ReaderAccess access)
    {
        this.table.Reader = access;
        return this;
    }

    /// <summary>The application role may read and insert/update but never delete.</summary>
    public TableBuilder NoAppDelete()
    {
        this.table.AppMayDelete = false;
        return this;
    }

    /// <summary>The application role may only read and insert: rows are never changed or deleted (audit, history).</summary>
    public TableBuilder AppendOnly()
    {
        this.table.AppAppendOnly = true;
        this.table.AppMayDelete = false;
        return this;
    }

    /// <summary>The application role may only read.</summary>
    public TableBuilder AppReadOnly()
    {
        this.table.AppReadOnly = true;
        this.table.AppMayDelete = false;
        return this;
    }

    /// <summary>Adds a seed row; <paramref name="key"/> lists the natural-key columns used for idempotent insert.</summary>
    public TableBuilder Row(string[] key, params (string Column, object? Value)[] values)
    {
        var list = values.Select(v => new KeyValuePair<string, SeedValue>(v.Column, v.Value as SeedValue ?? new SeedLiteral(v.Value))).ToList();
        this.table.Seed.Add(new SeedRow(list, key));
        return this;
    }

    private static LiteralDefault? Lit(object? value) => value is null ? null : new LiteralDefault(value);

    private TableBuilder Add(Column column)
    {
        this.table.Columns.Add(column);
        return this;
    }
}
