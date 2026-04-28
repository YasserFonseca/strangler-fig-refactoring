package com.legacyos.repository;

import com.legacyos.model.FaturaItem;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

@Repository
public interface FaturaItemRepository extends JpaRepository<FaturaItem, Long> {}
