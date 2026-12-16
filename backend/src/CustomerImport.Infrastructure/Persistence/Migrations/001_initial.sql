-- 001: İlk şema.
-- İçe aktarma işleri, satır hataları ve müşteri tablosu.

CREATE TABLE IF NOT EXISTS import_jobs (
    id                  UUID          PRIMARY KEY,
    file_name           VARCHAR(255)  NOT NULL,
    storage_path        VARCHAR(500)  NOT NULL,
    file_size_bytes     BIGINT        NOT NULL,
    status              VARCHAR(30)   NOT NULL,
    total_records       BIGINT        NOT NULL DEFAULT 0,
    processed_records   BIGINT        NOT NULL DEFAULT 0,
    successful_records  BIGINT        NOT NULL DEFAULT 0,
    error_records       BIGINT        NOT NULL DEFAULT 0,
    duplicate_records   BIGINT        NOT NULL DEFAULT 0,
    -- Son güvenle yazılmış satır numarası; yarım kalan işler buradan devam eder.
    checkpoint_row_no   BIGINT        NOT NULL DEFAULT 1,
    failure_reason      TEXT          NULL,
    uploaded_at         TIMESTAMPTZ   NOT NULL,
    started_at          TIMESTAMPTZ   NULL,
    finished_at         TIMESTAMPTZ   NULL,
    CONSTRAINT ck_import_jobs_status
        CHECK (status IN ('Pending', 'Processing', 'Completed', 'PartiallyCompleted', 'Failed'))
);

-- Geçmiş listeleme: en yeni işler önce.
CREATE INDEX IF NOT EXISTS ix_import_jobs_uploaded_at
    ON import_jobs (uploaded_at DESC);

-- Açık işlerin hızlı bulunması (sunucu açılışında kurtarma).
CREATE INDEX IF NOT EXISTS ix_import_jobs_unfinished
    ON import_jobs (uploaded_at)
    WHERE status IN ('Pending', 'Processing');

CREATE TABLE IF NOT EXISTS import_record_errors (
    id              BIGSERIAL     PRIMARY KEY,
    import_job_id   UUID          NOT NULL REFERENCES import_jobs (id) ON DELETE CASCADE,
    row_no          BIGINT        NOT NULL,
    error_type      VARCHAR(20)   NOT NULL,
    field_name      TEXT          NULL,
    message         TEXT          NOT NULL,
    raw_content     TEXT          NULL,
    CONSTRAINT ck_import_record_errors_type CHECK (error_type IN ('Validation', 'Duplicate'))
);

-- Hata listesi ve CSV dışa aktarımı satır sırasıyla okunur.
CREATE INDEX IF NOT EXISTS ix_import_record_errors_job_row
    ON import_record_errors (import_job_id, row_no);

CREATE TABLE IF NOT EXISTS customers (
    id              BIGSERIAL     PRIMARY KEY,
    customer_id     VARCHAR(50)   NOT NULL,
    first_name      VARCHAR(100)  NOT NULL,
    last_name       VARCHAR(100)  NOT NULL,
    national_id     VARCHAR(11)   NOT NULL,
    email           VARCHAR(254)  NOT NULL,
    phone           VARCHAR(20)   NOT NULL,
    birth_date      DATE          NOT NULL,
    created_date    DATE          NOT NULL,
    source_job_id   UUID          NULL REFERENCES import_jobs (id) ON DELETE SET NULL,
    inserted_at     TIMESTAMPTZ   NOT NULL DEFAULT NOW(),
    -- Mükerrer tespitinin asıl güvencesi: veritabanı kısıtları yarış koşullarında da çalışır.
    CONSTRAINT uq_customers_customer_id UNIQUE (customer_id),
    CONSTRAINT uq_customers_national_id UNIQUE (national_id),
    CONSTRAINT uq_customers_email UNIQUE (email)
);
