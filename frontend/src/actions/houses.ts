'use server';

import { z } from 'zod';

import { api } from '@/lib/api';
import { runAction } from '@/lib/run-action';
import { houseSchema, idSchema, type HouseInput } from '@/lib/schemas';
import type { ActionResult } from '@/lib/types';

export async function createHouse(input: HouseInput): Promise<ActionResult> {
  return runAction(houseSchema, input, (body) =>
    api('/api/houses', { method: 'POST', body }),
  );
}

export async function updateHouse(id: number, input: HouseInput): Promise<ActionResult> {
  return runAction(houseSchema.extend({ id: idSchema }), { ...input, id }, (parsed) => {
    const { id: houseId, ...body } = parsed;
    return api(`/api/houses/${houseId}`, { method: 'PUT', body });
  });
}

export async function deleteHouse(id: number): Promise<ActionResult> {
  return runAction(z.object({ id: idSchema }), { id }, (parsed) =>
    api(`/api/houses/${parsed.id}`, { method: 'DELETE' }),
  );
}
