-- Script de creación de base de datos para VulnerabilityScanner con PostgreSQL

-- 1. Usuarios
CREATE TABLE usuarios (
    id UUID PRIMARY KEY,
    name VARCHAR(255) NOT NULL,
    email VARCHAR(255) UNIQUE NOT NULL,
    password VARCHAR(255) NOT NULL,
    token VARCHAR(255)
);

-- 2. Scan (Relacionado con Usuario)
CREATE TABLE scans (
    id UUID PRIMARY KEY,
    id_usuario UUID NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
    periodo INTEGER NOT NULL,
    nombre VARCHAR(255),
    estado VARCHAR(50) NOT NULL DEFAULT 'pendiente',
    fecha_creacion TIMESTAMP NOT NULL DEFAULT NOW()
);

-- 3. Target Usuario (Configuración de targets del scan)
CREATE TABLE target_usuarios (
    id UUID PRIMARY KEY,
    id_scan UUID NOT NULL REFERENCES scans(id) ON DELETE CASCADE,
    clave VARCHAR(255) NOT NULL,
    host VARCHAR(255) NOT NULL,
    ip VARCHAR(255) NOT NULL,
    discovery BOOLEAN NOT NULL
);

-- 4. Ejecución (Instancia de un scan realizado)
CREATE TABLE ejecucions (
    id UUID PRIMARY KEY,
    id_scan UUID NOT NULL REFERENCES scans(id) ON DELETE CASCADE,
    fecha_scan TIMESTAMP NOT NULL
);

-- 5. Targets (Resultados encontrados en la ejecución)
CREATE TABLE targets (
    id UUID PRIMARY KEY,
    id_ejecucion UUID NOT NULL REFERENCES ejecucions(id) ON DELETE CASCADE,
    id_padre UUID REFERENCES targets(id),
    discovery_targets_domains VARCHAR(255),
    discovery_targets_ip VARCHAR(255)
);

-- 6. Puertos Abiertos
CREATE TABLE open_ports (
    id UUID PRIMARY KEY,
    id_targets UUID NOT NULL REFERENCES targets(id) ON DELETE CASCADE,
    ip_ports VARCHAR(255) NOT NULL
);

-- 7. CPE (Common Platform Enumeration)
CREATE TABLE cpes (
    id UUID PRIMARY KEY,
    vendor VARCHAR(255) NOT NULL,
    nombre_producto VARCHAR(255) NOT NULL,
    version VARCHAR(255) NOT NULL,
    url_cpe VARCHAR(255) NOT NULL
);

-- 8. CVE (Common Vulnerabilities and Exposures)
CREATE TABLE cves (
    id UUID PRIMARY KEY,
    codigo VARCHAR(255) NOT NULL,
    score_cvss DECIMAL(8, 2) NOT NULL,
    severidad VARCHAR(255) NOT NULL,
    fecha_publicacion DATE NOT NULL,
    descripcion TEXT NOT NULL
);

-- 9. CVE_CPE (Relación N:M entre CVE y CPE)
CREATE TABLE cve_cpes (
    id_cve UUID NOT NULL REFERENCES cves(id) ON DELETE CASCADE,
    id_cpe UUID NOT NULL REFERENCES cpes(id) ON DELETE CASCADE,
    PRIMARY KEY (id_cve, id_cpe)
);

-- 10. Hallazgos (Vulnerabilidades encontradas en targets)
CREATE TABLE hallazgos (
    id_targets UUID NOT NULL REFERENCES targets(id) ON DELETE CASCADE,
    id_cpe UUID NOT NULL REFERENCES cpes(id) ON DELETE CASCADE,
    herramientas VARCHAR(255) NOT NULL,
    PRIMARY KEY (id_targets, id_cpe)
);

-- Crear índices para mejorar rendimiento
CREATE INDEX idx_scans_usuario ON scans(id_usuario);
CREATE INDEX idx_target_usuarios_scan ON target_usuarios(id_scan);
CREATE INDEX idx_ejecucions_scan ON ejecucions(id_scan);
CREATE INDEX idx_targets_ejecucion ON targets(id_ejecucion);
CREATE INDEX idx_targets_padre ON targets(id_padre);
CREATE INDEX idx_open_ports_targets ON open_ports(id_targets);
CREATE INDEX idx_hallazgos_targets ON hallazgos(id_targets);
CREATE INDEX idx_hallazgos_cpe ON hallazgos(id_cpe);
