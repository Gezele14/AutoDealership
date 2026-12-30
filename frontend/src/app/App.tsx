import { Button } from '@/shared/components/ui/button';

export function App() {
  return (
    <main className="mx-auto flex min-h-screen max-w-3xl flex-col items-center justify-center gap-6 px-6 text-center">
      <div className="space-y-2">
        <p className="text-sm font-medium tracking-wide text-muted-foreground uppercase">
          Etapa 0 — Fundación del proyecto
        </p>
        <h1 className="text-4xl font-bold tracking-tight">AutoDealership</h1>
        <p className="text-base text-muted-foreground">
          Base técnica inicial lista con React, TypeScript, Vite, Tailwind CSS y shadcn/ui.
        </p>
      </div>
      <div className="flex items-center gap-3">
        <Button type="button" variant="default">
          Entorno configurado
        </Button>
      </div>
    </main>
  );
}
