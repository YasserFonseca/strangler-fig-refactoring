package com.legacyos.event;

import com.legacyos.service.OrdemServicoService;
import org.springframework.amqp.rabbit.annotation.RabbitListener;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Component;

import java.math.BigDecimal;
import java.util.Map;

// =============================================================================
// FASE 4 — Consumidor de eventos do novo billing-service (.NET)
//
// Quando o microsserviço de Faturamento (.NET) cria ou atualiza uma fatura,
// ele publica um evento no RabbitMQ. Este consumer recebe o evento e
// sincroniza o banco legado para manter consistência eventual.
//
// Pattern: Event-Driven Synchronization durante migração Strangler Fig
//
// ⚠️ Este componente tem vida útil limitada — quando a migração terminar
// e o monólito for descomissionado, este consumer é deletado junto.
// =============================================================================
@Component
public class BillingEventConsumer {

    @Autowired
    OrdemServicoService osService;

    /**
     * Consome eventos publicados pelo billing-service .NET.
     *
     * Payload esperado (JSON mapeado como Map):
     * {
     *   "osId": 42,
     *   "numeroFatura": "FAT-2024-ABC12345",
     *   "valor": 1500.00,
     *   "status": "PENDENTE"
     * }
     *
     * A fila "billing.events.legacy-sync" é criada pelo billing-service .NET.
     * O monólito só precisa se inscrever nela.
     */
    @RabbitListener(queues = "${billing.events.queue}")
    public void onBillingEvent(Map<String, Object> payload) {
        try {
            Long osId       = Long.parseLong(payload.get("osId").toString());
            String numero   = payload.get("numeroFatura").toString();
            BigDecimal valor = new BigDecimal(payload.get("valor").toString());
            String status   = payload.get("status").toString();

            osService.sincronizarFaturaDoMicrosservico(osId, numero, valor, status);

            System.out.println("[BillingEventConsumer] Fatura sincronizada — OS: " + osId
                    + " | Fatura: " + numero + " | Status: " + status);

        } catch (Exception e) {
            // ⚠️ Em produção real, aqui entraria um DLQ (Dead Letter Queue)
            // para não perder mensagens em caso de falha de sincronização
            System.err.println("[BillingEventConsumer] ERRO ao processar evento: " + e.getMessage());
        }
    }
}
