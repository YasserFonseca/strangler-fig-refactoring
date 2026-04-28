package com.legacyos.service;

import com.legacyos.model.*;
import com.legacyos.repository.*;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.List;
import java.util.UUID;

// =============================================================================
// ⚠️  CÓDIGO INTENCIONALMENTE RUIM — GOD CLASS
//
//  Problemas propositais:
//  1. Uma única service faz TUDO: OS, Faturamento, Relatórios, Notificações.
//  2. Lógica de faturamento acoplada diretamente com regras de OS.
//  3. Zero separação de responsabilidades (SRP violado).
//  4. Transações longas e abrangentes que lockam várias tabelas ao mesmo tempo.
//  5. Sem tratamento de erros — exceções genéricas.
//  6. Lógica de negócio duplicada em vários pontos.
// =============================================================================
@Service
@Transactional // ⚠️ Transação abrange toda a God Class — lock desnecessariamente amplo
public class OrdemServicoService {

    // ⚠️ Sem interfaces — injeção direta de múltiplos repositories de domínios diferentes
    @Autowired OrdemDeServicoRepository osRepository;
    @Autowired FaturaRepository faturaRepository;
    @Autowired ClienteRepository clienteRepository;
    @Autowired TecnicoRepository tecnicoRepository;
    @Autowired FaturaItemRepository faturaItemRepository;

    // ------------------------------------------------------------------
    // ORDENS DE SERVIÇO
    // ------------------------------------------------------------------

    public OrdemDeServico criarOS(Long clienteId, Long tecnicoId, String titulo, String descricao) {
        // ⚠️ Busca o cliente — que já puxa EAGER todas as OS e Faturas do cliente
        var cliente = clienteRepository.findById(clienteId)
                .orElseThrow(() -> new RuntimeException("Cliente não encontrado: " + clienteId));

        var tecnico = tecnicoRepository.findById(tecnicoId)
                .orElseThrow(() -> new RuntimeException("Técnico não encontrado: " + tecnicoId));

        if (!"ATIVO".equals(tecnico.getStatus())) { // ⚠️ String mágica
            throw new RuntimeException("Técnico inativo");
        }

        var os = new OrdemDeServico();
        os.setTitulo(titulo);
        os.setDescricao(descricao);
        os.setCliente(cliente);
        os.setTecnico(tecnico);
        os.setStatus("ABERTO"); // ⚠️ String mágica
        os.setDataAbertura(LocalDateTime.now());

        return osRepository.save(os);
    }

    public OrdemDeServico concluirOS(Long osId) {
        var os = osRepository.findById(osId)
                .orElseThrow(() -> new RuntimeException("OS não encontrada"));

        if (!"EM_ANDAMENTO".equals(os.getStatus()) && !"ABERTO".equals(os.getStatus())) {
            throw new RuntimeException("OS não pode ser concluída. Status atual: " + os.getStatus());
        }

        os.setStatus("CONCLUIDO");
        os.setDataFechamento(LocalDateTime.now());
        return osRepository.save(os);
    }

    // ------------------------------------------------------------------
    // FATURAMENTO — acoplado diretamente nesta mesma service
    // ⚠️ Deveria ser um contexto separado. Este é o "corte" que o microsserviço vai assumir.
    // ------------------------------------------------------------------

    public Fatura gerarFatura(Long osId) {
        // ⚠️ Puxa OS com todo o grafo (cliente, técnico, itens, faturas do cliente...)
        var os = osRepository.findById(osId)
                .orElseThrow(() -> new RuntimeException("OS não encontrada"));

        if (!"CONCLUIDO".equals(os.getStatus())) {
            throw new RuntimeException("Só é possível faturar OS concluídas");
        }

        // ⚠️ Verificação de fatura duplicada via query direta — sem encapsulamento
        boolean jaFaturada = faturaRepository.existsByOrdemDeServicoId(osId);
        if (jaFaturada) {
            throw new RuntimeException("OS já possui fatura gerada");
        }

        var fatura = new Fatura();
        fatura.setCliente(os.getCliente()); // ⚠️ Acoplamento direto com o domínio de Cliente
        fatura.setOrdemDeServico(os);        // ⚠️ Acoplamento direto com OS no banco de dados
        fatura.setStatus("PENDENTE");
        fatura.setNumeroFatura(gerarNumeroFatura()); // lógica duplicada aqui e no microsserviço novo
        fatura.setValorTotal(os.getValorTotal());
        fatura.setDataEmissao(LocalDateTime.now());
        fatura.setDataVencimento(LocalDateTime.now().plusDays(30));

        os.setStatus("FATURADO");
        osRepository.save(os);

        return faturaRepository.save(fatura);
    }

    public Fatura registrarPagamento(Long faturaId) {
        var fatura = faturaRepository.findById(faturaId)
                .orElseThrow(() -> new RuntimeException("Fatura não encontrada"));

        if ("PAGO".equals(fatura.getStatus())) {
            throw new RuntimeException("Fatura já paga");
        }

        fatura.setStatus("PAGO");
        return faturaRepository.save(fatura);
    }

    // ------------------------------------------------------------------
    // RELATÓRIOS — misturado na mesma classe
    // ⚠️ Queries complexas direto no service, sem nenhuma camada de abstração
    // ------------------------------------------------------------------

    public List<OrdemDeServico> listarOSPorCliente(Long clienteId) {
        return osRepository.findByClienteId(clienteId);
    }

    public List<Fatura> listarFaturasPendentes() {
        return faturaRepository.findByStatus("PENDENTE");
    }

    public BigDecimal calcularReceitaMesAtual() {
        // ⚠️ Lógica de relatório financeiro dentro da God Class de OS
        var inicio = LocalDateTime.now().withDayOfMonth(1).withHour(0).withMinute(0).withSecond(0);
        var fim = LocalDateTime.now();
        return faturaRepository.somarValorPorPeriodo(inicio, fim)
                .orElse(BigDecimal.ZERO);
    }

    // ------------------------------------------------------------------
    // Sincronização com o novo microsserviço (Fase 4)
    // Quando o billing-service .NET publica um evento, o monólito
    // consome aqui para manter consistência eventual no banco legado.
    // ------------------------------------------------------------------

    @Transactional
    public void sincronizarFaturaDoMicrosservico(Long osId, String numeroFatura, BigDecimal valor, String status) {
        // ⚠️ Este método existe SOMENTE durante o período de migração
        // Quando a migração terminar, pode ser removido junto com este service
        var os = osRepository.findById(osId).orElse(null);
        if (os == null) return; // OS pode não existir se foi criada já no novo sistema

        boolean jaExiste = faturaRepository.existsByOrdemDeServicoId(osId);
        if (jaExiste) return; // Idempotência básica

        var fatura = new Fatura();
        fatura.setOrdemDeServico(os);
        fatura.setCliente(os.getCliente());
        fatura.setNumeroFatura(numeroFatura);
        fatura.setValorTotal(valor);
        fatura.setStatus(status);
        fatura.setDataEmissao(LocalDateTime.now());
        fatura.setDataVencimento(LocalDateTime.now().plusDays(30));

        faturaRepository.save(fatura);
    }

    // ------------------------------------------------------------------
    // Utilitários
    // ------------------------------------------------------------------

    private String gerarNumeroFatura() {
        // ⚠️ Geração de número de fatura sem controle de sequência real
        return "FAT-" + LocalDateTime.now().getYear()
                + "-" + UUID.randomUUID().toString().substring(0, 8).toUpperCase();
    }
}
