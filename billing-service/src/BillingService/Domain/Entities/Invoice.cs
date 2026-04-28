namespace BillingService.Domain.Entities;

// =============================================================================
// DOMÍNIO DE FATURAMENTO — Isolado, sem dependência do monólito
//
// Contraste com o monólito:
// - Entidades sem anotações de persistência (EF Core usa Fluent API separada)
// - Enums reais em vez de strings mágicas
// - Lógica de negócio encapsulada com métodos expressivos
// - Sem referência cruzada com entidades de outros domínios (OS, Cliente, etc.)
//   — apenas IDs externos como referência fraca (osId, clienteId)
// =============================================================================

public enum InvoiceStatus
{
    Pending,
    Paid,
    Overdue,
    Cancelled
}

public class Invoice
{
    // Construtor privado — só criado via factory method
    private Invoice() { }

    public Guid Id { get; private set; }

    /// <summary>
    /// Referência fraca ao ID da OS no monólito.
    /// NÃO é uma foreign key — é apenas um correlationId entre sistemas.
    /// Este é o desacoplamento chave: o banco deste serviço não referencia
    /// o banco do monólito diretamente.
    /// </summary>
    public long OsId { get; private set; }

    /// <summary>
    /// Referência fraca ao cliente — apenas o ID, sem join entre bancos.
    /// </summary>
    public long ClienteId { get; private set; }

    public string InvoiceNumber { get; private set; } = string.Empty;
    public decimal TotalAmount { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public DateTime DueDate { get; private set; }
    public DateTime? PaidAt { get; private set; }

    private readonly List<InvoiceLineItem> _lineItems = new();
    public IReadOnlyCollection<InvoiceLineItem> LineItems => _lineItems.AsReadOnly();

    // -----------------------------------------------------------------------
    // Factory method — única forma de criar uma Invoice válida
    // -----------------------------------------------------------------------
    public static Invoice Create(long osId, long clienteId, IEnumerable<InvoiceLineItem> items)
    {
        if (!items.Any())
            throw new DomainException("Uma fatura precisa ter pelo menos um item.");

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            OsId = osId,
            ClienteId = clienteId,
            Status = InvoiceStatus.Pending,
            IssuedAt = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(30),
            InvoiceNumber = GenerateInvoiceNumber()
        };

        foreach (var item in items)
            invoice._lineItems.Add(item);

        invoice.TotalAmount = invoice._lineItems.Sum(i => i.UnitPrice * i.Quantity);

        return invoice;
    }

    // -----------------------------------------------------------------------
    // Comportamentos de domínio expressivos
    // -----------------------------------------------------------------------

    public void MarkAsPaid()
    {
        if (Status == InvoiceStatus.Paid)
            throw new DomainException("Fatura já está paga.");

        if (Status == InvoiceStatus.Cancelled)
            throw new DomainException("Não é possível pagar uma fatura cancelada.");

        Status = InvoiceStatus.Paid;
        PaidAt = DateTime.UtcNow;
    }

    public void MarkAsOverdue()
    {
        if (Status != InvoiceStatus.Pending)
            return;

        if (DateTime.UtcNow <= DueDate)
            throw new DomainException("Fatura ainda não venceu.");

        Status = InvoiceStatus.Overdue;
    }

    public void Cancel()
    {
        if (Status == InvoiceStatus.Paid)
            throw new DomainException("Não é possível cancelar uma fatura já paga.");

        Status = InvoiceStatus.Cancelled;
    }

    private static string GenerateInvoiceNumber()
        => $"INV-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
}

public class InvoiceLineItem
{
    private InvoiceLineItem() { }

    public Guid Id { get; private set; }
    public Guid InvoiceId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    public static InvoiceLineItem Create(string description, int quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new DomainException("Quantidade deve ser positiva.");
        if (unitPrice < 0) throw new DomainException("Valor unitário não pode ser negativo.");

        return new InvoiceLineItem
        {
            Id = Guid.NewGuid(),
            Description = description,
            Quantity = quantity,
            UnitPrice = unitPrice
        };
    }
}

// Exceção de domínio — não expõe stack traces para o cliente
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
