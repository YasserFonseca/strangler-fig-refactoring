namespace BillingService.Tests;

using BillingService.Domain.Entities;
using BillingService.Application.Commands;
using BillingService.Services;
using BillingService.Repositories;
using BillingService.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

// =============================================================================
// TESTES UNITÁRIOS DO DOMÍNIO E APPLICATION SERVICE
//
// Demonstra o benefício da Clean Architecture:
//   - Domain e Application testados em isolamento (sem banco, sem RabbitMQ)
//   - Mock simples de IInvoiceRepository e IEventPublisher
//   - Testes expressivos que documentam regras de negócio
// =============================================================================

public class InvoiceDomainTests
{
    [Fact]
    public void Create_WithValidItems_ShouldCalculateTotalCorrectly()
    {
        var items = new[]
        {
            InvoiceLineItem.Create("Mão de obra", 2, 150.00m),
            InvoiceLineItem.Create("Peça de reposição", 1, 89.90m)
        };

        var invoice = Invoice.Create(osId: 42, clienteId: 1, items);

        Assert.Equal(389.90m, invoice.TotalAmount); // 2*150 + 1*89.90
        Assert.Equal(InvoiceStatus.Pending, invoice.Status);
        Assert.StartsWith("INV-", invoice.InvoiceNumber);
    }

    [Fact]
    public void Create_WithNoItems_ShouldThrowDomainException()
    {
        Assert.Throws<DomainException>(() =>
            Invoice.Create(osId: 1, clienteId: 1, items: Array.Empty<InvoiceLineItem>()));
    }

    [Fact]
    public void MarkAsPaid_FromPendingStatus_ShouldSucceed()
    {
        var invoice = CreateValidInvoice();

        invoice.MarkAsPaid();

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.NotNull(invoice.PaidAt);
    }

    [Fact]
    public void MarkAsPaid_WhenAlreadyPaid_ShouldThrowDomainException()
    {
        var invoice = CreateValidInvoice();
        invoice.MarkAsPaid();

        Assert.Throws<DomainException>(() => invoice.MarkAsPaid());
    }

    [Fact]
    public void Cancel_WhenAlreadyPaid_ShouldThrowDomainException()
    {
        var invoice = CreateValidInvoice();
        invoice.MarkAsPaid();

        Assert.Throws<DomainException>(() => invoice.Cancel());
    }

    [Fact]
    public void CreateLineItem_WithZeroQuantity_ShouldThrowDomainException()
    {
        Assert.Throws<DomainException>(() =>
            InvoiceLineItem.Create("Item", quantity: 0, unitPrice: 10m));
    }

    private static Invoice CreateValidInvoice()
    {
        return Invoice.Create(1, 1, new[]
        {
            InvoiceLineItem.Create("Serviço", 1, 100m)
        });
    }
}

public class InvoiceApplicationServiceTests
{
    private readonly Mock<IInvoiceRepository> _repoMock = new();
    private readonly Mock<IEventPublisher> _publisherMock = new();
    private readonly InvoiceApplicationService _sut;

    public InvoiceApplicationServiceTests()
    {
        _sut = new InvoiceApplicationService(
            _repoMock.Object,
            _publisherMock.Object,
            NullLogger<InvoiceApplicationService>.Instance
        );
    }

    [Fact]
    public async Task CreateInvoice_WhenOsAlreadyHasInvoice_ShouldThrowInvalidOperation()
    {
        _repoMock.Setup(r => r.ExistsByOsIdAsync(42)).ReturnsAsync(true);

        var command = new CreateInvoiceCommand(
            OsId: 42,
            ClienteId: 1,
            Items: new[] { new LineItemDto("Serviço", 1, 100m) }
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CreateInvoiceAsync(command));
    }

    [Fact]
    public async Task CreateInvoice_Success_ShouldPublishInvoiceCreatedEvent()
    {
        _repoMock.Setup(r => r.ExistsByOsIdAsync(It.IsAny<long>())).ReturnsAsync(false);
        _repoMock.Setup(r => r.AddAsync(It.IsAny<Invoice>())).Returns(Task.CompletedTask);
        _publisherMock.Setup(p => p.PublishAsync(It.IsAny<object>(), It.IsAny<string>()))
                      .Returns(Task.CompletedTask);

        var command = new CreateInvoiceCommand(
            OsId: 10,
            ClienteId: 5,
            Items: new[] { new LineItemDto("Serviço de TI", 3, 200m) }
        );

        var invoice = await _sut.CreateInvoiceAsync(command);

        Assert.Equal(600m, invoice.TotalAmount);

        // Verifica que o evento foi publicado para o monólito sincronizar
        _publisherMock.Verify(
            p => p.PublishAsync(It.IsAny<object>(), "billing.invoice.created"),
            Times.Once
        );
    }

    [Fact]
    public async Task MarkAsPaid_WhenInvoiceNotFound_ShouldThrowKeyNotFoundException()
    {
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Invoice?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _sut.MarkAsPaidAsync(new MarkInvoicePaidCommand(Guid.NewGuid())));
    }
}
