namespace BillingService.Infrastructure.Data;

using BillingService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

// =============================================================================
// BANCO DE DADOS PRÓPRIO DO BILLING-SERVICE
//
// Este DbContext gerencia o schema EXCLUSIVO do microsserviço de faturamento.
// Não existe nenhuma foreign key apontando para o banco do monólito Java.
//
// Desacoplamento de dados:
//   OsId e ClienteId são apenas números inteiros — não são foreign keys.
//   São correlationIds que permitem ao sistema relacionar os dados conceitualmente
//   sem acoplamento físico entre bancos.
//
// Vantagens:
//   1. O banco do billing pode ser escalado, migrado ou substituído
//      independentemente do monólito.
//   2. O schema pode evoluir sem impactar o monólito.
//   3. Sem locks distribuídos entre serviços em operações de escrita.
// =============================================================================
public class BillingDbContext : DbContext
{
    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options) { }

    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Fluent API — configuração de persistência separada do domínio
        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever(); // GUID gerado no domínio

            entity.Property(e => e.InvoiceNumber)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(e => e.TotalAmount)
                  .HasColumnType("decimal(18,2)");

            entity.Property(e => e.Status)
                  .HasConversion<string>() // Enum salvo como string no banco
                  .HasMaxLength(20);

            entity.HasIndex(e => e.OsId).HasDatabaseName("IX_Invoices_OsId");
            entity.HasIndex(e => e.InvoiceNumber).IsUnique();

            // Backing field — EF Core precisa saber que deve usar _lineItems
            // em vez de tentar setar a propriedade IReadOnlyCollection diretamente
            entity.HasMany(e => e.LineItems)
                  .WithOne()
                  .HasForeignKey(i => i.InvoiceId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(e => e.LineItems).HasField("_lineItems")
                  .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<InvoiceLineItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Description)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.UnitPrice)
                  .HasColumnType("decimal(18,2)");
        });
    }
}
