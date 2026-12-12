import type { ReactNode } from 'react';

export function EmptyState({ children }: { children: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-4 rounded-xl border border-dashed px-5 py-10 text-center text-muted-foreground">
      {children}
    </div>
  );
}
