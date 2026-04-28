# Strangler Fig Pattern — Migração Monólito → Microsserviços

> **Estudo de caso prático de refatoração arquitetural.**  
> De um monólito Java acoplado para uma arquitetura de microsserviços em .NET 8,  
> sem parar a operação e invisível para o cliente.

---

## O Problema que este projeto resolve

Toda empresa com mais de 5 anos de produto tem um monólito que ninguém quer tocar.
Escalar uma funcionalidade exige escalar o sistema todo. Uma mudança em faturamento quebra o cadastro de clientes. O deploy é um ritual de meia hora com janela de manutenção.

A solução óbvia — "vamos reescrever tudo do zero" — é a que mais mata startups e gera projetos cancelados no meio. O **Strangler Fig Pattern** é a alternativa: migrar fatia por fatia, enquanto o sistema antigo continua em produção, até que não sobra mais nada para estrangular.

---

## Arquitetura

```
                         ┌─────────────────────────────────────┐
  Cliente (React/cURL)   │         API Gateway (YARP)          │
  ──────────────────────►│         http://localhost:7000        │
                         └─────────────┬──────────┬────────────┘
                                       │          │
                          /faturamento/*          │ resto do tráfego
                                       │          │
                    ┌──────────────────▼──┐  ┌────▼──────────────────┐
                    │  billing-service    │  │  Monólito Java         │
                    │  .NET 8             │  │  Spring Boot 2.7       │
                    │  :5001              │  │  :8080                 │
                    │                     │  │                        │
                    │  ┌───────────────┐  │  │  ┌──────────────────┐ │
                    │  │  billing_db   │  │  │  │  legacyos_db     │ │
                    │  │  (SQL Server) │  │  │  │  (PostgreSQL)    │ │
                    │  └───────────────┘  │  │  └──────────────────┘ │
                    └──────────┬──────────┘  └─────────┬─────────────┘
                               │                       │
                               │  RabbitMQ Events      │
                               └──────────►────────────┘
                                  billing.invoice.*
                                  (Fase 4: sincronização)
```

### Portas

| Serviço | Porta | Responsabilidade |
|---|---|---|
| API Gateway (YARP) | 7000 | Ponto de entrada único |
| Monólito Java | 8080 | OS, Clientes, Técnicos (legado) |
| BillingService (.NET) | 5001 | Faturamento (novo) |
| RabbitMQ Management | 15672 | Monitor de filas |

---

## As 4 Fases do Strangler Fig

### Fase 1 — O Monólito Podre (`/legacy-monolith`)

Sistema de Gestão de Ordens de Serviço em Java 11 + Spring Boot 2.7 + PostgreSQL.

**Problemas intencionais documentados no código:**
- `OrdemDeServico` carrega `FaturaItem` diretamente — domínios misturados numa entidade só
- `OrdemServicoService` é uma God Class: faz OS, Faturamento E Relatórios
- Todas as relações JPA com `FetchType.EAGER` — cada query puxa o grafo inteiro do banco
- Entidades retornadas diretamente no controller (sem DTOs) — mudança de schema quebra a API
- Strings mágicas (`"ABERTO"`, `"FATURADO"`) espalhadas por todo o código

**Para rodar:**
```bash
cd legacy-monolith
# Configure o PostgreSQL conforme application.properties
./mvnw spring-boot:run
# API disponível em http://localhost:8080
```

---

### Fase 2 — API Gateway (`/api-gateway`)

YARP (Yet Another Reverse Proxy) em .NET 8. Toda a configuração de roteamento vive no `appsettings.json`.

**Estado inicial (Fase 2 pura — antes da migração):**
```json
// appsettings.json — só a rota monolith-route ativa
// 100% do tráfego vai para o monólito Java em :8080
```

**Para rodar:**
```bash
cd api-gateway
dotnet run
# Gateway em http://localhost:7000
```

---

### Fase 3 — O Corte (`/billing-service`)

Microsserviço de Faturamento em .NET 8 com Clean Architecture.

**Para ativar a migração do faturamento:**
No `api-gateway/appsettings.json`, o bloco `billing-route` já está configurado.
Basta garantir que o billing-service está rodando em `:5001`.

Agora `/api/v1/faturamento/*` vai para o `.NET`. O resto continua no Java.
**O cliente não sabe que a migração aconteceu.**

```bash
cd billing-service/src/BillingService
dotnet run
# API em http://localhost:5001
# Swagger em http://localhost:5001/swagger
```

**Estrutura Clean Architecture:**
```
BillingService/
├── Domain/
│   ├── Entities/      # Invoice, InvoiceLineItem — zero dependências externas
│   └── Events/        # InvoiceCreatedEvent, InvoiceStatusChangedEvent
├── Application/
│   ├── Commands/      # CreateInvoiceCommand, MarkInvoicePaidCommand
│   └── Queries/       # GetInvoiceByIdQuery, etc.
├── Infrastructure/
│   ├── Data/          # BillingDbContext, Fluent API
│   └── Messaging/     # RabbitMqEventPublisher
├── Services/          # InvoiceApplicationService
└── Controllers/       # InvoicesController + DTOs
```

