package com.legacyos.model;

import javax.persistence.*;
import java.math.BigDecimal;

@Entity
@Table(name = "fatura_itens")
public class FaturaItem {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    Long id;

    String descricao;
    int quantidade;
    BigDecimal valorUnitario;

    // ⚠️ FaturaItem está acoplado a OrdemDeServico — domínios misturados no banco
    @ManyToOne
    @JoinColumn(name = "ordem_servico_id")
    OrdemDeServico ordemDeServico;

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getDescricao() { return descricao; }
    public void setDescricao(String descricao) { this.descricao = descricao; }
    public int getQuantidade() { return quantidade; }
    public void setQuantidade(int quantidade) { this.quantidade = quantidade; }
    public BigDecimal getValorUnitario() { return valorUnitario; }
    public void setValorUnitario(BigDecimal valorUnitario) { this.valorUnitario = valorUnitario; }
    public OrdemDeServico getOrdemDeServico() { return ordemDeServico; }
    public void setOrdemDeServico(OrdemDeServico ordemDeServico) { this.ordemDeServico = ordemDeServico; }
}
