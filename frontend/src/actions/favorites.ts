'use server';

import { z } from 'zod';

import { api } from '@/lib/api';
import { runAction } from '@/lib/run-action';
import { idSchema } from '@/lib/schemas';
import type { ActionResult } from '@/lib/types';

// Favorite actions: saving a house for later and removing it again. The favorite belongs
// to the signed-in user, whom the backend takes from the session token.

/** Adds a house to the favorites of the signed-in user. */
export async function addFavorite(houseId: number): Promise<ActionResult> {
  const schema = z.object({ houseId: idSchema });
  return runAction(schema, { houseId }, (input) =>
    api('/api/favorites', { method: 'POST', body: { houseId: input.houseId } }),
  );
}

/** Removes a house from the favorites of the signed-in user. */
export async function removeFavorite(houseId: number): Promise<ActionResult> {
  const schema = z.object({ houseId: idSchema });
  return runAction(schema, { houseId }, (input) =>
    api(`/api/favorites/${input.houseId}`, { method: 'DELETE' }),
  );
}
