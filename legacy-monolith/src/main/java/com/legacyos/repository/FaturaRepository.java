package com.legacyos.repository;

import com.legacyos.model.Fatura;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.stereotype.Repository;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;

@Repository
public interface FaturaRepository extends JpaRepository<Fatura, Long> {
    List<Fatura> findByStatus(String status);

    // ⚠️ Query que cruza bounded contexts — OS e Faturamento no mesmo banco
    boolean existsByOrdemDeServicoId(Long osId);

    // ⚠️ JPQL acoplado ao nome dos campos da entidade — mudar o campo quebra a query
    @Query("SELECT SUM(f.valorTotal) FROM Fatura f " +
           "WHERE f.dataEmissao BETWEEN :inicio AND :fim AND f.status = 'PAGO'")
    Optional<BigDecimal> somarValorPorPeriodo(
            @Param("inicio") LocalDateTime inicio,
            @Param("fim") LocalDateTime fim);
}
