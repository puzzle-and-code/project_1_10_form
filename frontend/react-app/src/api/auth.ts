import { isAxiosError } from 'axios';
import { demoSession } from './demoSession.ts';
import { DEV_ACCESS_TOKEN } from './devAccount.ts';
import { beginAuthTransition, refreshAccessToken, refreshClient } from './httpClient.ts';
import { tokenStore } from './tokenStore.ts';

export interface User {
  id?: string | number;
  email: string;
  name?: string;
}

export interface LoginPayload {
  email: string;
  password: string;
}

export interface RegisterPayload extends LoginPayload {
  display_name: string;
}

export const MIN_PASSWORD_LENGTH = 8;

export interface AuthResponse {
  accessToken: string;
  user?: User;
}

export interface LoginResult {
  ok: boolean;
  error?: string;
  data?: AuthResponse;
}

async function requestSession(path: '/auth/login' | '/auth/register', payload: LoginPayload): Promise<AuthResponse | null> {
  const finish = await beginAuthTransition();
  try {
    const { data } = await refreshClient.post<AuthResponse>(path, payload);
    if (typeof data?.accessToken !== 'string' || !data.accessToken.trim()) {
      return null;
    }
    demoSession.remember(false);
    if (tokenStore.get() === DEV_ACCESS_TOKEN) tokenStore.clear();
    tokenStore.set(data.accessToken);
    return data;
  } finally {
    finish();
  }
}

export async function loginRequest(payload: LoginPayload): Promise<LoginResult> {
  try {
    const data = await requestSession('/auth/login', payload);
    return data ? { ok: true, data } : { ok: false, error: 'Сервер не подтвердил вход.' };
  } catch (error: any) {
    const serverMessage =
      error?.response?.data?.message ||
      error?.response?.data?.error ||
      (error?.response?.status === 401 ? 'Неверный email или пароль' : null);

    return {
      ok: false,
      error: serverMessage || 'Не удалось войти. Проверьте соединение с сервером.',
    };
  }
}

export async function registerRequest(payload: RegisterPayload): Promise<LoginResult> {
  try {
    const data = await requestSession('/auth/register', payload);
    return data ? { ok: true, data } : { ok: false, error: 'Сервер не подтвердил регистрацию.' };
  } catch (error) {
    if (isAxiosError(error) && error.response?.status === 400) {
      const body = error.response.data;
      if (body?.code === 'USER_ALREADY_EXISTS') {
        const message = typeof body.message === 'string' ? body.message.split(/[\r\n]/, 1)[0].trim() : '';
        return { ok: false, error: message || 'Пользователь с таким email уже зарегистрирован.' };
      }
      const fieldError = Object.values(body?.errors ?? {}).flat().find(message => typeof message === 'string');
      if (typeof fieldError === 'string') return { ok: false, error: fieldError };
    }
    return { ok: false, error: 'Не удалось зарегистрироваться. Проверьте данные и попробуйте снова.' };
  }
}

/**
 * Выполняет обновление токена (POST /auth/refresh).
 * Браузер автоматически прикрепляет HttpOnly cookie с refreshToken благодаря withCredentials: true.
 */
export async function refreshRequest(): Promise<AuthResponse | null> {
  demoSession.remember(false);
  if (tokenStore.get() === DEV_ACCESS_TOKEN) tokenStore.clear();
  try {
    return await refreshAccessToken();
  } catch {
    return null;
  }
}

/**
 * Завершает сессию пользователя (POST /auth/logout).
 */
export async function logoutRequest(): Promise<void> {
  const isDevSession = tokenStore.get() === DEV_ACCESS_TOKEN;
  demoSession.remember(false);
  const finish = await beginAuthTransition();
  tokenStore.clear();
  try {
    if (isDevSession) return;
    await refreshClient.post('/auth/logout', {}, { timeout: 10000 });
  } catch {
    // Локальный выход работает и при недоступном API.
  } finally {
    finish();
  }
}
