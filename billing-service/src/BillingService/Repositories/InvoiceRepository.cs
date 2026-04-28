namespace BillingService.Repositories;

using BillingService.Domain.Entities;
using BillingService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

// -----------------------------------------------------------------------
// Interface do repositório — domínio não conhece EF Core
// -----------------------------------------------------------------------
public interface IInvoiceRepository
{
    Task<Invoice?> GetByIdAsync(Guid id);
    Task<IEnumerable<Invoice>> GetByOsIdAsync(long osId);
    Task<IEnumerable<Invoice>> GetPendingAsync();
    Task<decimal> GetMonthlyRevenueAsync(int year, int month);
    Task<bool> ExistsByOsIdAsync(long osId);
    Task AddAsync(Invoice invoice);
    Task UpdateAsync(Invoice invoice);
}

// -----------------------------------------------------------------------
// Implementação com EF Core — isolada na camada de Infrastructure
// -----------------------------------------------------------------------
public class InvoiceRepository : IInvoiceRepository
{
    private readonly BillingDbContext _context;

    public InvoiceRepository(BillingDbContext context)
    {
        _context = context;
    }

    public async Task<Invoice?> GetByIdAsync(Guid id)
        => await _context.Invoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id);

    public async Task<IEnumerable<Invoice>> GetByOsIdAsync(long osId)
        => await _context.Invoices
            .Include(i => i.LineItems)
            .Where(i => i.OsId == osId)
            .ToListAsync();

    public async Task<IEnumerable<Invoice>> GetPendingAsync()
        => await _context.Invoices
            .Where(i => i.Status == InvoiceStatus.Pending)
            .ToListAsync();

    public async Task<decimal> GetMonthlyRevenueAsync(int year, int month)
        => await _context.Invoices
            .Where(i => i.Status == InvoiceStatus.Paid
                     && i.PaidAt.HasValue
                     && i.PaidAt.Value.Year == year
                     && i.PaidAt.Value.Month == month)
            .SumAsync(i => i.TotalAmount);

    public async Task<bool> ExistsByOsIdAsync(long osId)
        => await _context.Invoices.AnyAsync(i => i.OsId == osId);

    public async Task AddAsync(Invoice invoice)
    {
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Invoice invoice)
    {
        _context.Invoices.Update(invoice);
        await _context.SaveChangesAsync();
    }
}
