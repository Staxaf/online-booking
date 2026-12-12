/**
 * The `next` parameter of the login page as a path on this site, or "/" when it is
 * missing or could lead anywhere else (such as "//evil.example").
 */
export function safeRedirectPath(next: string | string[] | undefined): string {
  if (typeof next !== 'string' || !next.startsWith('/')) {
    return '/';
  }
  const base = 'http://internal.invalid';
  const url = URL.parse(next, base);
  if (!url || url.origin !== base || url.pathname.startsWith('//')) {
    return '/';
  }
  return url.pathname + url.search;
}
