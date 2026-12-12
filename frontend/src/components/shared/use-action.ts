'use client';

import { useState, useTransition } from 'react';
import { toast } from 'sonner';

import type { ActionResult } from '@/lib/types';

/** Runs button actions (delete, make cover): a toast on success, `error` on failure. */
export function useAction() {
  const [error, setError] = useState<string | null>(null);
  const [pending, startTransition] = useTransition();

  function run(action: () => Promise<ActionResult>, successMessage: string) {
    setError(null);
    startTransition(async () => {
      const result = await action();
      if (result.ok) {
        toast.success(successMessage);
      } else {
        setError(result.message);
      }
    });
  }

  return { run, pending, error, clearError: () => setError(null) };
}
