import { createContext, useContext, useEffect, useState } from 'react';
import { api, getToken, setToken } from './api.js';

// Holds the authenticated account (id, name, email, role) and the login /
// logout / registration actions. The session is restored from the stored
// JWT on page load via GET /api/auth/me.

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    if (!getToken()) {
      setReady(true);
      return;
    }
    api('/api/auth/me')
      .then(setUser)
      .catch(() => setToken(null))
      .finally(() => setReady(true));
  }, []);

  async function login(email, password) {
    const data = await api('/api/auth/login', { method: 'POST', body: { email, password } });
    setToken(data.token);
    setUser(data.user);
    return data.user;
  }

  async function register(payload) {
    await api('/api/auth/register', { method: 'POST', body: payload });
    // Registration returns the created account; log in right away to obtain a token.
    return login(payload.email, payload.password);
  }

  function logout() {
    setToken(null);
    setUser(null);
  }

  return (
    <AuthContext.Provider value={{ user, ready, login, register, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within <AuthProvider>.');
  }
  return context;
}
