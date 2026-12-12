import type { NextConfig } from 'next';

const backendUrl = process.env.BACKEND_URL ?? 'http://localhost:5000';

const nextConfig: NextConfig = {
  turbopack: { root: import.meta.dirname },
  // Uploaded photos are served by the backend; the browser only ever sees this origin.
  async rewrites() {
    return [{ source: '/uploads/:path*', destination: `${backendUrl}/uploads/:path*` }];
  },
  images: {
    localPatterns: [{ pathname: '/uploads/**' }],
  },
  experimental: {
    serverActions: {
      // Photos go through a Server Action. The limit is above the backend's own 5 MB
      // check so that oversized files get its error message instead of a generic one.
      bodySizeLimit: '30mb',
    },
  },
};

export default nextConfig;
