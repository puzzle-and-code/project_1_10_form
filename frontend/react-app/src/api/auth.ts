import { isAxiosError } from 'axios';
import { demoSession } from './demoSession.ts';
import { DEV_ACCESS_TOKEN } from './devAccount.ts';
import { beginAuthTransition, refreshAccessToken, refreshClient } from './httpClient.ts';
import { tokenStore } from './tokenStore.ts';

export interface User {
  id?: string | number;
  login: string;
  name?: string;
}

export interface LoginPayload {
  login: string;
  password: string;
}

export const LOGIN_PATTERN = /^[a-zA-Z0-9._@-]{3,255}$/;

export function getLoginError(value: string): string {
  const login = value.trim();
  if (!login) return 'Введите логин';
  if (login.length < 3) return 'Логин должен содержать минимум 3 символа';
  if (!LOGIN_PATTERN.test(login)) return 'Логин может содержать латиницу, цифры и символы . _ @ -';
  return '';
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

function acceptSession(data: AuthResponse | null | undefined): data is AuthResponse {
  if (typeof data?.accessToken !== 'string' || !data.accessToken.trim()) return false;
  demoSession.remember(false);
  if (tokenStore.get() === DEV_ACCESS_TOKEN) tokenStore.clear();
  tokenStore.set(data.accessToken);
  return true;
}

/**
 * Выполняет вход в систему (POST /auth/login).
 * Бэкенд возвращает { accessToken, user } и устанавливает HttpOnly cookie с refreshToken.
 */
export async function loginRequest(payload: LoginPayload): Promise<LoginResult> {
  const finish = await beginAuthTransition();
  try {
    const { data } = await refreshClient.post<AuthResponse>('/auth/login', payload);
    if (!acceptSession(data)) return { ok: false, error: 'Сервер не подтвердил вход.' };
    return { ok: true, data };
  } catch (error: any) {
    const serverMessage =
      error?.response?.data?.message ||
      error?.response?.data?.error ||
      (error?.response?.status === 401 ? 'Неверный логин или пароль' : null);

    return {
      ok: false,
      error: serverMessage || 'Не удалось войти. Проверьте соединение с сервером.',
    };
  } finally {
    finish();
  }
}

export async function registerRequest(payload: RegisterPayload): Promise<LoginResult> {
  const finish = await beginAuthTransition();
  try {
    const { data } = await refreshClient.post<AuthResponse>('/auth/register', payload);
    if (!acceptSession(data)) {
      return { ok: false, error: 'Аккаунт создан, но сервер не выдал сессию. Войдите с новым паролем.' };
    }
    return { ok: true, data };
  } catch (error) {
    const data = isAxiosError(error) && error.response?.status === 400 ? error.response.data : null;
    const fieldErrors = data?.errors && typeof data.errors === 'object'
      ? Object.values(data.errors).flat()
      : [];
    const message = [data?.message, ...fieldErrors].find(
      (value): value is string => typeof value === 'string' && Boolean(value.trim()),
    );
    const fallback = data?.code === 'USER_ALREADY_EXISTS'
      ? 'Пользователь с таким логином уже зарегистрирован.'
      : 'Не удалось зарегистрироваться. Проверьте данные и попробуйте снова.';
    return { ok: false, error: message?.trim().split(/[\r\n]/, 1)[0] || fallback };
  } finally {
    finish();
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
