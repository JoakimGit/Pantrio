import { z } from 'zod';

export interface ApiErrorInit {
  status: number;
  title: string;
  detail?: string;
  fieldErrors?: FieldErrors;
  existingId?: string;
  retryAfterSeconds?: number;
}

export class ApiError extends Error {
  readonly status: number;
  readonly title: string;
  readonly detail: string | undefined;
  readonly fieldErrors: FieldErrors;
  readonly existingId: string | undefined;
  readonly retryAfterSeconds: number | undefined;

  constructor(init: ApiErrorInit) {
    super(init.title);
    this.name = 'ApiError';
    this.status = init.status;
    this.title = init.title;
    this.detail = init.detail;
    this.fieldErrors = init.fieldErrors ?? {};
    this.existingId = init.existingId;
    this.retryAfterSeconds = init.retryAfterSeconds;
  }
}

export class SessionExpiredError extends ApiError {
  constructor(init: ApiErrorInit) {
    super(init);
    this.name = 'SessionExpiredError';
  }
}

const problemDetailsSchema = z.object({
  title: z.string().optional(),
  detail: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
  existingId: z.uuid().optional(),
});

type ProblemDetails = z.infer<typeof problemDetailsSchema>;
type FieldErrors = NonNullable<ProblemDetails['errors']>;

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'DELETE' | 'PATCH' | 'PUT';
  body?: unknown;
  signal?: AbortSignal;
  /** Returns a plain ApiError for 401 responses instead of throwing SessionExpiredError. */
  allowUnauthorized?: boolean;
}

const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:7242').replace(/\/+$/, '');

export async function apiRequest(path: string, options: ApiRequestOptions = {}) {
  const headers = new Headers();
  let body: BodyInit | undefined;

  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json');
    body = JSON.stringify(options.body);
  }

  let response: Response;
  try {
    response = await fetch(`${apiBaseUrl}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body,
      credentials: 'include',
      signal: options.signal,
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error;
    }
    throw new ApiError({
      status: 0,
      title: 'Network error',
      detail: 'Unable to reach the server.',
    });
  }

  if (response.ok) {
    if (response.status === 204) {
      return undefined;
    }

    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('application/json')) {
      const payload: unknown = await response.json();
      return payload;
    }

    return undefined;
  }

  const sessionExpired = response.status === 401 && !options.allowUnauthorized;
  throw await toApiError(response, sessionExpired);
}

async function toApiError(response: Response, sessionExpired: boolean) {
  let problem: ProblemDetails = {};
  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('json')) {
    try {
      const payload: unknown = await response.json();
      problem = problemDetailsSchema.parse(payload);
    } catch {
      problem = {};
    }
  }

  const retryAfterHeader = response.headers.get('retry-after');
  const retryAfterSeconds =
    retryAfterHeader && /^\d+$/.test(retryAfterHeader.trim()) ? Number(retryAfterHeader.trim()) : undefined;

  const init: ApiErrorInit = {
    status: response.status,
    title: problem.title ?? response.statusText ?? 'Request failed',
    detail: problem.detail,
    fieldErrors: problem.errors,
    existingId: problem.existingId,
    retryAfterSeconds,
  };

  return sessionExpired ? new SessionExpiredError(init) : new ApiError(init);
}
