import { Link, NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth.jsx';

// Application shell: the top navigation bar (visible on every page) with the
// account area on the right, the routed page below and a small footer.

export default function Layout() {
  const { user, logout } = useAuth();
  const isOwner = user?.role === 'Owner';

  return (
    <div>
      <header className="app-header">
        <Link to="/" className="brand">
          <span className="brand-mark">🏡</span>
          Online Booking
        </Link>

        <nav className="app-nav">
          <NavLink to="/" end>
            Houses
          </NavLink>
          {isOwner && (
            <NavLink to="/my-houses" end>
              My houses
            </NavLink>
          )}
        </nav>

        <div className="header-auth">
          {user ? (
            <>
              <span className="user-chip">
                {user.name}
                <span className={`badge ${user.role.toLowerCase()}`}>{user.role}</span>
              </span>
              <button className="btn secondary small" onClick={logout}>
                Log out
              </button>
            </>
          ) : (
            <>
              <Link className="btn secondary small" to="/login">
                Sign in
              </Link>
              <Link className="btn small" to="/register">
                Create account
              </Link>
            </>
          )}
        </div>
      </header>

      <main className="app-main">
        <Outlet />
      </main>

      <footer className="app-footer">
        Online Booking — find a house, book a stay. Sprint 1 demo application.
      </footer>
    </div>
  );
}
