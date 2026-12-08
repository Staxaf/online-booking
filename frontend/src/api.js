// Thin fetch wrapper around the backend API.
// Keeps the JWT in localStorage, attaches it as a Bearer header and turns error
// responses ( { message, errors: { field: [...] } } ) into exceptions with the
// field-level messages attached.

const TOKEN_KEY = 'online-booking-token';

export function getToken() {
  return localStorage.getItem(TOKEN_KEY);
}

export function setToken(token) {
  if (token) {
    localStorage.setItem(TOKEN_KEY, token);
  } else {
    localStorage.removeItem(TOKEN_KEY);
  }
}

export async function api(path, { method = 'GET', body, formData } = {}) {
  const headers = {};
  const token = getToken();
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  const response = await fetch(path, {
    method,
    headers,
    body: formData ?? (body !== undefined ? JSON.stringify(body) : undefined),
  });

  if (response.status === 204) {
    return null;
  }

  const data = await response.json().catch(() => null);
  if (!response.ok) {
    const error = new Error(data?.message ?? `Request failed (${response.status}).`);
    error.status = response.status;
    error.errors = data?.errors ?? {};
    throw error;
  }

  return data;
}
