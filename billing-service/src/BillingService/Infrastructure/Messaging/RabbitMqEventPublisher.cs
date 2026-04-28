namespace BillingService.Infrastructure.Messaging;

using BillingService.Domain.Events;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

// =============================================================================
// FASE 4 — Publisher de Eventos para o Monólito Java
//
// Quando o billing-service cria ou atualiza uma fatura, publica um evento
// neste exchange. O monólito Java tem uma fila vinculada ao exchange e
// consome os eventos para sincronizar seu banco legado.
//
// Topologia RabbitMQ:
//   Exchange:  billing.events  (type: topic)
//   Rotas:     billing.invoice.created
//              billing.invoice.status_changed
//   Filas:
//     billing.events.legacy-sync  ← consumida pelo monólito Java
//     billing.events.audit-log    ← para futuros consumers (auditoria, etc.)
//
// Por que topic exchange e não direct?
//   Topic permite que novos consumers se inscrevam em subconjuntos de eventos
//   sem alterar o publisher. Ex: um serviço de auditoria pode assinar
//   "billing.invoice.*" e receber tudo sem que o publisher saiba.
// =============================================================================
public interface IEventPublisher
{
    Task PublishAsync(object @event, string routingKey);
}

public class RabbitMqEventPublisher : IEventPublisher, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private const string ExchangeName = "billing.events";

    public RabbitMqEventPublisher(string connectionString)
    {
        var factory = new ConnectionFactory { Uri = new Uri(connectionString) };
        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        // Declara o exchange como topic — idempotente
        _channel.ExchangeDeclare(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false
        );

        // Declara e vincula a fila que o monólito vai consumir
        _channel.QueueDeclare(
            queue: "billing.events.legacy-sync",
            durable: true,
            exclusive: false,
            autoDelete: false
        );

        _channel.QueueBind(
            queue: "billing.events.legacy-sync",
            exchange: ExchangeName,
            routingKey: "billing.invoice.*" // Recebe todos os eventos de invoice
        );
    }

    public async Task PublishAsync(object @event, string routingKey)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(@event));

        var properties = _channel.CreateBasicProperties();
        properties.Persistent = true;         // Mensagem sobrevive a restart do broker
        properties.ContentType = "application/json";
        properties.MessageId = Guid.NewGuid().ToString();
        properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        _channel.BasicPublish(
            exchange: ExchangeName,
            routingKey: routingKey,
            basicProperties: properties,
            body: body
        );

        await Task.CompletedTask; // RabbitMQ.Client v6 é síncrono; mantemos async na interface
    }

    public void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
    }
}
