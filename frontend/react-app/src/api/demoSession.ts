import { tokenStore } from './tokenStore.ts';
import { DEV_ACCESS_TOKEN } from './devAccount.ts';

const SESSION_KEY = 'form-builder:demo-session';

export const demoSession = {
  isActive: () => import.meta.env?.DEV && tokenStore.get() === DEV_ACCESS_TOKEN,
  remember(active: boolean) {
    if (!import.meta.env?.DEV) return;
    try {
      if (active) window.sessionStorage.setItem(SESSION_KEY, '1');
      else window.sessionStorage.removeItem(SESSION_KEY);
    } catch {
      // При отключённом хранилище демо работает до перезагрузки.
    }
  },
  restore() {
    if (!import.meta.env?.DEV) return false;
    try {
      return window.sessionStorage.getItem(SESSION_KEY) === '1';
    } catch {
      return false;
    }
  },
  signIn() {
    tokenStore.set(DEV_ACCESS_TOKEN);
    return {
      accessToken: DEV_ACCESS_TOKEN,
      user: { id: 'demo-admin', email: 'admin@example.com', name: 'Admin' },
    };
  },
};
