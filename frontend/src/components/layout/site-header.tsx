import Link from 'next/link';

import { logout } from '@/actions/auth';
import { NavLink } from '@/components/layout/nav-link';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { getCurrentUser } from '@/lib/session';

// The top navigation bar, with the account area on the right.

export async function SiteHeader() {
  const user = await getCurrentUser();

  return (
    <header className="top-0 z-20 flex flex-wrap items-center gap-x-5 gap-y-2 border-b bg-card px-4 py-3 sm:sticky sm:px-6">
      <Link
        href="/"
        className="flex items-center gap-2 text-lg font-bold whitespace-nowrap"
      >
        <span className="grid size-8 place-items-center rounded-lg bg-primary text-[17px]">
          🏡
        </span>
        Online Booking
      </Link>

      <nav className="flex flex-1 items-center gap-1">
        <NavLink href="/">Houses</NavLink>
        {user && <NavLink href="/favorites">Favorites</NavLink>}
        {user && <NavLink href="/bookings">My bookings</NavLink>}
        {user?.role === 'Owner' && <NavLink href="/my-houses">My houses</NavLink>}
        {user?.role === 'Owner' && <NavLink href="/bookings/owner">Requests</NavLink>}
      </nav>

      <div className="flex items-center gap-2.5">
        {user ? (
          <>
            <span className="flex items-center gap-2 font-semibold">
              {user.name}
              <Badge variant={user.role === 'Owner' ? 'owner' : 'guest'}>
                {user.role}
              </Badge>
            </span>
            <form action={logout}>
              <Button type="submit" variant="secondary" size="sm">
                Log out
              </Button>
            </form>
          </>
        ) : (
          <>
            <Button asChild variant="secondary" size="sm">
              <Link href="/login">Sign in</Link>
            </Button>
            <Button asChild size="sm">
              <Link href="/register">Create account</Link>
            </Button>
          </>
        )}
      </div>
    </header>
  );
}
