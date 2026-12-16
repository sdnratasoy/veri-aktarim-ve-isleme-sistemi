import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { importApi, messageOf } from '../api/client';
import type { ImportError, PagedResult } from '../api/types';
import { Pagination } from '../components/Pagination';
import { ProgressBar } from '../components/ProgressBar';
import { StatCard } from '../components/StatCard';
import { StatusBadge } from '../components/StatusBadge';
import { useImportJob } from '../hooks/useImportJob';
import {
  ERROR_TYPE_LABELS,
  formatBytes,
  formatDateTime,
  formatDuration,
  formatNumber,
  isActive
} from '../utils/format';

const ERROR_PAGE_SIZE = 25;

export function ImportDetailPage() {
  const { id = '' } = useParams();
  const { job, error: jobError } = useImportJob(id);
  const [errorPage, setErrorPage] = useState(1);
  const [errors, setErrors] = useState<PagedResult<ImportError> | null>(null);
  const [errorsError, setErrorsError] = useState<string | null>(null);

  // Her ilerleme değişiminde hata listesi de yenilenir; iş bittiğinde sabit kalır.
  const processed = job?.processedRecords ?? 0;
  const status = job?.status;

  useEffect(() => {
    let cancelled = false;
    importApi
      .listErrors(id, errorPage, ERROR_PAGE_SIZE)
      .then((data) => {
        if (!cancelled) {
          setErrors(data);
          setErrorsError(null);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          setErrorsError(messageOf(err));
        }
      });

    return () => {
      cancelled = true;
    };
  }, [id, errorPage, processed, status]);

  if (jobError && !job) {
    return (
      <div className="page">
        <Breadcrumb name="Bulunamadı" />
        <div className="alert alert--error" role="alert">
          {jobError}
        </div>
      </div>
    );
  }

  if (!job) {
    return (
      <div className="page">
        <Breadcrumb name="Yükleniyor" />
        <p className="muted">İşlem bilgileri yükleniyor…</p>
      </div>
    );
  }

  const active = isActive(job.status);
  const problematic = job.errorRecords + job.duplicateRecords;

  return (
    <div className="page">
      <Breadcrumb name={job.fileName} />

      <section className="card detail-hero">
        <div className="detail-hero__head">
          <div className="detail-hero__title">
            <h1>{job.fileName}</h1>
            <p className="muted">
              İşlem no: <code className="code">{job.id}</code>
            </p>
          </div>
          <StatusBadge status={job.status} />
        </div>

        <div className="detail-progress">
          <ProgressBar value={job.progressPercent} active={active} label="Dosya işleme ilerlemesi" />
          <div className="detail-progress__meta">
            <span>
              {formatNumber(job.processedRecords)} / {formatNumber(job.totalRecords)} satır işlendi
            </span>
            <strong>%{Math.round(job.progressPercent)}</strong>
          </div>
        </div>

        {job.failureReason && (
          <div className="alert alert--error" role="alert">
            <strong>İşlem başarısız.</strong> {job.failureReason}
          </div>
        )}

        <dl className="meta-grid">
          <div>
            <dt>Yüklenme</dt>
            <dd>{formatDateTime(job.uploadedAt)}</dd>
          </div>
          <div>
            <dt>Başlangıç</dt>
            <dd>{formatDateTime(job.startedAt)}</dd>
          </div>
          <div>
            <dt>Bitiş</dt>
            <dd>{formatDateTime(job.finishedAt)}</dd>
          </div>
          <div>
            <dt>Süre</dt>
            <dd>{formatDuration(job.startedAt, job.finishedAt)}</dd>
          </div>
          <div>
            <dt>Dosya boyutu</dt>
            <dd>{formatBytes(job.fileSizeBytes)}</dd>
          </div>
        </dl>
      </section>

      <section className="stats-grid" aria-label="İşlem özeti">
        <StatCard label="Toplam kayıt" value={formatNumber(job.totalRecords)} />
        <StatCard label="İşlenen" value={formatNumber(job.processedRecords)} tone="info" />
        <StatCard label="Başarılı" value={formatNumber(job.successfulRecords)} tone="success" hint="Veritabanına aktarıldı" />
        <StatCard label="Hatalı" value={formatNumber(job.errorRecords)} tone="warning" hint="Doğrulama hatası" />
        <StatCard label="Mükerrer" value={formatNumber(job.duplicateRecords)} tone="danger" hint="Zaten kayıtlı" />
      </section>

      <section className="card" aria-labelledby="errors-title">
        <div className="card__header card__header--row">
          <div>
            <h2 id="errors-title">Hata raporu</h2>
            <p className="muted">
              {problematic > 0
                ? `${formatNumber(problematic)} satır aktarılamadı. Her satır için neden aşağıda açıklanmıştır.`
                : 'Aktarılamayan satır bulunmuyor.'}
            </p>
          </div>
          <a
            className={`btn btn--secondary${problematic === 0 ? ' is-disabled' : ''}`}
            href={importApi.exportErrorsUrl(job.id)}
            download
            aria-disabled={problematic === 0}
            onClick={(event) => {
              if (problematic === 0) {
                event.preventDefault();
              }
            }}
          >
            CSV olarak indir
          </a>
        </div>

        {errorsError && (
          <div className="alert alert--error" role="alert">
            {errorsError}
          </div>
        )}

        {errors && errors.items.length === 0 && (
          <div className="empty-state">
            <strong>Hata kaydı yok</strong>
            <span className="muted">
              {active ? 'Dosya işlenirken hatalar burada görünecek.' : 'Bu dosyadaki tüm satırlar sorunsuz işlendi.'}
            </span>
          </div>
        )}

        {errors && errors.items.length > 0 && (
          <>
            <div className="table-wrap">
              <table className="data-table data-table--errors">
                <thead>
                  <tr>
                    <th scope="col" className="num">Satır</th>
                    <th scope="col">Tür</th>
                    <th scope="col">Alan</th>
                    <th scope="col">Açıklama</th>
                    <th scope="col">Ham kayıt</th>
                  </tr>
                </thead>
                <tbody>
                  {errors.items.map((item) => (
                    <tr key={item.id}>
                      <td className="num">{formatNumber(item.rowNumber)}</td>
                      <td>
                        <span className={`error-type error-type--${item.errorType.toLowerCase()}`}>
                          {ERROR_TYPE_LABELS[item.errorType]}
                        </span>
                      </td>
                      <td className="nowrap">{item.fieldName ?? '—'}</td>
                      <td className="wrap">{item.message}</td>
                      <td className="raw" title={item.rawContent ?? ''}>
                        <code>{item.rawContent ?? '—'}</code>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <Pagination page={errors.page} totalPages={errors.totalPages} onChange={setErrorPage} />
          </>
        )}
      </section>

      <p className="back-link">
        <Link to="/">← Tüm içe aktarmalara dön</Link>
      </p>
    </div>
  );
}

function Breadcrumb({ name }: { name: string }) {
  return (
    <nav className="breadcrumb" aria-label="Konum">
      <Link to="/">İçe aktarmalar</Link>
      <span aria-hidden="true">/</span>
      <span className="breadcrumb__current">{name}</span>
    </nav>
  );
}
