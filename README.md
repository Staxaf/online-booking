## Running the backend

```bash
cd backend
dotnet run --project OnlineBooking.Api
```

The API listens on <http://localhost:5000>. Swagger UI: <http://localhost:5000/swagger>.

## Running the frontend

The frontend is a Next.js app (TypeScript, Tailwind CSS, shadcn/ui) and needs Node.js 22
or newer. Start the backend first.

```bash
cd frontend
npm install
npm run dev
```

The app listens on <http://localhost:5173>. Pages are rendered on the server, which calls
the backend API itself; `/uploads` requests are proxied to the backend.

For a production build, run `npm run build` and then `npm start`. The session cookie is
marked `Secure` in production, so serve the app over HTTPS (browsers generally make an
exception for `localhost`).

The backend address defaults to `http://localhost:5000`. Set `BACKEND_URL` to change it,
for both the build and the start command.

Code checks: `npm run lint`, `npm run typecheck` and `npm run format:check`.

## Running the tests

```bash
cd backend
dotnet test
```
