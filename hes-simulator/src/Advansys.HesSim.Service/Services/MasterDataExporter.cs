using System.Globalization;
using System.IO.Compression;
using System.Text;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>
/// Writes the four master-data CSV files that match the base fleet: accounts, service points, devices and
/// installations. Column names follow the mdm tables (account, service_point, device, install_event) with
/// business keys instead of surrogate ids. Names, addresses and contacts are synthetic placeholders.
/// ASSUMPTION: district codes (D01..D10) and tariff codes (E-RES, E-COM, W-RES, W-COM) must exist in the MDMS
/// before import; the MDMS import format itself is not yet specified (M3).
/// </summary>
public sealed class MasterDataExporter
{
    /// <summary>The file names.</summary>
    public static readonly IReadOnlyList<string> FileNames = ["accounts.csv", "service_points.csv", "devices.csv", "installs.csv"];

    private readonly SimContext ctx;

    /// <summary>Initializes a new instance of the <see cref="MasterDataExporter"/> class.</summary>
    public MasterDataExporter(SimContext ctx) => this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

    /// <summary>Builds the four files (name to content).</summary>
    public IReadOnlyDictionary<string, string> Build()
    {
        var fleet = this.ctx.Fleet.BaseFleet;
        var elec = fleet.Where(m => m.IsElectricity).ToList();
        var water = fleet.Where(m => !m.IsElectricity).ToList();
        var accounts = new StringBuilder("account_no,customer_name,phone,email,customer_class,status\n");
        var sps = new StringBuilder("sp_no,service_type,premise_class,district_code,address_line,latitude,longitude,tariff_code,account_no,status\n");
        var devices = new StringBuilder("meter_no,service_type,device_config_code,manufacturer,model,serial_no,firmware,status\n");
        var installs = new StringBuilder("meter_no,sp_no,event_type,effective_from_utc,start_read\n");
        int premises = Math.Max(elec.Count, water.Count);
        var installUtc = this.ctx.Calendar.StartUtc(this.ctx.Options.Fleet.Epoch);
        var inv = CultureInfo.InvariantCulture;
        for (int i = 0; i < premises; i++)
        {
            // One account per premise; premise i has electricity meter i and/or water meter i.
            var e = i < elec.Count ? elec[i] : null;
            var w = i < water.Count ? water[i] : null;
            char cls = (e ?? w)!.CustomerClass;
            string acct = string.Create(inv, $"AC{100001 + i}");
            var r = new DetRandom(this.ctx.Options.Fleet.Seed, i, DetRandom.Tag("premise"));
            int district = r.Next(1, 11);
            double lat = 30.0 + (r.NextDouble() * 0.2);
            double lon = 31.2 + (r.NextDouble() * 0.3);
            accounts.Append(inv, $"{acct},Simulated Customer {i + 1:D5},,,{cls},ACTIVE\n");
            foreach (var m in new[] { e, w })
            {
                if (m is null)
                {
                    continue;
                }

                string sp = string.Create(inv, $"SP-{m.ServiceType}-{i + 1:D6}");
                string tariff = (m.IsElectricity ? "E-" : "W-") + (m.CustomerClass == 'C' ? "COM" : "RES");
                sps.Append(inv, $"{sp},{m.ServiceType},{m.CustomerClass},D{district:D2},Simulated address {i + 1},{lat:F6},{lon:F6},{tariff},{acct},ACTIVE\n");
                devices.Append(inv, $"{m.MeterNo},{m.ServiceType},{m.ConfigCode},{m.Manufacturer},{m.Model},{m.SerialNo},{m.Firmware},INSTALLED\n");
                installs.Append(inv, $"{m.MeterNo},{sp},INSTALL,{installUtc:yyyy-MM-ddTHH:mm:ssZ},{m.RegisterBase:F3}\n");
            }
        }

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [FileNames[0]] = accounts.ToString(),
            [FileNames[1]] = sps.ToString(),
            [FileNames[2]] = devices.ToString(),
            [FileNames[3]] = installs.ToString(),
        };
    }

    /// <summary>Builds a ZIP archive with the four files.</summary>
    public byte[] BuildZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in this.Build())
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                w.Write(content);
            }
        }

        return ms.ToArray();
    }

    /// <summary>Writes the four files into a directory.</summary>
    public async Task WriteAsync(string directory, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        foreach (var (name, content) in this.Build())
        {
            await File.WriteAllTextAsync(Path.Combine(directory, name), content, new UTF8Encoding(false), ct);
        }
    }
}
