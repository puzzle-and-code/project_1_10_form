import assert from 'node:assert/strict';
import test from 'node:test';
import { DEV_ACCESS_TOKEN, DevSessionError, getDevLogin } from '../src/api/devAccount.ts';
import { getFormsError } from '../src/api/formsClient.ts';

test('test login is available only in development with the explicit credentials', () => {
  const credentials = { login: 'admin@example.com', password: 'password123' };
  assert.equal(getDevLogin(credentials, true)?.accessToken, DEV_ACCESS_TOKEN);
  assert.equal(getDevLogin(credentials, true)?.user.login, credentials.login);
  assert.equal(getDevLogin(credentials, false), null);
  assert.equal(getDevLogin({ ...credentials, password: 'wrong' }, true), null);
  assert.equal(getDevLogin({ ...credentials, login: 'another.student' }, true), null);
});

test('test account shows the account requirement instead of a connection failure', () => {
  assert.equal(getFormsError(new DevSessionError()), 'Для работы с формами на сервере войдите в настоящий аккаунт.');
});
