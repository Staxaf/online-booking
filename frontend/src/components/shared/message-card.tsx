import type { ReactNode } from 'react';

import { PageHeader } from '@/components/shared/page-header';
import { Card } from '@/components/ui/card';

interface MessageCardProps {
  title: string;
  message: ReactNode;
  children?: ReactNode;
}

/** A whole-page message, such as "House not found". */
export function MessageCard({ title, message, children }: MessageCardProps) {
  return (
    <Card className="flex flex-col items-start gap-4">
      <PageHeader title={title} />
      <p className="text-muted-foreground">{message}</p>
      {children}
    </Card>
  );
}
