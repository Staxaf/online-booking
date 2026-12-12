import type { Metadata } from 'next';

import { RequireOwner } from '@/components/auth/require-owner';
import { HouseForm } from '@/components/houses/house-form';

export const metadata: Metadata = { title: 'New house' };

export default function NewHousePage() {
  return (
    <RequireOwner path="/my-houses/new">
      <HouseForm />
    </RequireOwner>
  );
}
