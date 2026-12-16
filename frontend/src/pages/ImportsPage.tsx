import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { importApi, messageOf } from '../api/client';
import type { ImportJob, PagedResult } from '../api/types';
import { Pagination } from '../components/Pagination';
import { ProgressBar } from '../components/ProgressBar';
import { StatusBadge } from '../components/StatusBadge';
import { UploadPanel } from '../components/UploadPanel';
import { formatBytes, formatDateTime, formatNumber, isActive } from '../utils/format';

const PAGE_SIZE = 10;
const LIST_REFRESH_MS = 2000;

export function ImportsPage() {
  const navigate = useNavigate();
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<PagedResult<ImportJob> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);

  const hasActiveJobs = result?.items.some((job) => isActive(job.status)) ?? false;

  useEffect(() => {
    let cancelled = false;

    const load = async () => {
      try {
        const data = await importApi.list(page, PAGE_SIZE);
        if (!cancelled) {
          setResult(data);
          setError(null);
        }
      } catch (err) {
        if (!cancelled) {
          setError(messageOf(err));
        }
      }
    };

    void load();

    // Devam eden işler varken liste kendiliğinden güncellenir.
    const timer = hasActiveJobs ? window.setInterval(load, LIST_REFRESH_MS) : undefined;

    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, [page, refreshKey, hasActiveJobs]);

  const handleUploaded = (job: ImportJob) => {
    setPage(1);
    setRefreshKey((key) => key + 1);
    navigate(`/imports/${job.id}`);
  };

  const activeOnPage = result?.items.filter((job) => isActive(job.status)).length ?? 0;

  return (
    <div className="page">
      <section className="hero">
        <div>
          <p className="eyebrow">Veri aktarımı</p>
          <h1>İçe aktarma işlemleri</h1>
          <p className="hero__lead">
            Müşteri CSV dosyalarını yükleyin, her satırın doğrulandığını izleyin ve hatalı kayıtları tek ekranda inceleyin.
          </p>
        </div>
        <dl className="hero__stats">
          <div>
            <dt>Toplam işlem</dt>
            <dd>{formatNumber(result?.totalCount ?? 0)}</dd>
          </div>
          <div>
            <dt>Bu sayfada devam eden</dt>
            <dd>{formatNumber(activeOnPage)}</dd>
          </div>
        </dl>
      </section>

      <UploadPanel onUploaded={handleUploaded} />

      <section className="card" aria-labelledby="history-title">
        <div className="card__header">
          <div>
            <h2 id="history-title">Yükleme geçmişi</h2>
            <p className="muted">En yeni işlemler üstte. Ayrıntı için bir satırdaki “Detay” bağlantısını kullanın.</p>
          </div>
        </div>

        {error && (
          <div className="alert alert--error" role="alert">
            {error}
          </div>
        )}

        {!result && !error && <p className="muted">Yükleniyor…</p>}

        {result && result.items.length === 0 && (
          <div className="empty-state">
            <strong>Henüz bir dosya yüklenmedi</strong>
            <span className="muted">Yukarıdaki alandan ilk CSV dosyanızı yükleyerek başlayın.</span>
          </div>
        )}

        {result && result.items.length > 0 && (
          <>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th scope="col">Dosya</th>
                    <th scope="col">Yüklenme</th>
                    <th scope="col">Durum</th>
                    <th scope="col">İlerleme</th>
                    <th scope="col" className="num">Başarılı</th>
                    <th scope="col" className="num">Hatalı</th>
                    <th scope="col" className="num">Mükerrer</th>
                    <th scope="col" aria-label="İşlemler" />
                  </tr>
                </thead>
                <tbody>
                  {result.items.map((job) => (
                    <tr key={job.id}>
                      <td>
                        <div className="file-cell">
                          <span className="file-tag">CSV</span>
                          <div>
                            <strong>{job.fileName}</strong>
                            <small className="muted">{formatBytes(job.fileSizeBytes)}</small>
                          </div>
                        </div>
                      </td>
                      <td className="nowrap">{formatDateTime(job.uploadedAt)}</td>
                      <td>
                        <StatusBadge status={job.status} />
                      </td>
                      <td className="progress-cell">
                        <ProgressBar value={job.progressPercent} active={isActive(job.status)} />
                        <small className="muted">
                          {job.totalRecords === 0 && isActive(job.status)
                            ? 'Satırlar sayılıyor…'
                            : `${formatNumber(job.processedRecords)} / ${formatNumber(job.totalRecords)}`}
                        </small>
                      </td>
                      <td className="num text-success">{formatNumber(job.successfulRecords)}</td>
                      <td className="num text-warning">{formatNumber(job.errorRecords)}</td>
                      <td className="num text-info">{formatNumber(job.duplicateRecords)}</td>
                      <td className="actions">
                        <Link to={`/imports/${job.id}`} className="btn btn--ghost btn--sm">
                          Detay
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <Pagination page={result.page} totalPages={result.totalPages} onChange={setPage} />
          </>
        )}
      </section>
    </div>
  );
}
