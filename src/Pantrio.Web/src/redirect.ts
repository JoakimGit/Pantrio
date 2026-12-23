export function resolveRedirectTarget(value: string | undefined) {
  if (!value) {
    return '/';
  }

  if (!value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) {
    return '/';
  }

  if (value === '/login' || value.startsWith('/login?') || value.startsWith('/login#')) {
    return '/';
  }

  return value;
}
