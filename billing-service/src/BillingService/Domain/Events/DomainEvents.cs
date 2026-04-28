namespace BillingService.Domain.Events;

// =============================================================================
// EVENTOS DE DOMÍNIO
//
// Publicados no RabbitMQ quando algo relevante acontece no billing-service.
// O monólito Java consome esses eventos para sincronizar seu banco legado.
//
// Contratos de mensagem versionados:
//   - Sempre adicionar campos novos (nunca remover ou renomear)
//   - Se uma mudança breaking for necessária, criar v2 do evento
// =============================================================================

/// <summary>
/// Publicado quando uma fatura é criada pelo novo billing-service.
/// O monólito Java consome este evento e cria um registro espelho
/// na tabela legada de faturas para manter consistência eventual.
/// </summary>
public record InvoiceCreatedEvent(
    Guid InvoiceId,
    string InvoiceNumber,
    long OsId,
    long ClienteId,
    decimal TotalAmount,
    string Status,        // "PENDENTE" — string em português para compatibilidade com o legado
    DateTime IssuedAt,
    DateTime DueDate
)
{
    public const string RoutingKey = "billing.invoice.created";
    public const string ExchangeName = "billing.events";
}

/// <summary>
/// Publicado quando o status de uma fatura muda.
/// Permite que o monólito mantenha seu registro espelho atualizado.
/// </summary>
public record InvoiceStatusChangedEvent(
    Guid InvoiceId,
    string InvoiceNumber,
    long OsId,
    string OldStatus,
    string NewStatus,
    DateTime ChangedAt
)
{
    public const string RoutingKey = "billing.invoice.status_changed";
    public const string ExchangeName = "billing.events";
}
