package com.legacyos.controller;

import com.legacyos.model.OrdemDeServico;
import com.legacyos.model.Fatura;
import com.legacyos.service.OrdemServicoService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.math.BigDecimal;
import java.util.List;
import java.util.Map;

// =============================================================================
// ⚠️  CÓDIGO INTENCIONALMENTE RUIM
//
//  1. Controller recebe e retorna entidades JPA diretamente (sem DTOs).
//     Isso expõe o modelo de banco para o mundo externo — qualquer mudança
//     no banco quebra o contrato da API.
//  2. Tratamento de erros genérico com strings.
//  3. Rotas não seguem REST corretamente (/gerarFatura vs /faturas/{osId}).
// =============================================================================
@RestController
@RequestMapping("/api/v1")
public class OsController {

    @Autowired
    OrdemServicoService service; // ⚠️ Injeção sem interface

    // --- Ordens de Serviço ---

    @PostMapping("/ordens-servico")
    public ResponseEntity<?> criarOS(@RequestBody Map<String, Object> body) {
        try {
            // ⚠️ Parsing manual de request body sem validação
            Long clienteId = Long.parseLong(body.get("clienteId").toString());
            Long tecnicoId = Long.parseLong(body.get("tecnicoId").toString());
            String titulo = body.get("titulo").toString();
            String descricao = body.get("descricao").toString();

            var os = service.criarOS(clienteId, tecnicoId, titulo, descricao);
            return ResponseEntity.ok(os); // ⚠️ Retorna entidade JPA diretamente
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("erro", e.getMessage()));
        }
    }

    @PutMapping("/ordens-servico/{id}/concluir")
    public ResponseEntity<?> concluirOS(@PathVariable Long id) {
        try {
            return ResponseEntity.ok(service.concluirOS(id));
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("erro", e.getMessage()));
        }
    }

    @GetMapping("/ordens-servico/cliente/{clienteId}")
    public List<OrdemDeServico> listarPorCliente(@PathVariable Long clienteId) {
        return service.listarOSPorCliente(clienteId); // ⚠️ Retorna entidade JPA (com toda a hierarquia)
    }

    // --- Faturamento ---
    // ⚠️ Estas rotas serão interceptadas pelo API Gateway (YARP) na Fase 3
    // e redirecionadas para o novo billing-service em .NET.
    // A rota /api/v1/faturamento/* é o "corte" do Strangler Fig.

    @PostMapping("/faturamento/gerar/{osId}")
    public ResponseEntity<?> gerarFatura(@PathVariable Long osId) {
        try {
            return ResponseEntity.ok(service.gerarFatura(osId));
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("erro", e.getMessage()));
        }
    }

    @PutMapping("/faturamento/pagar/{faturaId}")
    public ResponseEntity<?> registrarPagamento(@PathVariable Long faturaId) {
        try {
            return ResponseEntity.ok(service.registrarPagamento(faturaId));
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("erro", e.getMessage()));
        }
    }

    @GetMapping("/faturamento/pendentes")
    public List<Fatura> listarPendentes() {
        return service.listarFaturasPendentes();
    }

    @GetMapping("/faturamento/receita-mes")
    public Map<String, BigDecimal> receitaMes() {
        return Map.of("total", service.calcularReceitaMesAtual());
    }
}
