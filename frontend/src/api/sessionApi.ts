import type { ConsoleSession } from '../types/mixer';

export interface SavedConnection {
  id: string;
  label: string | null;
  ipAddress: string;
  port: number;
  consoleModel: string | null;
  firmwareVersion: string | null;
  lastConnectedUtc: string | null;
}

export interface ConnectConsolePayload {
  ipAddress: string;
  port: number;
  label?: string;
}

export interface SaveConnectionPayload {
  ipAddress: string;
  port: number;
  label?: string;
}

async function parseErrorMessage(response: Response, fallback: string): Promise<string> {
  try {
    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('application/json')) {
      const body = (await response.json()) as {
        message?: string;
        error?: string;
        detail?: string;
        title?: string;
      };
      return body.message ?? body.error ?? body.detail ?? body.title ?? fallback;
    }
    const text = (await response.text()).trim();
    return text || fallback;
  } catch {
    return fallback;
  }
}

async function requestJson<T>(
  input: string,
  init?: RequestInit,
  fallbackError = 'Falha na comunicação com o servidor.',
): Promise<T> {
  let response: Response;
  try {
    response = await fetch(input, {
      ...init,
      headers: {
        'Content-Type': 'application/json',
        ...(init?.headers ?? {}),
      },
    });
  } catch {
    throw new Error(fallbackError);
  }

  if (!response.ok) {
    const message = await parseErrorMessage(response, fallbackError);
    throw new Error(message);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  if (!text) {
    return undefined as T;
  }
  return JSON.parse(text) as T;
}

export async function listConnections(): Promise<SavedConnection[]> {
  const items = await requestJson<SavedConnection[]>(
    '/api/connections',
    { method: 'GET' },
    'Não foi possível carregar as conexões recentes.',
  );
  return [...items].sort((a, b) => {
    const ta = a.lastConnectedUtc ? Date.parse(a.lastConnectedUtc) : 0;
    const tb = b.lastConnectedUtc ? Date.parse(b.lastConnectedUtc) : 0;
    return tb - ta;
  });
}

export async function saveConnection(payload: SaveConnectionPayload): Promise<SavedConnection> {
  return requestJson<SavedConnection>(
    '/api/connections',
    {
      method: 'POST',
      body: JSON.stringify(payload),
    },
    'Não foi possível salvar a conexão.',
  );
}

export async function deleteConnection(id: string): Promise<void> {
  await requestJson<void>(
    `/api/connections/${encodeURIComponent(id)}`,
    { method: 'DELETE' },
    'Não foi possível remover a conexão.',
  );
}

export async function connectConsole(payload: ConnectConsolePayload): Promise<ConsoleSession> {
  const ip = payload.ipAddress.trim();
  const port = payload.port;
  return requestJson<ConsoleSession>(
    '/api/session/connect',
    {
      method: 'POST',
      body: JSON.stringify({
        ipAddress: ip,
        port,
        label: payload.label?.trim() || undefined,
      }),
    },
    `Console não respondeu em ${ip}:${port}`,
  );
}

export async function startSimulator(): Promise<ConsoleSession> {
  return requestJson<ConsoleSession>(
    '/api/session/simulator',
    { method: 'POST' },
    'Não foi possível ativar o Modo Simulador.',
  );
}

export async function disconnectSession(): Promise<ConsoleSession | void> {
  return requestJson<ConsoleSession | void>(
    '/api/session/disconnect',
    { method: 'POST' },
    'Não foi possível desconectar a sessão.',
  );
}
