using System.Collections.Concurrent;
using System.Reflection;
using Advansys.Mdms.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Advansys.Mdms.Application.Messaging;

/// <summary>A request handled by exactly one handler.</summary>
/// <typeparam name="TResponse">Response type.</typeparam>
#pragma warning disable CA1040 // marker interface by design
public interface IRequest<TResponse>
{
}

/// <summary>A read-only request. Runs without a transaction.</summary>
/// <typeparam name="TResponse">Response type.</typeparam>
public interface IQuery<TResponse> : IRequest<TResponse>
{
}

/// <summary>A state-changing request. Runs in one database transaction together with its audit records.</summary>
/// <typeparam name="TResponse">Response type.</typeparam>
public interface ICommand<TResponse> : IRequest<TResponse>
{
}
#pragma warning restore CA1040

/// <summary>Handles one request type.</summary>
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Handles the request.</summary>
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Requests implementing this are validated before their handler runs.</summary>
public interface IValidatable
{
    /// <summary>Returns field errors; empty when valid.</summary>
    IEnumerable<FieldError> Validate();
}

/// <summary>The permission(s) a request needs. Several attributes = all required.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RequiresPermissionAttribute(string permission) : Attribute
{
    /// <summary>Gets the permission code.</summary>
    public string Permission { get; } = permission;
}

/// <summary>The request may run without a signed-in user (sign-in, refresh, auth configuration).</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowAnonymousRequestAttribute : Attribute
{
}

/// <summary>Sends requests to their handlers.</summary>
public interface IMediator
{
    /// <summary>Sends a request through authorization, validation and (for commands) the transaction behaviour.</summary>
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

/// <summary>
/// In-house mediator (ADR-0008). Behaviours, outermost first: authorization (permission attributes),
/// validation (<see cref="IValidatable"/>), transaction (commands only; nested commands join the open
/// transaction; audit records are written just before commit so data and audit commit together).
/// </summary>
public sealed class Mediator(IServiceProvider services, ICurrentUser user, IUnitOfWork unitOfWork, IAuditWriter audit) : IMediator
{
    private static readonly ConcurrentDictionary<Type, RequestInfo> Infos = new();

    /// <inheritdoc/>
    public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var info = Infos.GetOrAdd(request.GetType(), Describe);

        // 1. Authorization
        if (!info.AllowAnonymous && !user.IsAuthenticated)
        {
            throw AppException.Unauthorized();
        }

        foreach (var permission in info.Permissions)
        {
            if (!user.Has(permission))
            {
                throw AppException.Forbidden(permission);
            }
        }

        // 2. Validation
        if (request is IValidatable validatable)
        {
            var errors = validatable.Validate().ToList();
            if (errors.Count > 0)
            {
                throw AppException.Validation(errors);
            }
        }

        var invoke = (Func<object, object, CancellationToken, Task<TResponse>>)info.Invoker;
        var target = services.GetRequiredService(info.HandlerType);

        // 3. Transaction (commands only)
        if (!info.IsCommand)
        {
            return await invoke(target, request, cancellationToken).ConfigureAwait(false);
        }

        var outermost = await unitOfWork.BeginAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var response = await invoke(target, request, cancellationToken).ConfigureAwait(false);
            if (outermost)
            {
                await audit.FlushAsync(cancellationToken).ConfigureAwait(false);
                await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                audit.Committed();
            }

            return response;
        }
        catch
        {
            if (outermost)
            {
                await unitOfWork.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                audit.RolledBack();
            }

            throw;
        }
        finally
        {
            unitOfWork.Leave(outermost);
        }
    }

    private static RequestInfo Describe(Type requestType)
    {
        var requestInterface = requestType.GetInterfaces().Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>));
        var responseType = requestInterface.GetGenericArguments()[0];
        var handlerType = typeof(IRequestHandler<,>).MakeGenericType(requestType, responseType);
        var isCommand = requestType.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
        var perms = requestType.GetCustomAttributes<RequiresPermissionAttribute>().Select(a => a.Permission).ToArray();
        var anonymous = requestType.GetCustomAttribute<AllowAnonymousRequestAttribute>() is not null;
        var method = typeof(Mediator).GetMethod(nameof(BuildInvoker), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(requestType, responseType);
        return new RequestInfo(handlerType, isCommand, perms, anonymous, method.Invoke(null, null)!);
    }

    private static Func<object, object, CancellationToken, Task<TResponse>> BuildInvoker<TRequest, TResponse>()
        where TRequest : IRequest<TResponse>
        => (handler, request, ct) => ((IRequestHandler<TRequest, TResponse>)handler).Handle((TRequest)request, ct);

    private sealed record RequestInfo(Type HandlerType, bool IsCommand, string[] Permissions, bool AllowAnonymous, object Invoker);
}

/// <summary>Registration helpers.</summary>
public static class MediatorRegistration
{
    /// <summary>Registers the mediator and every handler in the given assemblies (scoped).</summary>
    public static IServiceCollection AddMediator(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IMediator, Mediator>();
        foreach (var type in assemblies.SelectMany(a => a.GetTypes()).Where(t => t is { IsAbstract: false, IsInterface: false }))
        {
            foreach (var i in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
            {
                services.AddScoped(i, type);
            }
        }

        return services;
    }
}
