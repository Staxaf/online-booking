import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth.jsx';

// Registration page: a single form for both roles. The account becomes
// either a Guest (booking houses) or an Owner (listing houses) — the choice
// is stored with the account and cannot be changed later in Sprint 1.
// Field-level errors returned by the API are shown under the inputs.

export default function Register() {
  const { register } = useAuth();
  const navigate = useNavigate();

  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState('Guest');
  const [error, setError] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});
  const [busy, setBusy] = useState(false);

  async function onSubmit(event) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});
    setBusy(true);
    try {
      await register({ name, email, password, role });
      navigate('/', { replace: true });
    } catch (err) {
      setError(err.message);
      setFieldErrors(err.errors ?? {});
    } finally {
      setBusy(false);
    }
  }

  const fieldError = (field) => fieldErrors[field]?.[0];

  return (
    <div className="page">
      <div className="card">
        <h1 className="page-title">Create account</h1>
        <p className="page-subtitle">
          Choose the account type: guests book houses, owners list their own.
        </p>

        {error && <div className="alert error">{error}</div>}

        <form className="form" onSubmit={onSubmit}>
          <div className="field">
            <label htmlFor="name">Name</label>
            <input
              id="name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Illia Kostiuk"
              required
            />
            {fieldError('name') && <span className="error">{fieldError('name')}</span>}
          </div>

          <div className="field">
            <label htmlFor="email">Email</label>
            <input
              id="email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="you@example.com"
              required
            />
            {fieldError('email') && <span className="error">{fieldError('email')}</span>}
          </div>

          <div className="field">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="At least 8 characters"
              required
            />
            {fieldError('password') && <span className="error">{fieldError('password')}</span>}
          </div>

          <div className="field">
            <label>Account type</label>
            <div className="radio-row">
              <label className={`radio-pill ${role === 'Guest' ? 'selected' : ''}`}>
                <input
                  type="radio"
                  name="role"
                  value="Guest"
                  checked={role === 'Guest'}
                  onChange={() => setRole('Guest')}
                />
                Guest — book stays
              </label>
              <label className={`radio-pill ${role === 'Owner' ? 'selected' : ''}`}>
                <input
                  type="radio"
                  name="role"
                  value="Owner"
                  checked={role === 'Owner'}
                  onChange={() => setRole('Owner')}
                />
                Owner — list houses
              </label>
            </div>
            {fieldError('role') && <span className="error">{fieldError('role')}</span>}
          </div>

          <div className="form-actions">
            <button className="btn" type="submit" disabled={busy}>
              {busy ? 'Creating account…' : 'Create account'}
            </button>
            <span className="muted">
              Already registered? <Link to="/login">Sign in</Link>
            </span>
          </div>
        </form>
      </div>
    </div>
  );
}
