using BillingService.Infrastructure.Data;
using BillingService.Infrastructure.Messaging;
using BillingService.Repositories;
using BillingService.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// -----------------------------------------------------------------------
// Banco de dados PRÓPRIO do billing-service
// Totalmente isolado do banco do monólito Java
// -----------------------------------------------------------------------
builder.Services.AddDbContext<BillingDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("BillingDb")));

// -----------------------------------------------------------------------
// Dependências da aplicação
// -----------------------------------------------------------------------
builder.Services.AddScoped<IInvoiceRepository, InvoiceRepository>();
builder.Services.AddScoped<InvoiceApplicationService>();

// Publisher de eventos para o RabbitMQ
var rabbitMqUrl = builder.Configuration["RabbitMq:Url"] ?? "amqp://guest:guest@localhost:5672";
builder.Services.AddSingleton<IEventPublisher>(_ => new RabbitMqEventPublisher(rabbitMqUrl));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "BillingService API",
        Version = "v1",
        Description = "Microsserviço de Faturamento — fase 3 do Strangler Fig Pattern"
    });
});

builder.Services.AddHealthChecks()
    .AddSqlServer(
        builder.Configuration.GetConnectionString("BillingDb")!,
        name: "billing-db"
    );

var app = builder.Build();

// Auto-migrate na inicialização (em produção real, migrations seriam parte do deploy pipeline)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
    await db.Database.MigrateAsync();
}

app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHealthChecks("/health");

Log.Information("BillingService iniciado em http://localhost:5001");
Log.Information("Swagger disponível em http://localhost:5001/swagger");

app.Run("http://localhost:5001");
