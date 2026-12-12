import Link from 'next/link';

import { MessageCard } from '@/components/shared/message-card';
import { Button } from '@/components/ui/button';

export default function HouseNotFound() {
  return (
    <MessageCard title="House not found" message="House not found.">
      <Button asChild variant="secondary">
        <Link href="/">← Back to the catalog</Link>
      </Button>
    </MessageCard>
  );
}
