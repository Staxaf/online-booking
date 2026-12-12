import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';

import type { ActionResult } from '@/lib/types';

/**
 * Shows a failed action in a form: messages of known fields go under their inputs, the
 * general message and everything else into `errors.root` (the alert above the form).
 */
export function applyServerErrors<T extends FieldValues>(
  result: Extract<ActionResult, { ok: false }>,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
) {
  const messages = [result.message];
  for (const [name, [message] = []] of Object.entries(result.errors)) {
    if (!message) {
      continue;
    }
    const field = fields.find((candidate) => candidate === name);
    if (field) {
      setError(field, { type: 'server', message });
    } else {
      messages.push(message);
    }
  }
  setError('root', { type: 'server', message: messages.join(' ') });
}
