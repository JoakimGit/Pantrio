export function errorMessage(error: unknown) {
  if (typeof error === 'string') {
    return error;
  }
  if (error && typeof error === 'object') {
    if ('message' in error && typeof error.message === 'string') {
      return error.message;
    }
    if ('form' in error) {
      return errorMessage(error.form);
    }
  }
  return undefined;
}

export function firstErrorMessage(errors: ReadonlyArray<unknown>) {
  for (const error of errors) {
    const message = errorMessage(error);
    if (message) {
      return message;
    }
  }
  return undefined;
}
