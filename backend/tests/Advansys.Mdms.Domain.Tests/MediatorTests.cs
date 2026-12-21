using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Advansys.Mdms.Domain.Tests;

/// <summary>In-house mediator (ADR-0008): authorization, validation, handler dispatch and command transactions.</summary>
public sealed class MediatorTests
{
    [Fact]
    public async Task Query_runs_its_handler_without_a_transaction()
    {
        var (mediator, uow, audit, _) = Build(new FakeUser(true, "report.view"));
        var result = await mediator.Send(new Echo("hello"));
        Assert.Equal("hello!", result);
        Assert.Equal(0, uow.Begins);
        Assert.Equal(0, audit.Flushes);
    }

    [Fact]
    public async Task Command_commits_with_its_audit_records()
    {
        var (mediator, uow, audit, log) = Build(new FakeUser(true, "md.edit"));
        Assert.Equal(5, await mediator.Send(new Save(5)));
        Assert.Equal(["begin", "handle", "flush", "commit", "committed", "leave"], log);
        Assert.Equal(1, uow.Commits);
        Assert.Equal(0, uow.Rollbacks);
    }

    [Fact]
    public async Task Failing_command_rolls_back_and_discards_audit()
    {
        var (mediator, uow, _, log) = Build(new FakeUser(true, "md.edit"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new Save(-1)));
        Assert.Equal(["begin", "handle", "rollback", "rolledback", "leave"], log);
        Assert.Equal(0, uow.Commits);
    }

    [Fact]
    public async Task Anonymous_caller_is_rejected_unless_the_request_allows_anonymous()
    {
        var (mediator, _, _, log) = Build(new FakeUser(false));
        var ex = await Assert.ThrowsAsync<AppException>(() => mediator.Send(new Echo("x")));
        Assert.Equal(401, ex.Status);
        Assert.Equal("public", await mediator.Send(new PublicPing()));
        Assert.DoesNotContain("handle", log.Where((_, i) => i == 0));
    }

    [Fact]
    public async Task Missing_permission_is_forbidden_and_the_handler_does_not_run()
    {
        var (mediator, uow, _, log) = Build(new FakeUser(true, "md.view"));
        var ex = await Assert.ThrowsAsync<AppException>(() => mediator.Send(new Save(1)));
        Assert.Equal(403, ex.Status);
        Assert.Equal("forbidden", ex.Code);
        Assert.Contains("md.edit", ex.Message, StringComparison.Ordinal);
        Assert.Empty(log);
        Assert.Equal(0, uow.Begins);

        var both = await Assert.ThrowsAsync<AppException>(() => mediator.Send(new NeedsTwo()));
        Assert.Equal(403, both.Status);
    }

    [Fact]
    public async Task Invalid_request_fails_validation_before_the_handler()
    {
        var (mediator, uow, _, log) = Build(new FakeUser(true, "md.edit"));
        var ex = await Assert.ThrowsAsync<AppException>(() => mediator.Send(new Save(0)));
        Assert.Equal(400, ex.Status);
        Assert.Equal("validation", ex.Code);
        Assert.Equal("value", Assert.Single(ex.Errors).Field);
        Assert.Empty(log);
        Assert.Equal(0, uow.Begins);
    }

    [Fact]
    public void Registration_finds_handlers_in_the_application_assembly()
    {
        var services = new ServiceCollection().AddMediator(typeof(Mediator).Assembly);
        Assert.Contains(services, d => d.ServiceType == typeof(IMediator));
        Assert.Contains(services, d => d.ServiceType.IsGenericType && d.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));
    }

    private static (IMediator Mediator, FakeUow Uow, FakeAudit Audit, List<string> Log) Build(FakeUser user)
    {
        var log = new List<string>();
        var uow = new FakeUow(log);
        var audit = new FakeAudit(log);
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(user);
        services.AddSingleton<IUnitOfWork>(uow);
        services.AddSingleton<IAuditWriter>(audit);
        services.AddSingleton(log);
        services.AddMediator(typeof(MediatorTests).Assembly);
        var provider = services.BuildServiceProvider();
        return (provider.GetRequiredService<IMediator>(), uow, audit, log);
    }

    [RequiresPermission(Perm.ReportView)]
    public sealed record Echo(string Text) : IQuery<string>;

    [AllowAnonymousRequest]
    public sealed record PublicPing : IQuery<string>;

    [RequiresPermission(Perm.MdEdit)]
    public sealed record Save(int Value) : ICommand<int>, IValidatable
    {
        public IEnumerable<FieldError> Validate()
        {
            if (this.Value == 0)
            {
                yield return new FieldError("value", "required", "Value is required.");
            }
        }
    }

    [RequiresPermission(Perm.MdEdit)]
    [RequiresPermission(Perm.AdminUsers)]
    public sealed record NeedsTwo : IQuery<bool>;

    private sealed class Handlers(List<string> log) :
        IRequestHandler<Echo, string>,
        IRequestHandler<PublicPing, string>,
        IRequestHandler<Save, int>,
        IRequestHandler<NeedsTwo, bool>
    {
        public Task<string> Handle(Echo request, CancellationToken cancellationToken) => Task.FromResult(request.Text + "!");

        public Task<string> Handle(PublicPing request, CancellationToken cancellationToken) => Task.FromResult("public");

        public Task<int> Handle(Save request, CancellationToken cancellationToken)
        {
            log.Add("handle");
            return request.Value < 0 ? throw new InvalidOperationException("boom") : Task.FromResult(request.Value);
        }

        public Task<bool> Handle(NeedsTwo request, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class FakeUser(bool authenticated, params string[] permissions) : ICurrentUser
    {
        public bool IsAuthenticated => authenticated;

        public long? UserId => 1;

        public string Username => "tester";

        public IReadOnlyList<string> Roles => [];

        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(permissions);

        public string CorrelationId { get; set; } = "test";

        public string? ClientIp => null;
    }

    private sealed class FakeUow(List<string> log) : IUnitOfWork
    {
        public int Begins { get; private set; }

        public int Commits { get; private set; }

        public int Rollbacks { get; private set; }

        public ValueTask<DbSession> SessionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> BeginAsync(CancellationToken cancellationToken = default)
        {
            this.Begins++;
            log.Add("begin");
            return Task.FromResult(true);
        }

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            this.Commits++;
            log.Add("commit");
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            this.Rollbacks++;
            log.Add("rollback");
            return Task.CompletedTask;
        }

        public void Leave(bool outermost) => log.Add("leave");
    }

    private sealed class FakeAudit(List<string> log) : IAuditWriter
    {
        public int Flushes { get; private set; }

        public void Record(string action, string entityType, string? entityId, object? before = null, object? after = null, string? note = null)
        {
        }

        public Task FlushAsync(CancellationToken cancellationToken = default)
        {
            this.Flushes++;
            log.Add("flush");
            return Task.CompletedTask;
        }

        public void Committed() => log.Add("committed");

        public void RolledBack() => log.Add("rolledback");
    }
}
