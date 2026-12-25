export const DEV_ACCESS_TOKEN = 'mock-dev-jwt-access-token';

export function getDevLogin(payload: { login: string; password: string }, enabled: boolean) {
  if (!enabled || payload.login !== 'admin@example.com' || payload.password !== 'password123') return null;
  return {
    accessToken: DEV_ACCESS_TOKEN,
    user: { id: 'demo-admin', login: payload.login, name: 'Admin' },
  };
}

export class DevSessionError extends Error {
  constructor() {
    super('Для работы с формами на сервере войдите в настоящий аккаунт.');
    this.name = 'DevSessionError';
  }
}
