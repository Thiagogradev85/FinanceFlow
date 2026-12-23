using FinanceFlow.Modules.Transactions.Application;
using FinanceFlow.Modules.Transactions.Application.Transactions;
using FinanceFlow.Modules.Transactions.Domain;
using FinanceFlow.SharedKernel;

namespace FinanceFlow.UnitTests;

public class CreateTransferHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid FromAccountId = Guid.NewGuid();
    private static readonly Guid ToAccountId = Guid.NewGuid();
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Handle_ValidTransfer_PersistsBothLegsAndPublishesEventsAfterSave()
    {
        var transactions = new RecordingTransactionRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var eventBus = new RecordingEventBus(unitOfWork);
        var handler = new CreateTransferHandler(transactions, unitOfWork, eventBus);
        var command = new CreateTransferCommand(
            UserId, FromAccountId, ToAccountId, 125m, Today, "Transferência");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(1, transactions.AddRangeCalls);
        Assert.Equal(2, transactions.AddedTransactions.Count);
        Assert.Equal(TransactionDirection.Outflow, transactions.AddedTransactions[0].Direction);
        Assert.Equal(TransactionDirection.Inflow, transactions.AddedTransactions[1].Direction);
        Assert.Equal(FromAccountId, transactions.AddedTransactions[0].AccountId);
        Assert.Equal(ToAccountId, transactions.AddedTransactions[1].AccountId);
        Assert.Equal(
            transactions.AddedTransactions[0].TransferGroupId,
            transactions.AddedTransactions[1].TransferGroupId);
        Assert.Equal(1, unitOfWork.SaveCalls);
        Assert.Equal(2, eventBus.PublishedEvents.Count);
        Assert.All(eventBus.PublishedAfterSave, Assert.True);
        Assert.All(eventBus.PublishedEvents, domainEvent => Assert.IsType<TransactionCreatedDomainEvent>(domainEvent));
    }

    [Fact]
    public async Task Handle_TransferBetweenSameAccount_ReturnsFailureWithoutSideEffects()
    {
        var transactions = new RecordingTransactionRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var eventBus = new RecordingEventBus(unitOfWork);
        var handler = new CreateTransferHandler(transactions, unitOfWork, eventBus);
        var command = new CreateTransferCommand(
            UserId, FromAccountId, FromAccountId, 125m, Today, "Transferência");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(0, transactions.AddRangeCalls);
        Assert.Empty(transactions.AddedTransactions);
        Assert.Equal(0, unitOfWork.SaveCalls);
        Assert.Empty(eventBus.PublishedEvents);
    }

    private sealed class RecordingTransactionRepository : ITransactionRepository
    {
        public List<Transaction> AddedTransactions { get; } = [];
        public int AddRangeCalls { get; private set; }

        public Task AddRangeAsync(IEnumerable<Transaction> transactions, CancellationToken ct = default)
        {
            AddRangeCalls++;
            AddedTransactions.AddRange(transactions);
            return Task.CompletedTask;
        }

        public Task<Transaction?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task AddAsync(Transaction entity, CancellationToken ct = default)
            => throw new NotSupportedException();

        public void Update(Transaction entity)
            => throw new NotSupportedException();

        public void Remove(Transaction entity)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Transaction>> ListByUserAndMonthAsync(Guid userId, int year, int month, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Transaction>> ListByTransferGroupAsync(Guid userId, Guid transferGroupId, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Transaction>> ListRecentByUserAsync(Guid userId, int take, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<(decimal income, decimal expense)> GetMonthTotalsAsync(Guid userId, int year, int month, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<decimal> GetAllTimeNetAsync(Guid userId, DateOnly asOf, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, decimal>> GetAllTimeNetByAccountsAsync(Guid userId, DateOnly asOf, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<MonthCommitmentDto>> GetMonthlyCommittedInstallmentsAsync(Guid userId, DateOnly fromInclusive, DateOnly toExclusive, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<CategoryBreakdownRawDto>> GetCategoryBreakdownAsync(Guid userId, int year, int month, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class RecordingUnitOfWork : ITransactionsUnitOfWork
    {
        public int SaveCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveCalls++;
            return Task.FromResult(2);
        }
    }

    private sealed class RecordingEventBus(RecordingUnitOfWork unitOfWork) : IEventBus
    {
        public List<IDomainEvent> PublishedEvents { get; } = [];
        public List<bool> PublishedAfterSave { get; } = [];

        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
            where TEvent : IDomainEvent
        {
            PublishedEvents.Add(domainEvent);
            PublishedAfterSave.Add(unitOfWork.SaveCalls > 0);
            return Task.CompletedTask;
        }
    }
}