export interface HealthResponse {
  status: string;
  service: string;
  game: string;
  timestampUtc: string;
}

export interface HealthCheckResult {
  data: HealthResponse;
  latencyMs: number;
  endpointUrl: string;
}

export function getApiBaseUrl(): string {
  const configured = import.meta.env.VITE_API_BASE_URL?.trim();
  if (!configured) {
    return 'http://localhost:5000';
  }
  return configured.replace(/\/+$/, '');
}

export async function checkBackendHealth(signal?: AbortSignal): Promise<HealthCheckResult> {
  const endpointUrl = `${getApiBaseUrl()}/health`;
  const startedAt = performance.now();

  const response = await fetch(endpointUrl, {
    method: 'GET',
    headers: {
      Accept: 'application/json',
    },
    signal,
  });

  if (!response.ok) {
    throw new Error(`HTTP ${response.status} ${response.statusText}`);
  }

  const data = (await response.json()) as HealthResponse;
  const latencyMs = Math.round(performance.now() - startedAt);

  return {
    data,
    latencyMs,
    endpointUrl,
  };
}
