## Running the backend

```bash
cd backend
dotnet run --project OnlineBooking.Api
```

The API listens on <http://localhost:5000>. Swagger UI: <http://localhost:5000/swagger>.

## Running the frontend

```bash
cd frontend
npm install
npm run dev
```

The dev server listens on <http://localhost:5173> and proxies `/api` and `/uploads`
requests to the backend.

## Running the tests

```bash
cd backend
dotnet test
```
