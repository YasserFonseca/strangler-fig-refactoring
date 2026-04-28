using Serilog;

// =============================================================================
// API GATEWAY — YARP (Yet Another Reverse Proxy) em .NET 8
//
// Responsabilidade única: ser o ponto de entrada de todo tráfego.
// Nenhuma lógica de negócio aqui. Apenas roteamento e observabilidade.
//
// Portas:
//   Gateway:         http://localhost:7000  ← ponto de entrada único
//   Monólito Java:   http://localhost:8080  ← destino legado
//   BillingService:  http://localhost:5001  ← novo microsserviço .NET
// =============================================================================

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog();

// -----------------------------------------------------------------------
// Registra o YARP como reverse proxy.
// A configuração de rotas e clusters vem do appsettings.json.
// -----------------------------------------------------------------------
builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// Health check do próprio gateway
builder.Services.AddHealthChecks();

var app = builder.Build();

// Middleware de logging para toda request que passa pelo gateway.
// Nota: GetReverseProxyFeature() só fica disponível APÓS o pipeline do YARP processar
// a request — por isso logamos destino e status code após o next().
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var method = context.Request.Method;
    
    Log.Information("[Gateway] {Method} {Path} → roteando...", method, path);
    
    await next();

    // Depois do next() o YARP já preencheu o feature de rota
    var proxyFeature = context.GetReverseProxyFeature();
    var clusterId = proxyFeature?.Route?.Config?.ClusterId ?? "desconhecido";
    
    Log.Information("[Gateway] {Method} {Path} → cluster:{Cluster} ← {StatusCode}",
        method, path, clusterId, context.Response.StatusCode);
});

app.MapHealthChecks("/gateway/health");

// Monta o YARP como handler de todas as outras requests
app.MapReverseProxy();

Log.Information("API Gateway iniciado em http://localhost:7000");
Log.Information("Monólito Java esperado em http://localhost:8080");
Log.Information("BillingService .NET esperado em http://localhost:5001");

app.Run("http://localhost:7000");