---

### Fase 4 — Desacoplamento de Banco de Dados

**O desafio real:** Código é fácil de migrar. Dados em produção, não.

**Como funciona:**

```
1. Cliente chama POST /api/v1/faturamento/gerar/42
2. Gateway roteia para billing-service (.NET)
3. billing-service cria fatura no seu banco (billing_db)
4. billing-service publica InvoiceCreatedEvent no RabbitMQ
5. Monólito Java consome o evento (BillingEventConsumer)
6. Monólito insere registro espelho na tabela legada de faturas
7. Consistência eventual: ambos os bancos têm o registro
```

**Por que não usar foreign key entre bancos?**

Veja [ADR-003](docs/ARCHITECTURE_DECISIONS.md#adr-003). Resumo: `osId` no billing-service é apenas um número — não é foreign key, é um correlation ID. Os bancos são fisicamente independentes.

**Para testar a Fase 4:**
```bash
# 1. Garanta que RabbitMQ está rodando em localhost:5672
# 2. Inicie o monólito Java (ele vai criar o consumer da fila)
# 3. Inicie o billing-service
# 4. Crie uma fatura via billing-service
# 5. Observe no log do monólito: "[BillingEventConsumer] Fatura sincronizada"
```

---

## Rodando tudo

**Pré-requisitos:**
- Java 11+
- .NET 8 SDK
- PostgreSQL (para o monólito)
- SQL Server ou LocalDB (para o billing-service)
- RabbitMQ (para a Fase 4)

> Sem Docker por design — foco no código e nos conceitos arquiteturais.
> Para instalar o RabbitMQ localmente: https://www.rabbitmq.com/install-windows.html

**Ordem de inicialização:**
```bash
# 1. Monólito Java
cd legacy-monolith && ./mvnw spring-boot:run

# 2. Billing Service .NET
cd billing-service/src/BillingService && dotnet run

# 3. API Gateway
cd api-gateway && dotnet run

# Agora chame tudo via porta 7000 (o gateway)
```
## Infraestrutura (Docker)

Para rodar os serviços locais necessários (SQL Server e RabbitMQ), você pode utilizar o Docker Compose. Na raiz do projeto, execute:

```bash
docker-compose up -d
```

O banco de dados e a fila estarão prontos para receber conexões.
---

## Fluxo de teste manual

```bash
# Criar uma OS (vai para o monólito via gateway)
curl -X POST http://localhost:7000/api/v1/ordens-servico \
  -H "Content-Type: application/json" \
  -d '{"clienteId": 1, "tecnicoId": 1, "titulo": "Troca de HD", "descricao": "HD com falha"}'

# Concluir a OS
curl -X PUT http://localhost:7000/api/v1/ordens-servico/1/concluir

# Gerar fatura (Fase 3: vai para o billing-service .NET via gateway)
curl -X POST http://localhost:7000/api/v1/faturamento/gerar/1 \
  -H "Content-Type: application/json" \
  -d '{
    "clienteId": 1,
    "items": [
      {"description": "Mão de obra", "quantity": 2, "unitPrice": 150.00},
      {"description": "HD SSD 1TB", "quantity": 1, "unitPrice": 389.90}
    ]
  }'

# Registrar pagamento (vai para o billing-service .NET)
curl -X PUT http://localhost:7000/api/v1/faturamento/pagar/{invoiceId}

# Receita do mês
curl http://localhost:7000/api/v1/faturamento/receita-mes
```

---

## Rodando os testes

```bash
cd billing-service/src/BillingService.Tests
dotnet test --logger "console;verbosity=detailed"
```

Os testes unitários do domínio e do application service **não precisam de banco de dados nem de RabbitMQ**. Testam lógica pura em memória — demonstrando o benefício direto da Clean Architecture.

---

## Documentação

| Documento | Conteúdo |
|---|---|
| [ARCHITECTURE_DECISIONS.md](docs/ARCHITECTURE_DECISIONS.md) | Por que cada decisão foi tomada (ADRs) |

---

## Por que isso importa no mercado

O Strangler Fig resolve um problema multimilionário: como modernizar sistemas críticos sem parar a operação. É o padrão usado por Amazon, Netflix e Booking.com nas suas migrações históricas.

A maioria dos projetos de "reescrita" falha porque tentam substituir o sistema inteiro de uma vez. O Strangler Fig elimina esse risco: a qualquer momento, se algo der errado, o gateway redireciona tudo de volta para o monólito em segundos.

---

*Projeto construído para demonstração de conceitos arquiteturais. Não use o código do monólito como referência de qualidade — ele é intencionalmente ruim.*

---

## Infraestrutura (Docker)

Para rodar os serviços locais necessários (SQL Server e RabbitMQ), você pode utilizar o Docker Compose. Na raiz do projeto, execute:

```bash
docker-compose up -d
```

O banco de dados e a fila estarão prontos para receber conexões.
