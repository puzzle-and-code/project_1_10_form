import assert from 'node:assert/strict';
import test from 'node:test';
import { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import { httpClient, refreshAccessToken, refreshClient, registerAuthFailureHandler } from '../src/api/httpClient.ts';
import { logoutRequest, registerRequest } from '../src/api/auth.ts';
import { tokenStore } from '../src/api/tokenStore.ts';
import { DEV_ACCESS_TOKEN, DevSessionError } from '../src/api/devAccount.ts';

function response(config: InternalAxiosRequestConfig, status: number, data: unknown = {}) {
  return { config, status, statusText: '', data, headers: {} };
}

function unauthorized(config: InternalAxiosRequestConfig) {
  return new AxiosError('Unauthorized', undefined, config, undefined, response(config, 401));
}

test('registration starts a session from the register response', async () => {
  const payload = { email: 'new@example.test', password: 'Example8', display_name: 'Тест' };
  const user = { id: 'new-user', email: payload.email, displayName: payload.display_name };
  refreshClient.defaults.adapter = async config => {
    assert.equal(config.url, '/auth/register');
    assert.equal(config.method, 'post');
    assert.deepEqual(JSON.parse(config.data), payload);
    return response(config, 200, { accessToken: 'registered', user });
  };
  const result = await registerRequest(payload);
  assert.equal(result.ok, true);
  assert.deepEqual(result.data?.user, user);
  assert.equal(tokenStore.get(), 'registered');
  tokenStore.clear();
});

test('duplicate email shows only the public message and leaves the session empty', async () => {
  const message = 'Этот email уже занят.';
  refreshClient.defaults.adapter = async config => {
    const data = { code: 'USER_ALREADY_EXISTS', message, detail: 'Internal exception', traceId: 'private' };
    throw new AxiosError('Request failed', undefined, config, undefined, response(config, 400, data));
  };
  const result = await registerRequest({ email: 'taken@example.test', password: 'Example8', display_name: 'Тест' });
  assert.deepEqual(result, { ok: false, error: message });
  assert.equal(tokenStore.get(), null);
});

test('startup and concurrent 401 responses share refresh, including a late 401', async () => {
  tokenStore.set('expired');
  let refreshes = 0;
  let finishRefresh!: () => void;
  let releaseLate401!: () => void;
  let startedLateRequest!: () => void;
  const refreshGate = new Promise<void>(resolve => { finishRefresh = resolve; });
  const lateGate = new Promise<void>(resolve => { releaseLate401 = resolve; });
  const lateStarted = new Promise<void>(resolve => { startedLateRequest = resolve; });
  refreshClient.defaults.adapter = async config => {
    refreshes++;
    await refreshGate;
    return response(config, 200, { accessToken: 'renewed' });
  };
  httpClient.defaults.adapter = async config => {
    if (config.headers.get('Authorization') !== 'Bearer renewed') {
      if (config.url === '/late') {
        startedLateRequest();
        await lateGate;
      }
      throw unauthorized(config);
    }
    return response(config, 200);
  };

  const startup = refreshAccessToken();
  const first = httpClient.get('/forms');
  const second = httpClient.get('/questions');
  const late = httpClient.get('/late');
  await lateStarted;
  finishRefresh();
  await Promise.all([startup, first, second]);
  releaseLate401();
  await late;
  assert.equal(refreshes, 1);
});

test('retry stops after one attempt and only a rejected refresh cookie ends the session', async () => {
  tokenStore.set('expired');
  let attempts = 0;
  let refreshes = 0;
  let failures = 0;
  const unsubscribe = registerAuthFailureHandler(() => { failures++; });
  try {
    httpClient.defaults.adapter = async config => {
      attempts++;
      throw unauthorized(config);
    };
    refreshClient.defaults.adapter = async config => {
      refreshes++;
      return response(config, 200, { accessToken: 'renewed' });
    };

    await assert.rejects(httpClient.get('/forms'), /Unauthorized/);
    assert.equal(attempts, 2);
    assert.equal(refreshes, 1);
    assert.equal(failures, 0);

    refreshClient.defaults.adapter = async () => { throw new Error('Offline'); };
    await assert.rejects(httpClient.get('/forms'), /Offline/);
    assert.equal(tokenStore.get(), 'renewed');
    assert.equal(failures, 0);

    refreshClient.defaults.adapter = async config => { throw unauthorized(config); };
    await assert.rejects(httpClient.get('/forms'), /Unauthorized/);
    assert.equal(tokenStore.get(), null);
    assert.equal(failures, 1);
  } finally {
    unsubscribe();
  }
});

test('logout waits for cookie rotation and never restores the old session', async () => {
  tokenStore.set('old');
  let finishRefresh!: () => void;
  const gate = new Promise<void>(resolve => { finishRefresh = resolve; });
  const calls: (string | undefined)[] = [];
  refreshClient.defaults.adapter = async config => {
    calls.push(config.url);
    if (config.url === '/auth/refresh') {
      await gate;
      return response(config, 200, { accessToken: 'renewed' });
    }
    return response(config, 200);
  };

  const refresh = assert.rejects(refreshAccessToken(), /Сессия изменилась/);
  const logout = logoutRequest();
  finishRefresh();
  await Promise.all([refresh, logout]);
  assert.deepEqual(calls, ['/auth/refresh', '/auth/logout']);
  assert.equal(tokenStore.get(), null);
});

test('test session never sends its token to the API or triggers a refresh', async () => {
  tokenStore.set(DEV_ACCESS_TOKEN);
  let calls = 0;
  httpClient.defaults.adapter = refreshClient.defaults.adapter = async config => {
    calls++;
    throw unauthorized(config);
  };
  try {
    await assert.rejects(httpClient.get('/forms'), DevSessionError);
    assert.equal(calls, 0);
    assert.equal(tokenStore.get(), DEV_ACCESS_TOKEN);
  } finally {
    tokenStore.clear();
  }
});

test('leaving the test session clears local login without revoking a real refresh cookie', async () => {
  tokenStore.set(DEV_ACCESS_TOKEN);
  let calls = 0;
  refreshClient.defaults.adapter = async config => {
    calls++;
    return response(config, 200);
  };
  await logoutRequest();
  assert.equal(tokenStore.get(), null);
  assert.equal(calls, 0);
});

test('registration starts a session from its own response and reports duplicate email', async () => {
  const payload = { email: 'new@example.test', password: 'Example123', display_name: 'New' };
  const user = { id: 'new', email: payload.email };
  tokenStore.clear();
  refreshClient.defaults.adapter = async config => {
    assert.equal(config.method, 'post');
    assert.equal(config.url, '/auth/register');
    assert.equal(config.withCredentials, true);
    assert.deepEqual(JSON.parse(config.data), payload);
    return response(config, 200, { accessToken: 'registered-token', user });
  };

  assert.deepEqual(await registerRequest(payload), { ok: true, data: { accessToken: 'registered-token', user } });
  assert.equal(tokenStore.get(), 'registered-token');

  tokenStore.clear();
  refreshClient.defaults.adapter = async config => {
    throw new AxiosError('Bad request', undefined, config, undefined, response(config, 400, { message: 'Email уже занят.' }));
  };
  assert.deepEqual(await registerRequest(payload), { ok: false, error: 'Email уже занят.' });
  assert.equal(tokenStore.get(), null);
});
