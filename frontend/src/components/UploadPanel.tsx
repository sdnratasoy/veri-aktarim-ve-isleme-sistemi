import { useRef, useState, type ChangeEvent, type DragEvent, type KeyboardEvent } from 'react';
import { ApiError, uploadCsv } from '../api/client';
import type { ImportJob } from '../api/types';
import { formatBytes } from '../utils/format';
import { ProgressBar } from './ProgressBar';

const MAX_FILE_BYTES = 200 * 1024 * 1024;

interface UploadPanelProps {
  onUploaded: (job: ImportJob) => void;
}

export function UploadPanel({ onUploaded }: UploadPanelProps) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [isDragging, setIsDragging] = useState(false);
  const [progress, setProgress] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);

  const uploading = progress !== null;

  const selectFile = (candidate: File | undefined) => {
    setError(null);
    if (!candidate) {
      return;
    }

    if (!candidate.name.toLowerCase().endsWith('.csv')) {
      setFile(null);
      setError('Yalnızca .csv uzantılı dosyalar yüklenebilir.');
      return;
    }

    if (candidate.size === 0) {
      setFile(null);
      setError('Seçilen dosya boş.');
      return;
    }

    if (candidate.size > MAX_FILE_BYTES) {
      setFile(null);
      setError(`Dosya en fazla ${formatBytes(MAX_FILE_BYTES)} olabilir.`);
      return;
    }

    setFile(candidate);
  };

  const handleDrop = (event: DragEvent<HTMLDivElement>) => {
    event.preventDefault();
    setIsDragging(false);
    if (!uploading) {
      selectFile(event.dataTransfer.files[0]);
    }
  };

  const openPicker = () => {
    if (!uploading) {
      inputRef.current?.click();
    }
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      openPicker();
    }
  };

  const handleSubmit = async () => {
    if (!file) {
      return;
    }

    setError(null);
    setProgress(0);
    try {
      const job = await uploadCsv(file, setProgress);
      setFile(null);
      onUploaded(job);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Dosya yüklenirken beklenmeyen bir hata oluştu.');
    } finally {
      setProgress(null);
    }
  };

  return (
    <section className="card upload-card" aria-labelledby="upload-title">
      <div className="card__header">
        <div>
          <h2 id="upload-title">Yeni dosya yükle</h2>
          <p className="muted">
            CSV dosyanız yüklendikten sonra kayıtlar arka planda doğrulanır ve uygun olanlar veritabanına aktarılır.
            Tek dosyada en fazla 1.000.000 satır işlenebilir.
          </p>
        </div>
      </div>

      <div
        className={`dropzone${isDragging ? ' is-dragging' : ''}${file ? ' has-file' : ''}`}
        role="button"
        tabIndex={0}
        aria-label="CSV dosyası seçin veya sürükleyip bırakın"
        onClick={openPicker}
        onKeyDown={handleKeyDown}
        onDragOver={(event) => {
          event.preventDefault();
          setIsDragging(true);
        }}
        onDragLeave={() => setIsDragging(false)}
        onDrop={handleDrop}
      >
        <input
          ref={inputRef}
          type="file"
          accept=".csv,text/csv"
          hidden
          onClick={(event) => event.stopPropagation()}
          onChange={(event: ChangeEvent<HTMLInputElement>) => {
            selectFile(event.target.files?.[0]);
            event.target.value = '';
          }}
        />
        <span className="dropzone__icon" aria-hidden="true">
          <svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
            <path d="M12 16V4m0 0-4 4m4-4 4 4" />
            <path d="M4 16v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-2" />
          </svg>
        </span>
        <strong>{isDragging ? 'Dosyayı bırakın' : 'CSV dosyasını buraya sürükleyin'}</strong>
        <span className="muted">veya seçmek için tıklayın · en fazla 200 MB</span>
      </div>

      {file && (
        <div className="file-chip">
          <div className="file-chip__info">
            <span className="file-tag">CSV</span>
            <div>
              <strong>{file.name}</strong>
              <span className="muted">{formatBytes(file.size)}</span>
            </div>
          </div>
          {!uploading && (
            <button type="button" className="btn btn--ghost btn--sm" onClick={() => setFile(null)}>
              Kaldır
            </button>
          )}
        </div>
      )}

      {uploading && <ProgressBar value={progress ?? 0} active label="Yükleme ilerlemesi" />}

      {error && (
        <div className="alert alert--error" role="alert">
          {error}
        </div>
      )}

      <div className="upload-actions">
        <button type="button" className="btn btn--primary" disabled={!file || uploading} onClick={() => void handleSubmit()}>
          {uploading ? `Yükleniyor… %${progress ?? 0}` : 'Yüklemeyi başlat'}
        </button>
      </div>
    </section>
  );
}
