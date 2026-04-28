namespace BillingService.Controllers;

using BillingService.Application.Commands;
using BillingService.Domain.Entities;
using BillingService.Services;
using Microsoft.AspNetCore.Mvc;

// =============================================================================
// CONTROLLER COM DTOs — sem expor entidades de domínio
//
// Contraste com o monólito:
//   - Request/Response são DTOs, nunca entidades JPA/EF
//   - Controle de HTTP status codes explícito
//   - Erros de domínio mapeados para status codes corretos
//   - Rota espelha a que era do monólito (/api/v1/faturamento/*)
//     para que o YARP Gateway possa rotear sem o cliente notar a diferença
// =============================================================================
[ApiController]
[Route("api/v1/faturamento")]
[Produces("application/json")]
public class InvoicesController : ControllerBase
{
    private readonly InvoiceApplicationService _service;
    private readonly ILogger<InvoicesController> _logger;

    public InvoicesController(InvoiceApplicationService service, ILogger<InvoicesController> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <summary>
    /// Cria uma nova fatura para uma OS concluída.
    /// Equivale ao POST /api/v1/faturamento/gerar/{osId} do monólito,
    /// mas com um contrato mais limpo.
    /// </summary>
    [HttpPost("gerar/{osId:long}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateInvoice([FromRoute] long osId, [FromBody] CreateInvoiceRequest request)
    {
        try
        {
            var command = new CreateInvoiceCommand(
                OsId: osId,
                ClienteId: request.ClienteId,
                Items: request.Items.Select(i => new LineItemDto(i.Description, i.Quantity, i.UnitPrice))
            );

            var invoice = await _service.CreateInvoiceAsync(command);
            return CreatedAtAction(nameof(GetById), new { id = invoice.Id }, InvoiceResponse.From(invoice));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse(ex.Message));
        }
        catch (DomainException ex)
        {
            return BadRequest(new ErrorResponse(ex.Message));
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var invoice = await _service.GetByIdAsync(new GetInvoiceByIdQuery(id));
        return invoice is null ? NotFound() : Ok(InvoiceResponse.From(invoice));
    }

    [HttpGet("os/{osId:long}")]
    [ProducesResponseType(typeof(IEnumerable<InvoiceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByOsId([FromRoute] long osId)
    {
        var invoices = await _service.GetByOsIdAsync(new GetInvoicesByOsIdQuery(osId));
        return Ok(invoices.Select(InvoiceResponse.From));
    }

    [HttpGet("pendentes")]
    [ProducesResponseType(typeof(IEnumerable<InvoiceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending()
    {
        var invoices = await _service.GetPendingAsync();
        return Ok(invoices.Select(InvoiceResponse.From));
    }

    /// <summary>
    /// Registra pagamento — equivale ao PUT /api/v1/faturamento/pagar/{faturaId} do monólito
    /// </summary>
    [HttpPut("pagar/{id:guid}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsPaid([FromRoute] Guid id)
    {
        try
        {
            var invoice = await _service.MarkAsPaidAsync(new MarkInvoicePaidCommand(id));
            return Ok(InvoiceResponse.From(invoice));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (DomainException ex)
        {
            return BadRequest(new ErrorResponse(ex.Message));
        }
    }

    [HttpGet("receita-mes")]
    [ProducesResponseType(typeof(RevenueResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMonthlyRevenue([FromQuery] int? year, [FromQuery] int? month)
    {
        var y = year ?? DateTime.UtcNow.Year;
        var m = month ?? DateTime.UtcNow.Month;
        var total = await _service.GetMonthlyRevenueAsync(new GetMonthlyRevenueQuery(y, m));
        return Ok(new RevenueResponse(total, y, m));
    }
}

// -----------------------------------------------------------------------
// DTOs — contrato explícito da API, desacoplado das entidades de domínio
// -----------------------------------------------------------------------

public record CreateInvoiceRequest(
    long ClienteId,
    IEnumerable<LineItemRequest> Items
);

public record LineItemRequest(
    string Description,
    int Quantity,
    decimal UnitPrice
);

public record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    long OsId,
    long ClienteId,
    decimal TotalAmount,
    string Status,
    DateTime IssuedAt,
    DateTime DueDate,
    DateTime? PaidAt,
    IEnumerable<LineItemResponse> LineItems
)
{
    public static InvoiceResponse From(Invoice invoice) => new(
        invoice.Id,
        invoice.InvoiceNumber,
        invoice.OsId,
        invoice.ClienteId,
        invoice.TotalAmount,
        invoice.Status.ToString(),
        invoice.IssuedAt,
        invoice.DueDate,
        invoice.PaidAt,
        invoice.LineItems.Select(i => new LineItemResponse(i.Description, i.Quantity, i.UnitPrice))
    );
}

public record LineItemResponse(string Description, int Quantity, decimal UnitPrice);
public record ErrorResponse(string Error);
public record RevenueResponse(decimal Total, int Year, int Month);
