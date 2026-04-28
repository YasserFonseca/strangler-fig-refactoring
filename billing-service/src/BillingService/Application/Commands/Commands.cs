namespace BillingService.Application.Commands;

using BillingService.Domain.Entities;

// =============================================================================
// APPLICATION LAYER — Commands e Queries (CQRS lite)
//
// Não usa MediatR para manter o projeto simples e demonstrar o conceito
// sem adicionar dependências desnecessárias para o portfólio.
// =============================================================================

// -----------------------------------------------------------------------
// COMMANDS (escrita)
// -----------------------------------------------------------------------

public record CreateInvoiceCommand(
    long OsId,
    long ClienteId,
    IEnumerable<LineItemDto> Items
);

public record LineItemDto(
    string Description,
    int Quantity,
    decimal UnitPrice
);

public record MarkInvoicePaidCommand(Guid InvoiceId);
public record MarkInvoiceOverdueCommand(Guid InvoiceId);
public record CancelInvoiceCommand(Guid InvoiceId);

// -----------------------------------------------------------------------
// QUERIES (leitura)
// -----------------------------------------------------------------------

public record GetInvoiceByIdQuery(Guid InvoiceId);
public record GetInvoicesByOsIdQuery(long OsId);
public record GetPendingInvoicesQuery();
public record GetMonthlyRevenueQuery(int Year, int Month);
