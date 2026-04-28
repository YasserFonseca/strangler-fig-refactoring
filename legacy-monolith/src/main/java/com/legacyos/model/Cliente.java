package com.legacyos.model;

import javax.persistence.*;
import java.util.List;

@Entity
@Table(name = "clientes")
public class Cliente {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    Long id;

    String nome;
    String cpfCnpj;
    String email;
    String telefone;
    String endereco;

    // ⚠️ EAGER em coleção grande — vai explodir em produção com N+1 queries
    @OneToMany(mappedBy = "cliente", fetch = FetchType.EAGER)
    List<OrdemDeServico> ordensDeServico;

    @OneToMany(mappedBy = "cliente", fetch = FetchType.EAGER)
    List<Fatura> faturas;

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getNome() { return nome; }
    public void setNome(String nome) { this.nome = nome; }
    public String getCpfCnpj() { return cpfCnpj; }
    public void setCpfCnpj(String cpfCnpj) { this.cpfCnpj = cpfCnpj; }
    public String getEmail() { return email; }
    public void setEmail(String email) { this.email = email; }
    public String getTelefone() { return telefone; }
    public void setTelefone(String telefone) { this.telefone = telefone; }
    public String getEndereco() { return endereco; }
    public void setEndereco(String endereco) { this.endereco = endereco; }
    public List<OrdemDeServico> getOrdensDeServico() { return ordensDeServico; }
    public List<Fatura> getFaturas() { return faturas; }
}
