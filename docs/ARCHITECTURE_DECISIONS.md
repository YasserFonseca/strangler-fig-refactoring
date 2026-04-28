# ADR (Architecture Decision Records) — Strangler Fig Migration

> Registro das decisões arquiteturais tomadas durante a migração do monólito para microsserviços.
> ADRs documentam *por que* as decisões foram tomadas — não apenas *o quê*.

---

## ADR-001: Uso do Strangler Fig Pattern como estratégia de migração

**Status:** Aceito  
**Data:** 2024  
**Contexto:**

O monólito legado em Java 11 / Spring Boot 2.7 acumula problemas que bloqueiam evolução:
- Implantações exigem parada total do sistema
- Escalar o módulo de faturamento exige escalar a aplicação inteira
- Mudanças em uma área causam regressões em áreas não relacionadas
- Tempo de build e testes aumenta linearmente com o tamanho do monólito

**Opções consideradas:**

| Opção | Risco | Tempo |
|---|---|---|
| Big Bang Rewrite | Altíssimo — dois sistemas concorrentes por meses, alto risco de divergência | 12-18 meses |
| Strangler Fig (incremental) | Baixo — migração invisível ao cliente, rollback trivial | 3-6 meses por contexto |
| Manter monólito e modularizar internamente | Baixo no curto prazo, alto no longo prazo — não resolve escalabilidade | 6 meses |

**Decisão:** Strangler Fig.

**Consequências:**
- Período de convivência entre sistemas exige sincronização eventual (RabbitMQ)
- Custo operacional maior temporariamente (dois sistemas rodando)
- Cada contexto migrado reduz o "peso" do monólito gradualmente

---

## ADR-002: YARP como API Gateway em vez de Nginx ou Ocelot

**Status:** Aceito  
**Contexto:** Precisamos de um reverse proxy que roteia tráfego sem que o cliente saiba da migração.

**Opções:**

| Opção | Prós | Contras |
|---|---|---|
| Nginx | Simples, alta performance | Configuração estática, sem lógica customizável no pipeline |
| Ocelot | .NET nativo, popular | Pouco mantido (último release relevante em 2022) |
| YARP | .NET 8, suporte ativo da Microsoft, middleware ASP.NET completo | Menos conhecido no mercado |

**Decisão:** YARP.

**Justificativa:** Configuração dinâmica sem restart, acesso ao pipeline do ASP.NET para adicionar autenticação, logging e rate limiting no gateway sem ferramentas externas. Mantido pela Microsoft (mesmo time do Kestrel).

---

## ADR-003: Desacoplamento de banco de dados via IDs externos (não foreign keys entre bancos)

**Status:** Aceito  
**Contexto:** O billing-service precisa referenciar OS e Clientes que existem no banco do monólito.

**Opção rejeitada — Database Link / Linked Servers:**
```sql
-- ❌ Nunca fazer isso
SELECT * FROM MONOLITO_DB..ordens_servico WHERE id = @osId
```
Acoplamento físico entre bancos — qualquer mudança de schema no monólito quebra o microsserviço.

**Opção rejeitada — Foreign Key para banco remoto:**
Não existe em nenhum banco relacional moderno por boas razões.

**Decisão:** `OsId` e `ClienteId` no billing-service são simples `BIGINT` — **correlation IDs**, não foreign keys.

**Consequências:**
- Sem integridade referencial garantida pelo banco (trade-off aceito)
- Consistência garantida pela aplicação e por eventos
- Liberdade total para migrar, escalar ou substituir o banco de cada serviço
- Se precisar dos dados do Cliente, chama a API do serviço responsável — não acessa o banco diretamente

---

## ADR-004: Sincronização assíncrona via RabbitMQ (Consistência Eventual)

**Status:** Aceito  
**Contexto:** Durante a migração, o monólito precisa ter uma visão dos dados criados no billing-service.

**Por que não sincronizar de forma síncrona (HTTP)?**

```
❌ Abordagem síncrona (acoplamento temporal):
billing-service cria fatura
     → chama POST /api/legado/faturas (síncrono)
         → se o monólito estiver down: billing-service falha
         → se a resposta demorar: billing-service bloqueia

✅ Abordagem assíncrona (desacoplamento temporal):
billing-service cria fatura
     → publica evento no RabbitMQ
     → continua normalmente
          → monólito consome quando estiver disponível
```

**Decisão:** RabbitMQ com topic exchange.

**Garantias implementadas:**
- `durable: true` — mensagens sobrevivem a restart do broker
- `persistent: true` — mensagens sobrevivem a restart do RabbitMQ
- Idempotência no consumer (`existsByOrdemDeServicoId`) — duplicatas são inofensivas
- DLQ (Dead Letter Queue) recomendado para produção (não implementado neste demo)

**Trade-off aceito:** Janela de inconsistência entre o billing-service e o banco legado.
No contexto de migração, essa janela é aceitável. Em produção, o monitor de DLQ fecha esse gap.

---

## ADR-005: Clean Architecture no billing-service (não no monólito)

**Status:** Aceito  
**Contexto:** Qual nível de estrutura aplicar no novo microsserviço?

**Decisão:** Clean Architecture lite com as camadas:
- `Domain` — entidades, regras de negócio, eventos (zero dependências externas)
- `Application` — commands, queries, application service (depende só do Domain)
- `Infrastructure` — EF Core, RabbitMQ (depende do Domain, nunca ao contrário)
- `Controllers` — HTTP (depende do Application)

**Por que não aplicar no monólito?** O monólito é deliberadamente mal estruturado — é o *problema* que estamos resolvendo. Melhorar sua estrutura seria mascarar o problema que o Strangler Fig precisa resolver.

**Evidência do benefício:** Os testes unitários do billing-service não precisam de banco de dados, RabbitMQ ou configuração de Spring/ASP.NET. Testam o domínio em isolamento puro.

---

## ADR-006: Java 11 + Spring Boot 2.7 para o monólito (não versão atual)

**Status:** Aceito  
**Contexto:** Por que não usar Java 21 + Spring Boot 3 para o legado?

**Decisão:** Java 11 + Spring Boot 2.7 intencionalmente.

**Justificativa:** O ponto do projeto é demonstrar uma migração *real*. Sistemas legados reais ainda rodam Java 8/11. Spring Boot 2.7 atingiu EOL em novembro de 2023 — criar pressão de migração é parte do cenário. Usar Java 21 removeria a urgência do problema.
