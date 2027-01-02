using System.Net;
using System.Security.Claims;
using System.Text.Json;
using EventsWorld.IntegrationTests.Infrastructure;
using EventsWorld.Modules.Audit.Application;
using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Modules.Audit.Infrastructure.Persistence;
using EventsWorld.Shared.Infrastructure.Auth;
using EventsWorld.Shared.Infrastructure.Data;
using EventsWorld.Shared.Kernel.CQRS;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.IntegrationTests.Audit;

/// <summary>
/// End-to-end integration tests for <see cref="IAuditLog"/> and <see cref="GetAuditLogsQueryHandler"/>
/// against real PostgreSQL 17 (TS-009 acceptance criteria).
/// </summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class AuditLogTests(PostgresFixture database)
{
    [Fact]
    public async Task Record_IsNotPersisted_WhenTransactionRollsBack()
    {
        var entityId = Guid.CreateVersion7();

        using (var scope = database.Api.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var auditLog = scope.ServiceProvider.GetRequiredService<IAuditLog>();

            await unitOfWork.BeginTransactionAsync();
            auditLog.Record(
                AuditActions.PaymentApproved,
                new AuditEntity(AuditEntityTypes.PaymentSubmission, entityId),
                reason: "Will roll back");

            await unitOfWork.RollbackAsync();
        }

        using var readScope = database.Api.Services.CreateScope();
        var db = readScope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var exists = await db.AuditLogs.AsNoTracking().AnyAsync(e => e.EntityId == entityId);

        Assert.False(exists);
    }

    [Fact]
    public async Task Record_IsPersisted_WithSanitizedPayloads_WhenTransactionCommits()
    {
        var entityId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        using (var scope = database.Api.Services.CreateScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var auditLog = scope.ServiceProvider.GetRequiredService<IAuditLog>();

            auditLog.Record(
                AuditActions.ParticipantEdited,
                new AuditEntity(AuditEntityTypes.Registration, entityId, eventId),
                before: new { fullName = "Ana Gómez", email = "ana@example.com", password = "old-secret", objectKey = "vouchers/old.jpg" },
                after: new { fullName = "Ana María Gómez", email = "ana@example.com", token = "jwt-secret", fileKey = "vouchers/new.jpg" },
                reason: "Typo correction");

            await unitOfWork.CommitAsync();
        }

        using var readScope = database.Api.Services.CreateScope();
        var db = readScope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var row = await db.AuditLogs.AsNoTracking().SingleAsync(e => e.EntityId == entityId);

        Assert.Equal(AuditActions.ParticipantEdited, row.Action);
        Assert.Equal(AuditEntityTypes.Registration, row.EntityType);
        Assert.Equal(eventId, row.EventId);
        Assert.Equal("Typo correction", row.Reason);
        Assert.Equal(AuditActorType.System, row.ActorType);

        Assert.NotNull(row.Before);
        Assert.NotNull(row.After);
        using var beforeDoc = JsonDocument.Parse(row.Before);
        using var afterDoc = JsonDocument.Parse(row.After);

        Assert.Equal("Ana Gómez", beforeDoc.RootElement.GetProperty("fullName").GetString());
        Assert.Equal("ana@example.com", beforeDoc.RootElement.GetProperty("email").GetString());
        Assert.Equal("[REDACTED]", beforeDoc.RootElement.GetProperty("password").GetString());
        Assert.Equal("[REDACTED]", beforeDoc.RootElement.GetProperty("objectKey").GetString());

        Assert.Equal("Ana María Gómez", afterDoc.RootElement.GetProperty("fullName").GetString());
        Assert.Equal("[REDACTED]", afterDoc.RootElement.GetProperty("token").GetString());
        Assert.Equal("[REDACTED]", afterDoc.RootElement.GetProperty("fileKey").GetString());
    }

    [Fact]
    public async Task Record_ResolvesUserActorAndClientIp_FromHttpContext()
    {
        var userId = Guid.CreateVersion7();
        var entityId = Guid.CreateVersion7();
        var clientIp = IPAddress.Parse("181.188.15.42");

        using (var scope = database.Api.Services.CreateScope())
        {
            var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", userId.ToString())],
                    AuthSchemes.Supabase)),
            };
            httpContext.Connection.RemoteIpAddress = clientIp;
            httpContextAccessor.HttpContext = httpContext;
            try
            {
                var auditLog = scope.ServiceProvider.GetRequiredService<IAuditLog>();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                auditLog.Record(
                    AuditActions.EventPublished,
                    new AuditEntity(AuditEntityTypes.Event, entityId, entityId));

                await unitOfWork.CommitAsync();
            }
            finally
            {
                httpContextAccessor.HttpContext = null;
            }
        }

        using var readScope = database.Api.Services.CreateScope();
        var db = readScope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var row = await db.AuditLogs.AsNoTracking().SingleAsync(e => e.EntityId == entityId);

        Assert.Equal(AuditActorType.User, row.ActorType);
        Assert.Equal(userId, row.ActorUserId);
        Assert.Null(row.ActorRegistrationId);
        Assert.Equal(clientIp, row.Ip);
    }

    [Fact]
    public async Task Record_ResolvesParticipantActorAndClientIp_FromHttpContext()
    {
        var registrationId = Guid.CreateVersion7();
        var clientIp = IPAddress.Parse("200.87.10.20");

        using (var scope = database.Api.Services.CreateScope())
        {
            var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ParticipantClaims.RegistrationId, registrationId.ToString())],
                    AuthSchemes.Participant)),
            };
            httpContext.Connection.RemoteIpAddress = clientIp;
            httpContextAccessor.HttpContext = httpContext;
            try
            {
                var auditLog = scope.ServiceProvider.GetRequiredService<IAuditLog>();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                auditLog.Record(
                    AuditActions.LoginFailed,
                    new AuditEntity(AuditEntityTypes.Registration, registrationId));

                await unitOfWork.CommitAsync();
            }
            finally
            {
                httpContextAccessor.HttpContext = null;
            }
        }

        using var readScope = database.Api.Services.CreateScope();
        var db = readScope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var row = await db.AuditLogs.AsNoTracking().SingleAsync(e => e.EntityId == registrationId);

        Assert.Equal(AuditActorType.Participant, row.ActorType);
        Assert.Null(row.ActorUserId);
        Assert.Equal(registrationId, row.ActorRegistrationId);
        Assert.Equal(clientIp, row.Ip);
    }

    [Fact]
    public async Task GetAuditLogsQueryHandler_FiltersAndPaginates()
    {
        var eventId = Guid.CreateVersion7();
        var actorUserId = Guid.CreateVersion7();

        using (var scope = database.Api.Services.CreateScope())
        {
            var auditLog = scope.ServiceProvider.GetRequiredService<IAuditLog>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            for (var i = 0; i < 3; i++)
            {
                auditLog.Record(
                    AuditActions.PaymentApproved,
                    new AuditEntity(AuditEntityTypes.PaymentSubmission, Guid.CreateVersion7(), eventId),
                    reason: $"Approval {i}",
                    actor: AuditActor.User(actorUserId));
            }

            auditLog.Record(
                AuditActions.EventSuspended,
                new AuditEntity(AuditEntityTypes.Event, eventId, eventId),
                reason: "Unrelated action",
                actor: AuditActor.User(actorUserId));

            await unitOfWork.CommitAsync();
        }

        using var readScope = database.Api.Services.CreateScope();
        var handler = readScope.ServiceProvider.GetRequiredService<IQueryHandler<GetAuditLogsQuery, AuditLogPage>>();

        var result = await handler.HandleAsync(new GetAuditLogsQuery(
            Action: AuditActions.PaymentApproved,
            EntityType: AuditEntityTypes.PaymentSubmission,
            ActorUserId: actorUserId,
            EventId: eventId,
            Page: 1,
            PageSize: 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Total);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(2, result.Value.PageSize);
        Assert.All(result.Value.Items, item =>
        {
            Assert.Equal(AuditActions.PaymentApproved, item.Action);
            Assert.Equal(actorUserId, item.ActorUserId);
            Assert.Equal(eventId, item.EventId);
        });
    }
}
