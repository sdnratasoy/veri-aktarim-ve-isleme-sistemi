import type { ImportError, ImportJob, PagedResult } from './types';

const API_BASE = '/api';

/** Sunucudan gelen, kullanıcıya gösterilebilir hata. */
export class ApiError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

interface ProblemBody {
  title?: string;
  detail?: string;
}

async function toApiError(response: Response): Promise<ApiError> {
  let message = `İstek başarısız oldu (HTTP ${response.status}).`;
  try {
    const body = (await response.json()) as ProblemBody;
    message = body.detail ?? body.title ?? message;
  } catch {
    // Yanıt JSON değilse varsayılan mesaj kullanılır.
  }
  return new ApiError(message, response.status);
}

async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, { headers: { Accept: 'application/json' } });
  if (!response.ok) {
    throw await toApiError(response);
  }
  return (await response.json()) as T;
}

export const importApi = {
  list: (page: number, pageSize: number) =>
    getJson<PagedResult<ImportJob>>(`/imports?page=${page}&pageSize=${pageSize}`),

  get: (id: string) => getJson<ImportJob>(`/imports/${encodeURIComponent(id)}`),

  listErrors: (id: string, page: number, pageSize: number) =>
    getJson<PagedResult<ImportError>>(`/imports/${encodeURIComponent(id)}/errors?page=${page}&pageSize=${pageSize}`),

  exportErrorsUrl: (id: string) => `${API_BASE}/imports/${encodeURIComponent(id)}/errors/export`
};

/**
 * CSV dosyasını çok parçalı form olarak yükler. Fetch yerine XMLHttpRequest kullanılır
 * çünkü yükleme ilerlemesi (upload.onprogress) yalnızca XHR ile okunabilir.
 */
export function uploadCsv(file: File, onProgress: (percent: number) => void): Promise<ImportJob> {
  return new Promise((resolve, reject) => {
    const request = new XMLHttpRequest();
    request.open('POST', `${API_BASE}/imports`);
    request.setRequestHeader('Accept', 'application/json');

    request.upload.onprogress = (event) => {
      if (event.lengthComputable) {
        onProgress(Math.round((event.loaded / event.total) * 100));
      }
    };

    request.onload = () => {
      if (request.status >= 200 && request.status < 300) {
        resolve(JSON.parse(request.responseText) as ImportJob);
        return;
      }

      let message = 'Dosya yüklenemedi.';
      try {
        const body = JSON.parse(request.responseText) as ProblemBody;
        message = body.detail ?? body.title ?? message;
      } catch {
        // Yanıt JSON değilse varsayılan mesaj kullanılır.
      }
      reject(new ApiError(message, request.status));
    };

    request.onerror = () => reject(new ApiError('Sunucuya bağlanılamadı.', 0));

    const form = new FormData();
    form.append('file', file);
    request.send(form);
  });
}

export function messageOf(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message;
  }
  return error instanceof Error ? error.message : 'Beklenmeyen bir hata oluştu.';
}
