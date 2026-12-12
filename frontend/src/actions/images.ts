'use server';

import { z } from 'zod';

import { api } from '@/lib/api';
import { runAction } from '@/lib/run-action';
import { idSchema } from '@/lib/schemas';
import type { ActionResult } from '@/lib/types';

const imageIds = z.object({ houseId: idSchema, imageId: idSchema });

/** Size and type limits are the backend's decision; only the presence of a file is checked. */
export async function uploadImage(
  houseId: number,
  form: FormData,
): Promise<ActionResult> {
  const schema = z.object({ houseId: idSchema, file: z.file('No file was uploaded.') });
  return runAction(schema, { houseId, file: form.get('file') }, (input) => {
    const formData = new FormData();
    formData.append('file', input.file);
    return api(`/api/houses/${input.houseId}/images`, { method: 'POST', formData });
  });
}

export async function setPrimaryImage(
  houseId: number,
  imageId: number,
): Promise<ActionResult> {
  return runAction(imageIds, { houseId, imageId }, (ids) =>
    api(`/api/houses/${ids.houseId}/images/${ids.imageId}/primary`, { method: 'POST' }),
  );
}

export async function deleteImage(
  houseId: number,
  imageId: number,
): Promise<ActionResult> {
  return runAction(imageIds, { houseId, imageId }, (ids) =>
    api(`/api/houses/${ids.houseId}/images/${ids.imageId}`, { method: 'DELETE' }),
  );
}
