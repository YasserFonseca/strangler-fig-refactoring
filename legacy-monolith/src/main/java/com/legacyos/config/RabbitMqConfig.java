package com.legacyos.config;

import org.springframework.amqp.core.Queue;
import org.springframework.amqp.support.converter.Jackson2JsonMessageConverter;
import org.springframework.amqp.support.converter.MessageConverter;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

// =============================================================================
// Configuração RabbitMQ do monólito — apenas consumer (Fase 4)
//
// O monólito NÃO publica mensagens — apenas consome eventos do billing-service.
// A fila é declarada aqui para garantir que exista quando o consumer tentar
// se inscrever, mesmo que o billing-service ainda não tenha rodado.
// =============================================================================
@Configuration
public class RabbitMqConfig {

    @Value("${billing.events.queue}")
    private String billingEventsQueue;

    /**
     * Declara a fila como durable — mensagens não são perdidas se o broker reiniciar.
     * O billing-service também declara esta fila; declarações idempotentes no RabbitMQ
     * são seguras desde que os parâmetros (durable, exclusive, autoDelete) sejam iguais.
     */
    @Bean
    public Queue billingEventsQueue() {
        return new Queue(billingEventsQueue, true /* durable */);
    }

    /**
     * Conversor JSON para desserializar os eventos do billing-service (.NET)
     * que chegam como JSON no payload da mensagem.
     */
    @Bean
    public MessageConverter jsonMessageConverter() {
        return new Jackson2JsonMessageConverter();
    }
}
