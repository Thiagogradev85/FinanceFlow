using FinanceFlow.Modules.Transactions.Application;
using FinanceFlow.Modules.Transactions.Application.Transactions;
using FinanceFlow.Modules.Transactions.Domain;
using FinanceFlow.SharedKernel;

namespace FinanceFlow.UnitTests;

public class DeleteTransactionHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_TransferenciaCompleta_ExcluiAsDuasPernas(bool selectOutLeg)
    {
        var userId = Guid.NewGuid();
        var (outLeg, inLeg) = Transaction.CreateTransferPair(
            userId, Guid.NewGuid(), Guid.NewGuid(), 100m, "BRL", new DateOnly(2026, 12, 23), "Transferência").Value;
        var repo = new FakeTransactionRepository([outLeg, inLeg]);
        var uow = new RecordingUnitOfWork();
        var handler = new DeleteTransactionHandler(repo, uow);

        var result = await handler.Handle(new DeleteTransactionCommand(selectOutLeg ? outLeg.Id : inLeg.Id, userId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(outLeg.IsDeleted);
        Assert.True(inLeg.IsDeleted);
        Assert.Equal(1, uow.SaveCalls);
    }

    [Fact]
    public async Task Handle_TransferenciaIncompleta_RetornaConflitoSemExcluir()
    {
        var userId = Guid.NewGuid();
        var (outLeg, _) = Transaction.CreateTransferPair(
            userId, Guid.NewGuid(), Guid.NewGuid(), 100m, "BRL", new DateOnly(2026, 12, 23), "Transferência").Value;
        var repo = new FakeTransactionRepository([outLeg]);
        var uow = new RecordingUnitOfWork();
        var handler = new DeleteTransactionHandler(repo, uow);

        var result = await handler.Handle(new DeleteTransactionCommand(outLeg.Id, userId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
        Assert.False(outLeg.IsDeleted);
        Assert.Equal(0, uow.SaveCalls);
    }

    [Fact]
    public async Task Handle_TransacaoDeOutroUsuario_NaoExclui()
    {
        var (outLeg, inLeg) = Transaction.CreateTransferPair(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 100m, "BRL", new DateOnly(2026, 12, 23), "Transferência").Value;
        var repo = new FakeTransactionRepository([outLeg, inLeg]);
        var uow = new RecordingUnitOfWork();
        var handler = new DeleteTransactionHandler(repo, uow);

        var result = await handler.Handle(new DeleteTransactionCommand(outLeg.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error!.Type);
        Assert.False(outLeg.IsDeleted);
        Assert.False(inLeg.IsDeleted);
        Assert.Equal(0, uow.SaveCalls);
    }

    [Fact]
    public async Task Handle_Despesa_ExcluiSomenteATransacao()
    {
        var userId = Guid.NewGuid();
        var expense = Transaction.CreateIncomeOrExpense(
            userId, Guid.NewGuid(), Guid.NewGuid(), TransactionType.Expense, 50m, "BRL", new DateOnly(2026, 12, 23), "Despesa").Value;
        var repo = new FakeTransactionRepository([expense]);
        var uow = new RecordingUnitOfWork();
        var handler = new DeleteTransactionHandler(repo, uow);

        var result = await handler.Handle(new DeleteTransactionCommand(expense.Id, userId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(expense.IsDeleted);
        Assert.Equal(1, uow.SaveCalls);
    }

    private sealed class RecordingUnitOfWork : ITransactionsUnitOfWork
    {
        public int SaveCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveCalls++;
            return Task.FromResult(1);
        }
    }
}
