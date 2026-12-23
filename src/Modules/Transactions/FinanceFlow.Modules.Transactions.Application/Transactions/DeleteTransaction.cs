using FinanceFlow.Modules.Transactions.Domain;
using FinanceFlow.SharedKernel;
using MediatR;

namespace FinanceFlow.Modules.Transactions.Application.Transactions;

public sealed record DeleteTransactionCommand(Guid Id, Guid UserId) : IRequest<Result>;

public sealed class DeleteTransactionHandler(
    ITransactionRepository transactions,
    ITransactionsUnitOfWork uow) : IRequestHandler<DeleteTransactionCommand, Result>
{
    public async Task<Result> Handle(DeleteTransactionCommand cmd, CancellationToken ct)
    {
        var transaction = await transactions.GetByIdAsync(cmd.Id, ct);
        if (transaction is null || transaction.UserId != cmd.UserId)
            return Result.Failure(AppError.NotFound("transaction.not_found", "Transação não encontrada."));

        if (transaction.Type == TransactionType.Transfer)
        {
            if (transaction.TransferGroupId is not Guid transferGroupId)
                return Result.Failure(AppError.Conflict("transfer.incomplete", "Transferência incompleta; não foi possível excluí-la."));

            var legs = await transactions.ListByTransferGroupAsync(cmd.UserId, transferGroupId, ct);
            if (legs.Count != 2 || !legs.Any(leg => leg.Id == transaction.Id) ||
                legs.Any(leg => leg.Type != TransactionType.Transfer))
                return Result.Failure(AppError.Conflict("transfer.incomplete", "Transferência incompleta; não foi possível excluí-la."));

            foreach (var leg in legs)
            {
                leg.SoftDelete();
                transactions.Update(leg);
            }
        }
        else
        {
            transaction.SoftDelete();
            transactions.Update(transaction);
        }

        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
