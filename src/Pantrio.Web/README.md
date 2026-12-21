# Pantrio SPA

React + TypeScript + Vite frontend for Pantrio.

```powershell
npm install
Copy-Item .env.example .env
npm run dev
npm run build
npm run lint
```

Set `VITE_API_BASE_URL` to the API origin before building. TanStack Router uses file-based routing under `src/routes` and generates `src/routeTree.gen.ts` through the Vite plugin. TanStack Query owns server state and caching, and TanStack Form + Zod handle forms and validation. Styling uses Tailwind CSS v4 with shadcn/ui components in `src/components/ui`; theme variables are in `src/index.css`. There is no global client-state library.
