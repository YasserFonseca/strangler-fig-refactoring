package com.legacyos.repository;

import com.legacyos.model.OrdemDeServico;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.util.List;

@Repository
public interface OrdemDeServicoRepository extends JpaRepository<OrdemDeServico, Long> {
    List<OrdemDeServico> findByClienteId(Long clienteId);
    List<OrdemDeServico> findByStatus(String status);
}
