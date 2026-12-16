/** Sunucudaki içe aktarma durumları (backend ImportStatus ile birebir). */
export type ImportStatus = 'Pending' | 'Processing' | 'Completed' | 'PartiallyCompleted' | 'Failed';

export type ErrorType = 'Validation' | 'Duplicate';

export interface ImportJob {
  id: string;
  fileName: string;
  fileSizeBytes: number;
  status: ImportStatus;
  uploadedAt: string;
  startedAt: string | null;
  finishedAt: string | null;
  totalRecords: number;
  processedRecords: number;
  successfulRecords: number;
  errorRecords: number;
  duplicateRecords: number;
  progressPercent: number;
  failureReason: string | null;
}

export interface ImportError {
  id: number;
  rowNumber: number;
  errorType: ErrorType;
  fieldName: string | null;
  message: string;
  rawContent: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
