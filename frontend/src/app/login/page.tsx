import type { Metadata } from 'next';

import { LoginForm } from '@/components/auth/login-form';
import { PageHeader } from '@/components/shared/page-header';
import { Card } from '@/components/ui/card';
import { safeRedirectPath } from '@/lib/safe-redirect';

export const metadata: Metadata = { title: 'Sign in' };

export default async function LoginPage({ searchParams }: PageProps<'/login'>) {
  const { next } = await searchParams;

  return (
    <Card className="flex flex-col gap-4">
      <PageHeader title="Sign in" subtitle="Welcome back — enter your credentials." />
      <LoginForm next={safeRedirectPath(next)} />
    </Card>
  );
}
