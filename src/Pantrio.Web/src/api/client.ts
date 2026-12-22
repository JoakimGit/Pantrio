export interface ApiErrorInit {
  status: number;
  title: string;
  detail?: string;
  fieldErrors?: Record<string, string[]>;
  existingId?: string;
  retryAfterSeconds?: number;
}

export class ApiError extends Error {
  readonly status: number;
  readonly title: string;
  readonly detail: string | undefined;
  readonly fieldErrors: Record<string, string[]>;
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

interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
  existingId?: string;
}

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'DELETE' | 'PATCH' | 'PUT';
  body?: unknown;
  signal?: AbortSignal;
  /** Returns a plain ApiError for 401 responses instead of throwing SessionExpiredError. */
  allowUnauthorized?: boolean;
}

const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:7242').replace(/\/+$/, '');

export async function apiRequest<T = void>(path: string, options: ApiRequestOptions = {}): Promise<T> {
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
      return undefined as T;
    }

    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('application/json')) {
      return (await response.json()) as T;
    }

    return undefined as T;
  }

  const sessionExpired = response.status === 401 && !options.allowUnauthorized;
  throw await toApiError(response, sessionExpired);
}

async function toApiError(response: Response, sessionExpired: boolean): Promise<ApiError> {
  let problem: ProblemDetails = {};
  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('json')) {
    try {
      problem = (await response.json()) as ProblemDetails;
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
