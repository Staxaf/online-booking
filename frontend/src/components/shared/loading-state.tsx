export function LoadingState({ children = 'Loading…' }: { children?: string }) {
  return (
    <div role="status" className="grid place-items-center p-15 text-muted-foreground">
      {children}
    </div>
  );
}
