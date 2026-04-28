namespace BillingService.Services;

using BillingService.Application.Commands;
using BillingService.Domain.Entities;
using BillingService.Domain.Events;
using BillingService.Infrastructure.Messaging;
using BillingService.Repositories;

// =============================================================================
// APPLICATION SERVICE — Orquestra domínio, repositório e mensageria
//
// Contraste com o monólito (God Class de 300 linhas fazendo tudo):
//   - Responsabilidade única: orquestrar o fluxo de faturamento
//   - Sem acesso direto a banco (só via IInvoiceRepository)
//   - Sem lógica de negócio (delegada ao domínio — Invoice.MarkAsPaid(), etc.)
//   - Publica eventos ao final de cada operação de escrita
// =============================================================================
public class InvoiceApplicationService
{
    private readonly IInvoiceRepository _repository;
    private readonly IEventPublisher _eventPublisher;
    private readonly ILogger<InvoiceApplicationService> _logger;

    public InvoiceApplicationService(
        IInvoiceRepository repository,
        IEventPublisher eventPublisher,
        ILogger<InvoiceApplicationService> logger)
    {
        _repository = repository;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<Invoice> CreateInvoiceAsync(CreateInvoiceCommand command)
    {
        // Idempotência: se já existe fatura para esta OS, retorna a existente
        if (await _repository.ExistsByOsIdAsync(command.OsId))
            throw new InvalidOperationException($"Já existe fatura para a OS {command.OsId}.");

        var lineItems = command.Items.Select(i =>
            InvoiceLineItem.Create(i.Description, i.Quantity, i.UnitPrice));

        var invoice = Invoice.Create(command.OsId, command.ClienteId, lineItems);

        await _repository.AddAsync(invoice);

        // Publica evento para o monólito sincronizar seu banco legado
        var @event = new InvoiceCreatedEvent(
            InvoiceId: invoice.Id,
            InvoiceNumber: invoice.InvoiceNumber,
            OsId: invoice.OsId,
            ClienteId: invoice.ClienteId,
            TotalAmount: invoice.TotalAmount,
            Status: "PENDENTE",    // Legado usa português
            IssuedAt: invoice.IssuedAt,
            DueDate: invoice.DueDate
        );

        await _eventPublisher.PublishAsync(@event, InvoiceCreatedEvent.RoutingKey);
        _logger.LogInformation("Fatura {InvoiceNumber} criada para OS {OsId}", invoice.InvoiceNumber, invoice.OsId);

        return invoice;
    }

    public async Task<Invoice> MarkAsPaidAsync(MarkInvoicePaidCommand command)
    {
        var invoice = await _repository.GetByIdAsync(command.InvoiceId)
            ?? throw new KeyNotFoundException($"Fatura {command.InvoiceId} não encontrada.");

        var oldStatus = invoice.Status.ToString();
        invoice.MarkAsPaid(); // Lógica no domínio, não aqui

        await _repository.UpdateAsync(invoice);

        var @event = new InvoiceStatusChangedEvent(
            InvoiceId: invoice.Id,
            InvoiceNumber: invoice.InvoiceNumber,
            OsId: invoice.OsId,
            OldStatus: oldStatus,
            NewStatus: "PAGO",
            ChangedAt: DateTime.UtcNow
        );

        await _eventPublisher.PublishAsync(@event, InvoiceStatusChangedEvent.RoutingKey);
        return invoice;
    }

    public async Task<Invoice> MarkAsOverdueAsync(MarkInvoiceOverdueCommand command)
    {
        var invoice = await _repository.GetByIdAsync(command.InvoiceId)
            ?? throw new KeyNotFoundException($"Fatura {command.InvoiceId} não encontrada.");

        invoice.MarkAsOverdue();
        await _repository.UpdateAsync(invoice);

        await _eventPublisher.PublishAsync(
            new InvoiceStatusChangedEvent(invoice.Id, invoice.InvoiceNumber, invoice.OsId, "PENDENTE", "VENCIDO", DateTime.UtcNow),
            InvoiceStatusChangedEvent.RoutingKey
        );

        return invoice;
    }

    public async Task<Invoice?> GetByIdAsync(GetInvoiceByIdQuery query)
        => await _repository.GetByIdAsync(query.InvoiceId);

    public async Task<IEnumerable<Invoice>> GetByOsIdAsync(GetInvoicesByOsIdQuery query)
        => await _repository.GetByOsIdAsync(query.OsId);

    public async Task<IEnumerable<Invoice>> GetPendingAsync()
        => await _repository.GetPendingAsync();

    public async Task<decimal> GetMonthlyRevenueAsync(GetMonthlyRevenueQuery query)
        => await _repository.GetMonthlyRevenueAsync(query.Year, query.Month);
}
