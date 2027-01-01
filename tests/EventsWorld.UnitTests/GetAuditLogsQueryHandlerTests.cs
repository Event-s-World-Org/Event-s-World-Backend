using EventsWorld.Modules.Audit.Application;
using EventsWorld.Modules.Audit.Domain;

namespace EventsWorld.UnitTests;

public sealed class GetAuditLogsQueryHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task HandleAsync_ReturnsInvalidPage_WhenPageIsLessThanOne(int page)
    {
        var store = new FakeAuditLogStore();
        var handler = new GetAuditLogsQueryHandler(store);

        var result = await handler.HandleAsync(new GetAuditLogsQuery(Page: page));

        Assert.True(result.IsFailure);
        Assert.Equal(AuditErrors.InvalidPage.Code, result.Error.Code);
        Assert.Null(store.LastQuery);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(GetAuditLogsQuery.MaxPageSize + 1)]
    public async Task HandleAsync_ReturnsInvalidPageSize_WhenOutOfRange(int pageSize)
    {
        var store = new FakeAuditLogStore();
        var handler = new GetAuditLogsQueryHandler(store);

        var result = await handler.HandleAsync(new GetAuditLogsQuery(PageSize: pageSize));

        Assert.True(result.IsFailure);
        Assert.Equal(AuditErrors.InvalidPageSize.Code, result.Error.Code);
        Assert.Null(store.LastQuery);
    }

    [Fact]
    public async Task HandleAsync_ReturnsInvalidDateRange_WhenFromIsAfterTo()
    {
        var store = new FakeAuditLogStore();
        var handler = new GetAuditLogsQueryHandler(store);
        var now = DateTimeOffset.UtcNow;

        var result = await handler.HandleAsync(new GetAuditLogsQuery(From: now, To: now.AddMinutes(-1)));

        Assert.True(result.IsFailure);
        Assert.Equal(AuditErrors.InvalidDateRange.Code, result.Error.Code);
        Assert.Null(store.LastQuery);
    }

    [Fact]
    public async Task HandleAsync_DelegatesToStore_WhenQueryIsValid()
    {
        var store = new FakeAuditLogStore();
        var handler = new GetAuditLogsQueryHandler(store);
        var query = new GetAuditLogsQuery(Page: 2, PageSize: 25);

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Same(query, store.LastQuery);
        Assert.Equal(2, result.Value.Page);
        Assert.Equal(25, result.Value.PageSize);
    }

    private sealed class FakeAuditLogStore : IAuditLogStore
    {
        public GetAuditLogsQuery? LastQuery { get; private set; }

        public void Add(AuditLogEntry entry) => throw new NotSupportedException();

        public Task<AuditLogPage> QueryAsync(GetAuditLogsQuery query, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(new AuditLogPage([], query.Page, query.PageSize, 0));
        }
    }
}
