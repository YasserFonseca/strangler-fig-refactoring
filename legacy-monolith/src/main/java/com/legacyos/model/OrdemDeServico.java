package com.legacyos.model;

import javax.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.List;

// =============================================================================
// ⚠️ CÓDIGO INTENCIONALMENTE RUIM
//
// OrdemDeServico conhece FaturaItem diretamente — violação de bounded context.
// A lógica de total está no @PrePersist — lógica de negócio na entidade JPA.
// Fetch EAGER em coleção — cada busca de OS puxa todos os itens.
// =============================================================================
@Entity
@Table(name = "ordens_servico")
public class OrdemDeServico {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    Long id;

    String titulo;
    String descricao;

    // ⚠️ String em vez de enum
    String status; // "ABERTO", "EM_ANDAMENTO", "CONCLUIDO", "FATURADO", "CANCELADO"

    @ManyToOne(fetch = FetchType.EAGER)
    @JoinColumn(name = "cliente_id")
    Cliente cliente;

    @ManyToOne(fetch = FetchType.EAGER)
    @JoinColumn(name = "tecnico_id")
    Tecnico tecnico;

    LocalDateTime dataAbertura;
    LocalDateTime dataFechamento;

    // ⚠️ VIOLAÇÃO GRAVE: OS tem relacionamento direto com FaturaItem
    @OneToMany(mappedBy = "ordemDeServico", cascade = CascadeType.ALL, fetch = FetchType.EAGER)
    List<FaturaItem> itens;

    BigDecimal valorTotal;

    @PrePersist
    @PreUpdate
    void calcularTotal() {
        // ⚠️ Lógica de negócio dentro da entidade JPA
        if (itens != null) {
            this.valorTotal = itens.stream()
                    .map(i -> i.getValorUnitario().multiply(new BigDecimal(i.getQuantidade())))
                    .reduce(BigDecimal.ZERO, BigDecimal::add);
        }
    }

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getTitulo() { return titulo; }
    public void setTitulo(String titulo) { this.titulo = titulo; }
    public String getDescricao() { return descricao; }
    public void setDescricao(String descricao) { this.descricao = descricao; }
    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }
    public Cliente getCliente() { return cliente; }
    public void setCliente(Cliente cliente) { this.cliente = cliente; }
    public Tecnico getTecnico() { return tecnico; }
    public void setTecnico(Tecnico tecnico) { this.tecnico = tecnico; }
    public LocalDateTime getDataAbertura() { return dataAbertura; }
    public void setDataAbertura(LocalDateTime dataAbertura) { this.dataAbertura = dataAbertura; }
    public LocalDateTime getDataFechamento() { return dataFechamento; }
    public void setDataFechamento(LocalDateTime dataFechamento) { this.dataFechamento = dataFechamento; }
    public List<FaturaItem> getItens() { return itens; }
    public void setItens(List<FaturaItem> itens) { this.itens = itens; }
    public BigDecimal getValorTotal() { return valorTotal; }
}
