import type { Metadata } from 'next';

import { RegisterForm } from '@/components/auth/register-form';
import { PageHeader } from '@/components/shared/page-header';
import { Card } from '@/components/ui/card';

export const metadata: Metadata = { title: 'Create account' };

export default function RegisterPage() {
  return (
    <Card className="flex flex-col gap-4">
      <PageHeader
        title="Create account"
        subtitle="Choose the account type: guests book houses, owners list their own."
      />
      <RegisterForm />
    </Card>
  );
}
