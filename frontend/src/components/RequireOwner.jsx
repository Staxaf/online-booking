import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../auth.jsx';

// Route guard for owner screens: unauthenticated visitors are sent to the
// login page (and come back afterwards), guests get an explaining screen.

export default function RequireOwner({ children }) {
  const { user, ready } = useAuth();
  const location = useLocation();

  if (!ready) {
    return <div className="spinner">Loading…</div>;
  }

  if (!user) {
    return <Navigate to="/login" state={{ next: location.pathname }} replace />;
  }

  if (user.role !== 'Owner') {
    return (
      <div className="page">
        <div className="card">
          <h1 className="page-title">House owners only</h1>
          <p className="muted">
            This area manages your own houses and is available to accounts registered as
            owners. Your account is a guest account — you can browse and book houses
            instead.
          </p>
        </div>
      </div>
    );
  }

  return children;
}
