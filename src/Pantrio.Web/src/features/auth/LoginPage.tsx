import { useForm } from '@tanstack/react-form';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useRouter, useSearch } from '@tanstack/react-router';
import { login } from '@/api/session';
import { BrandMark } from '@/components/BrandMark';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { resolveRedirectTarget } from '@/redirect';
import { describeLoginError, errorMessage, firstErrorMessage, validatePassword } from './loginValidation';

export function LoginPage() {
  const router = useRouter();
  const queryClient = useQueryClient();
  const search = useSearch({ from: '/login' });

  const loginMutation = useMutation({
    mutationFn: (password: string) => login(password),
    onSuccess: () => {
      queryClient.clear();
      void router.navigate({ href: resolveRedirectTarget(search.redirect), replace: true });
    },
  });

  const form = useForm({
    defaultValues: { password: '' },
    listeners: {
      onChange: ({ formApi }) => {
        formApi.setErrorMap({ onSubmit: { fields: {} } });
      },
    },
    onSubmit: async ({ value, formApi }) => {
      try {
        await loginMutation.mutateAsync(value.password);
      } catch (error) {
        const onSubmitError = describeLoginError(error);
        formApi.setErrorMap({
          onSubmit:
            onSubmitError.kind === 'field'
              ? { fields: { [onSubmitError.field]: onSubmitError.message } }
              : { form: onSubmitError.message, fields: {} },
        });
      }
    },
  });

  return (
    <main className="flex min-h-dvh flex-col items-center justify-center px-5 py-8">
      <Card
        aria-labelledby="login-title"
        className="w-full max-w-[430px] gap-0 rounded-3xl border border-border py-8 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0 sm:py-11"
      >
        <CardHeader className="gap-0 px-7 sm:px-11">
          <BrandMark className="mb-5" />
          <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Personal kitchen companion</p>
          <h1
            id="login-title"
            className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
          >
            Sign in to Pantrio
          </h1>
          <p className="mt-3 text-base text-muted-foreground">
            Enter the household password to view your recipes and inventory.
          </p>
        </CardHeader>

        <CardContent className="px-7 sm:px-11">
          <form
            className="mt-7 grid gap-5"
            noValidate
            onSubmit={(event) => {
              event.preventDefault();
              event.stopPropagation();
              void form.handleSubmit();
            }}
          >
            <form.Field
              name="password"
              validators={{
                onChange: ({ value }) => validatePassword(value),
                onSubmit: ({ value }) => validatePassword(value),
              }}
            >
              {(field) => {
                const fieldError = firstErrorMessage(field.state.meta.errors);
                const hasError = Boolean(fieldError);
                return (
                  <div className="grid gap-2">
                    <Label htmlFor="password" className="text-sm font-semibold">
                      Password
                    </Label>
                    <Input
                      id="password"
                      name={field.name}
                      type="password"
                      autoComplete="current-password"
                      autoFocus
                      value={field.state.value}
                      aria-invalid={hasError || undefined}
                      aria-describedby={hasError ? 'password-error' : undefined}
                      onBlur={field.handleBlur}
                      onChange={(event) => {
                        field.handleChange(event.target.value);
                      }}
                      className="h-11 rounded-xl bg-white px-3.5 text-base"
                    />
                    {hasError ? (
                      <p id="password-error" className="text-sm text-destructive" role="alert">
                        {fieldError}
                      </p>
                    ) : null}
                  </div>
                );
              }}
            </form.Field>

            <form.Subscribe selector={(state) => state.errorMap.onSubmit}>
              {(formError) => {
                const message = errorMessage(formError);
                return message ? (
                  <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
                    <AlertDescription className="text-destructive">{message}</AlertDescription>
                  </Alert>
                ) : null;
              }}
            </form.Subscribe>

            <form.Subscribe selector={(state) => state.isSubmitting}>
              {(isSubmitting) => {
                const busy = isSubmitting || loginMutation.isPending;
                return (
                  <Button
                    type="submit"
                    size="lg"
                    className="h-11 w-full rounded-xl text-base font-semibold"
                    disabled={busy}
                  >
                    {busy ? 'Signing in…' : 'Sign in'}
                  </Button>
                );
              }}
            </form.Subscribe>
          </form>
        </CardContent>
      </Card>
    </main>
  );
}
