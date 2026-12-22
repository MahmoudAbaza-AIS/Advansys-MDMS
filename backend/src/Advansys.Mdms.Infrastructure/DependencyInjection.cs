using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Infrastructure.Audit;
using Advansys.Mdms.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Advansys.Mdms.Infrastructure;

/// <summary>Registers the services shared by the API and the worker.</summary>
public static class DependencyInjection
{
    /// <summary>Adds database, unit of work, settings, audit, partitions and the mediator with all handlers.</summary>
    public static IServiceCollection AddMdmsCore(this IServiceCollection services, IConfiguration configuration, string processName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var options = ProviderRegistry.Read(configuration);
        services.AddSingleton(options);
        services.AddSingleton<SqlDb>(_ => ProviderRegistry.Create(options));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISettings, DbSettings>();
        services.AddSingleton<IPartitionMaintenance, PartitionMaintenance>();
        services.AddSingleton<IPartitionArchiveStore, PartitionArchiveStore>();
        services.AddSingleton<IReadinessProbe, DatabaseReadinessProbe>();
        services.AddSingleton<IUserDirectory, UserDirectory>();
        services.AddSingleton<Advansys.Mdms.Application.Features.Operations.ArchiveJob>();
        services.AddSingleton(new AuditChain(processName));
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddMediator(typeof(IMediator).Assembly);
        return services;
    }
}
