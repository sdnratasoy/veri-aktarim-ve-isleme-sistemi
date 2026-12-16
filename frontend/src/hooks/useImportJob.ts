import { useEffect, useState } from 'react';
import { importApi, messageOf } from '../api/client';
import type { ImportJob } from '../api/types';
import { isActive } from '../utils/format';

const POLL_INTERVAL_MS = 1500;

/**
 * Tek bir içe aktarma işini izler. İş bitene kadar periyodik olarak yeniden sorgulanır;
 * bittikten sonra sorgulama durur.
 */
export function useImportJob(id: string) {
  const [job, setJob] = useState<ImportJob | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    let timer: number | undefined;

    const poll = async () => {
      try {
        const next = await importApi.get(id);
        if (cancelled) {
          return;
        }

        setJob(next);
        setError(null);

        if (isActive(next.status)) {
          timer = window.setTimeout(poll, POLL_INTERVAL_MS);
        }
      } catch (err) {
        if (!cancelled) {
          setError(messageOf(err));
        }
      }
    };

    void poll();

    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [id]);

  return { job, error };
}
