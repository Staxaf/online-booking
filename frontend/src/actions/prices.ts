'use server';

import { z } from 'zod';

import { api } from '@/lib/api';
import { runAction } from '@/lib/run-action';
import { idSchema, specialPriceSchema, type SpecialPriceInput } from '@/lib/schemas';
import type { ActionResult } from '@/lib/types';

export async function addSpecialPrice(
  houseId: number,
  input: SpecialPriceInput,
): Promise<ActionResult> {
  const schema = specialPriceSchema.and(z.object({ houseId: idSchema }));
  return runAction(schema, { ...input, houseId }, ({ houseId: id, ...body }) =>
    api(`/api/houses/${id}/special-prices`, { method: 'POST', body }),
  );
}

export async function removeSpecialPrice(
  houseId: number,
  priceId: number,
): Promise<ActionResult> {
  const schema = z.object({ houseId: idSchema, priceId: idSchema });
  return runAction(schema, { houseId, priceId }, (ids) =>
    api(`/api/houses/${ids.houseId}/special-prices/${ids.priceId}`, { method: 'DELETE' }),
  );
}
