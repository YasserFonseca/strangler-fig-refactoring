package com.legacyos.model;

import javax.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDateTime;

@Entity
@Table(name = "faturas")
public class Fatura {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    Long id;

    String numeroFatura;
    String status; // ⚠️ "PENDENTE", "PAGO", "VENCIDO"

    @ManyToOne(fetch = FetchType.EAGER)
    @JoinColumn(name = "cliente_id")
    Cliente cliente;

    // ⚠️ Fatura referencia diretamente a OS — acoplamento físico no banco
    @ManyToOne(fetch = FetchType.EAGER)
    @JoinColumn(name = "ordem_servico_id")
    OrdemDeServico ordemDeServico;

    BigDecimal valorTotal;
    LocalDateTime dataEmissao;
    LocalDateTime dataVencimento;

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getNumeroFatura() { return numeroFatura; }
    public void setNumeroFatura(String numeroFatura) { this.numeroFatura = numeroFatura; }
    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }
    public Cliente getCliente() { return cliente; }
    public void setCliente(Cliente cliente) { this.cliente = cliente; }
    public OrdemDeServico getOrdemDeServico() { return ordemDeServico; }
    public void setOrdemDeServico(OrdemDeServico ordemDeServico) { this.ordemDeServico = ordemDeServico; }
    public BigDecimal getValorTotal() { return valorTotal; }
    public void setValorTotal(BigDecimal valorTotal) { this.valorTotal = valorTotal; }
    public LocalDateTime getDataEmissao() { return dataEmissao; }
    public void setDataEmissao(LocalDateTime dataEmissao) { this.dataEmissao = dataEmissao; }
    public LocalDateTime getDataVencimento() { return dataVencimento; }
    public void setDataVencimento(LocalDateTime dataVencimento) { this.dataVencimento = dataVencimento; }
}
